using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;

namespace Daqeeqa.Infrastructure.Identity;

public sealed class PostgresStaffLoginThrottle(DaqeeqaDbContext db, IClock clock, IConfiguration config) : IStaffLoginThrottle
{
    public async Task<bool> TryAcquireAsync(string subject,CancellationToken ct)
    {
        var key = AuthConfiguration.GetOtpKey(config) ?? throw new InvalidOperationException("OTP key not configured.");
        var digest = Convert.ToHexString(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes("staff-login:v1|" + subject)));
        var utc = clock.UtcNow.ToUniversalTime();
        var now = utc.AddTicks(-(utc.Ticks % 10));
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({digest}, 2))",ct);
        var attempts = db.Set<StaffLoginAttempt>();
        // Remove expired rows for this subject; a separate global retention job is still required for abandoned subjects.
        await attempts.Where(x => x.SubjectDigest == digest && x.CreatedAt <= now.AddMinutes(-15)).ExecuteDeleteAsync(ct);
        if (await attempts.CountAsync(x => x.SubjectDigest == digest,ct) >= 5)
        { await tx.CommitAsync(ct); return false; }
        attempts.Add(new(digest,now));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
