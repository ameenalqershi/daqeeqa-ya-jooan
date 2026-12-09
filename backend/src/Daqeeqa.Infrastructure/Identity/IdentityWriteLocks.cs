using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Identity;

internal static class IdentityWriteLocks
{
    public static Task Administration(DaqeeqaDbContext db,CancellationToken ct)
        => db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(129901, 1)",ct);

    public static Task User(DaqeeqaDbContext db,Guid userId,CancellationToken ct)
        => db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString("N")}, 3))",ct);
}
