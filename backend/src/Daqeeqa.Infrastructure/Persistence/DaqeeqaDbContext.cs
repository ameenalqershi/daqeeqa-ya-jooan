using Daqeeqa.Domain.Finance;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
namespace Daqeeqa.Infrastructure.Persistence;
public sealed class DaqeeqaDbContext(DbContextOptions<DaqeeqaDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => DomainModel.Configure(modelBuilder);
    private void GuardAppendOnly()
    {
        foreach (var entry in ChangeTracker.Entries())
            if (entry.Entity is CashEntry or AuditEntry or OrderHistory or PriceSnapshot
                && entry.State is EntityState.Modified or EntityState.Deleted)
                throw new InvalidOperationException("Historical records are append-only.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
