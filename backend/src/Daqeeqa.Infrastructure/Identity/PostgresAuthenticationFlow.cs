using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresAuthenticationFlow(DaqeeqaDbContext db, IClock clock, IOtpCodeProtector protector,
    IOtpChallengeStore challenges, IOtpDelivery delivery, ISessionService sessions, IStaffLoginThrottle staffThrottle) : IAuthenticationFlow
{
    private DateTimeOffset Now()
    {
        var utc = clock.UtcNow.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % 10));
    }
    private Task LockPhone(string phone, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone}, 0))",ct);

    public Task<AuthenticationResult<ChallengeResult>> RequestCustomerAsync(string phone, CancellationToken ct) =>
        YemenPhone.TryNormalize(phone,out var canonical)
            ? Issue(canonical,AuthAudience.Customer,null,null,ct)
            : Task.FromResult(AuthenticationResult<ChallengeResult>.Fail("invalid_phone"));

    public async Task<AuthenticationResult<ChallengeResult>> RequestStaffAsync(string identifier, string password,
        AuthAudience audience, CancellationToken ct)
    {
        if (audience is not (AuthAudience.Courier or AuthAudience.Admin) || identifier is null || identifier.Length > 254)
            return AuthenticationResult<ChallengeResult>.Fail("invalid_credentials");
        var code = AudiencePolicy.RoleCode(audience);
        var query = from u in db.Set<User>().AsNoTracking()
                    join m in db.Set<UserRole>() on u.Id equals m.UserId
                    join r in db.Set<Role>() on m.RoleId equals r.Id
                    where r.Code == code && u.Status == "Active"
                    select u;
        User? user = null;
        if (YemenPhone.TryNormalize(identifier,out var phone))
            user = await query.SingleOrDefaultAsync(x => x.Phone == phone,ct);
        else if (audience == AuthAudience.Admin && !string.IsNullOrWhiteSpace(identifier))
        {
            var normalized = identifier.Trim().ToLowerInvariant();
            var matches = await query.Where(x => x.Email != null && x.Email.ToLower() == normalized).Take(2).ToListAsync(ct);
            if (matches.Count == 1) user = matches[0];
        }
        var subject = user?.Phone ?? (YemenPhone.TryNormalize(identifier,out var normalizedPhone)
            ? normalizedPhone : identifier.Trim().ToLowerInvariant());
        if (!await staffThrottle.TryAcquireAsync(subject,ct))
            return AuthenticationResult<ChallengeResult>.Fail("rate_limited");
        if (!StaffPasswordProtector.Verify(password,user?.StaffPasswordHash) || user is null
            || !YemenPhone.IsCanonical(user.Phone))
            return AuthenticationResult<ChallengeResult>.Fail("invalid_credentials");
        return await Issue(user.Phone,audience,user.Id,StaffPasswordProtector.Fingerprint(user.StaffPasswordHash!),ct);
    }

    private async Task<AuthenticationResult<ChallengeResult>> Issue(string phone, AuthAudience audience,
        Guid? staffId,string? credential,CancellationToken ct)
    {
        if (delivery is HttpOtpDelivery gateway && !gateway.IsConfigured)
            return AuthenticationResult<ChallengeResult>.Fail("otp_unavailable");
        var id = Guid.NewGuid();
        var code = protector.GenerateCode();
        var challenge = new OtpChallenge(id,phone,audience,protector.Digest(id,phone,audience,code),Now(),staffId,credential);
        if (await challenges.IssueAsync(challenge,ct) != OtpIssueStatus.Issued)
            return AuthenticationResult<ChallengeResult>.Fail("rate_limited");
        try { await delivery.SendAsync(phone,audience,code,ct); }
        catch (OtpDeliveryUnavailableException) { return AuthenticationResult<ChallengeResult>.Fail("otp_unavailable"); }
        return AuthenticationResult<ChallengeResult>.Success(new(id,challenge.ExpiresAt,(int)OtpChallenge.ResendCooldown.TotalSeconds));
    }

    public async Task<AuthenticationResult<VerificationResult>> VerifyAsync(Guid challengeId,string code,
        AuthAudience audience,CancellationToken ct)
    {
        var fail = AuthenticationResult<VerificationResult>.Fail("invalid_otp");
        if (challengeId == Guid.Empty || !Enum.IsDefined(audience)) return fail;
        var phone = await db.Set<OtpChallenge>().Where(c => c.Id == challengeId && c.Audience == audience && !c.IsCourierEnrollment)
            .Select(c => c.Phone).SingleOrDefaultAsync(ct);
        if (phone is null) return fail;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await LockPhone(phone,ct);
        var challenge = await db.Set<OtpChallenge>().SingleOrDefaultAsync(c => c.Id == challengeId && c.Audience == audience && !c.IsCourierEnrollment,ct);
        if (challenge is null) return fail;
        await db.Entry(challenge).ReloadAsync(ct);
        var now = Now();
        if (challenge.Verify(protector.Matches(challenge,code),now) != OtpOutcome.Verified)
        {
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return fail;
        }
        var user = await db.Set<User>().SingleOrDefaultAsync(u => u.Phone == phone,ct);
        SessionTokens? tokens = null; string? grant = null;
        if (audience == AuthAudience.Customer && user is null)
        {
            grant = RegistrationTokenProtector.Generate();
            challenge.GrantRegistration(RegistrationTokenProtector.Digest(grant)!,now);
        }
        else if (user is not null && (audience == AuthAudience.Customer ||
            (challenge.StaffUserId == user.Id && user.StaffPasswordHash is not null
             && challenge.StaffCredentialDigest == StaffPasswordProtector.Fingerprint(user.StaffPasswordHash))))
            tokens = await sessions.IssueForVerifiedUserAsync(user.Id,audience,ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return tokens is null && grant is null ? AuthenticationResult<VerificationResult>.Fail("access_denied")
            : AuthenticationResult<VerificationResult>.Success(new(tokens,grant));
    }

    public async Task<AuthenticationResult<SessionTokens>> RegisterAsync(string registrationToken,string phone,string name,
        string? email,CancellationToken ct)
    {
        var digest = RegistrationTokenProtector.Digest(registrationToken);
        if (digest is null || !YemenPhone.TryNormalize(phone,out var canonical)
            || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 160 || name.Any(char.IsControl)
            || !ValidEmail(email))
            return AuthenticationResult<SessionTokens>.Fail("invalid_registration");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await LockPhone(canonical,ct);
        var challenge = await db.Set<OtpChallenge>().SingleOrDefaultAsync(c => c.RegistrationDigest == digest && c.Phone == canonical,ct);
        if (challenge is null) return AuthenticationResult<SessionTokens>.Fail("invalid_registration");
        await db.Entry(challenge).ReloadAsync(ct);
        var now = Now();
        if (!challenge.TryConsumeRegistration(now)) return AuthenticationResult<SessionTokens>.Fail("invalid_registration");
        if (await db.Set<User>().AnyAsync(u => u.Phone == canonical,ct))
        {
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return AuthenticationResult<SessionTokens>.Fail("invalid_registration");
        }
        // Role is selected on the server; registration never accepts role or status from the client.
        var role = await db.Set<Role>().SingleAsync(r => r.Code == "customer",ct);
        var user = new User { Phone = canonical, Name = name.Trim(), Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            Status = "Active", CreatedAt = now };
        db.Add(user); db.Add(new UserRole { UserId = user.Id, RoleId = role.Id, AssignedAt = now });
        await db.SaveChangesAsync(ct);
        var tokens = await sessions.IssueForVerifiedUserAsync(user.Id,AuthAudience.Customer,ct);
        if (tokens is null) throw new InvalidOperationException("Customer registration role invariant failed.");
        await tx.CommitAsync(ct);
        return AuthenticationResult<SessionTokens>.Success(tokens);
    }
    private static bool ValidEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) || (email.Length <= 254 && !email.Any(char.IsControl)
            && MailAddress.TryCreate(email.Trim(),out var parsed) && parsed.Address == email.Trim());
}
