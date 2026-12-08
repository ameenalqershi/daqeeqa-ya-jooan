using Daqeeqa.Application.Time;
using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Daqeeqa.FoundationTests;

[Trait("Category","PostgresOtp")]
[Collection("PostgreSQL authentication database")]
public sealed class PostgresSessionTests
{
    private sealed class Clock : IClock { public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow; }
    private static DaqeeqaDbContext CreateDb() => new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB")
            ?? throw new InvalidOperationException("Disposable OTP database required.")).Options);

    [Fact]
    public async Task RealSessionRotationReplayLogoutAndRoleRevocation()
    {
        var clock = new Clock();
        Guid userId, roleId;
        await using (var db = CreateDb())
        {
            await db.Database.MigrateAsync();
            var role = await db.Set<Role>().SingleOrDefaultAsync(r => r.Code == "customer");
            if (role is null) { role = new Role { Code = "customer", Name = "Customer" }; db.Add(role); }
            var user = new User { Phone = "+9677" + System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8", System.Globalization.CultureInfo.InvariantCulture), Name = "Synthetic", Status = "Active", CreatedAt = clock.UtcNow };
            db.Add(user);
            db.Add(new UserRole { UserId = user.Id, RoleId = role.Id, AssignedAt = clock.UtcNow });
            await db.SaveChangesAsync();
            userId = user.Id; roleId = role.Id;
        }
        async Task<T> Run<T>(Func<ISessionService,Task<T>> action)
        {
            await using var db = CreateDb();
            return await action(new PostgresSessionService(db,clock));
        }
        var audience = AuthAudience.Customer;
        Assert.Null(await Run(s => s.IssueForVerifiedUserAsync(userId,AuthAudience.Admin,default)));
        var initial = Assert.IsType<SessionTokens>(await Run(s => s.IssueForVerifiedUserAsync(userId,audience,default)));
        Assert.Equal(userId,(await Run(s => s.AuthenticateAsync(initial.AccessToken,audience,default)))!.UserId);
        Assert.Null(await Run(s => s.AuthenticateAsync(initial.AccessToken,AuthAudience.Admin,default)));
        Assert.Null(await Run(s => s.RefreshAsync(initial.AccessToken,audience,default)));
        clock.UtcNow = clock.UtcNow.AddSeconds(1);
        var next = Assert.IsType<SessionTokens>(await Run(s => s.RefreshAsync(initial.RefreshToken,audience,default)));
        Assert.Equal(initial.RefreshExpiresAt,next.RefreshExpiresAt);
        Assert.Null(await Run(s => s.AuthenticateAsync(initial.AccessToken,audience,default)));
        Assert.Null(await Run(s => s.RefreshAsync(initial.RefreshToken,audience,default)));
        Assert.Null(await Run(s => s.AuthenticateAsync(next.AccessToken,audience,default)));
        Assert.Null(await Run(s => s.RefreshAsync(next.RefreshToken,audience,default)));

        var another = Assert.IsType<SessionTokens>(await Run(s => s.IssueForVerifiedUserAsync(userId,audience,default)));
        await Run(async s => { await s.RevokeAsync(another.RefreshToken,audience,default); return true; });
        Assert.Null(await Run(s => s.AuthenticateAsync(another.AccessToken,audience,default)));

        var concurrent = Assert.IsType<SessionTokens>(await Run(s => s.IssueForVerifiedUserAsync(userId,audience,default)));
        var rotations = await Task.WhenAll(Run(s => s.RefreshAsync(concurrent.RefreshToken,audience,default)),
            Run(s => s.RefreshAsync(concurrent.RefreshToken,audience,default)));
        var winner = Assert.Single(rotations, x => x is not null)!;
        Assert.Null(await Run(s => s.AuthenticateAsync(winner.AccessToken,audience,default)));

        var last = Assert.IsType<SessionTokens>(await Run(s => s.IssueForVerifiedUserAsync(userId,audience,default)));
        await using (var db = CreateDb())
        {
            await db.Set<UserRole>().Where(r => r.UserId == userId && r.RoleId == roleId).ExecuteDeleteAsync();
            Assert.False(await db.Set<Session>().AnyAsync(r => r.TokenHash == last.RefreshToken || r.AccessTokenHash == last.AccessToken));
        }
        Assert.Null(await Run(s => s.AuthenticateAsync(last.AccessToken,audience,default)));
        Assert.Null(await Run(s => s.RefreshAsync(last.RefreshToken,audience,default)));
    }
}
