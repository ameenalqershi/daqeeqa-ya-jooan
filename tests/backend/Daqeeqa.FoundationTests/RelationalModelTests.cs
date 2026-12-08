using Daqeeqa.Domain.Finance;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Ordering;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Daqeeqa.FoundationTests;
public sealed class RelationalModelTests
{
    private static DaqeeqaDbContext Context() => new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql("Host=localhost;Database=synthetic;Username=synthetic").Options);

    [Fact]
    public void AllBusinessTablesHaveUuidKeysAndConcurrencyTokens()
    {
        using var db = Context();
        var types = db.Model.GetEntityTypes().ToArray();
        Assert.Equal(35, types.Length);
        Assert.Equal(9, types.Select(e => e.GetSchema()).Distinct().Count());
        Assert.All(types, type =>
        {
            Assert.Equal(typeof(Guid), Assert.Single(type.FindPrimaryKey()!.Properties).ClrType);
            var token = type.FindProperty("Version")!;
            Assert.True(token.IsConcurrencyToken);
            Assert.Equal(typeof(uint), token.ClrType);
            Assert.All(type.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));
        });
    }

    [Fact]
    public void MonetaryValuesAreIntegralAndPhoneIsUnique()
    {
        using var db = Context();
        var cash = db.Model.FindEntityType(typeof(CashEntry))!;
        Assert.Equal(typeof(long), cash.FindProperty(nameof(CashEntry.AmountMinor))!.ClrType);
        var user = db.Model.FindEntityType(typeof(User))!;
        Assert.Contains(user.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual([nameof(User.Phone)]));
    }

    [Fact]
    public void LedgerCannotBeDeletedThroughSaveChanges()
    {
        using var db = Context();
        var entry = new CashEntry { CourierId = Guid.NewGuid(), Kind = "Test", AmountMinor = 1, Currency = "YER", Reference = "test", CreatedAt = DateTimeOffset.UtcNow };
        db.Attach(entry);
        db.Remove(entry);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task PriceSnapshotCannotBeModifiedThroughSaveChangesAsync()
    {
        await using var db = Context();
        var entry = new PriceSnapshot { OrderId = Guid.NewGuid(), Currency = "YER", CreatedAt = DateTimeOffset.UtcNow };
        db.Attach(entry);
        db.Entry(entry).Property(x => x.TotalMinor).IsModified = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
