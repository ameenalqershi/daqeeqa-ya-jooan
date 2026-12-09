using System.Globalization;
using Daqeeqa.Application.Catalog;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.Infrastructure.Catalog;

// Internal administration use cases; no HTTP registration until the administrative acceptance boundary is reviewed.
public sealed class PostgresCatalogAdministration(DaqeeqaDbContext db,IClock clock,IStaffPermissionService permissions):ICatalogAdministration
{
    private static string Version(uint version)=>Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(version.ToString(CultureInfo.InvariantCulture)));
    private Task<bool> Allowed(Guid actor,CancellationToken ct)=>permissions.AllowsAsync(actor,StaffPermission.ManageCatalog,ct);
    private static bool ValidCorrelation(string? value)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=128;
    private static bool ValidVersion(string? value)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=64;
    private static CategoryAdminView View(Category row)=>new(row.Id,row.Name,row.SortOrder,row.IsActive,Version(row.Version));
    private static RestaurantAdminView View(Restaurant row,IReadOnlyList<OpeningInterval> hours)
        =>new(row.Id,row.Name,row.Phone,row.Address,row.Status,Version(row.Version),hours);
    private async Task<OpeningInterval[]> Hours(Guid id,CancellationToken ct)
        =>await db.Set<RestaurantOpeningInterval>().AsNoTracking().Where(x=>x.RestaurantId==id)
            .OrderBy(x=>x.Day).ThenBy(x=>x.StartMinute).Select(x=>new OpeningInterval(x.Day,x.StartMinute,x.EndMinute)).ToArrayAsync(ct);
    private void AddHours(Guid id,IEnumerable<OpeningInterval> hours)
    {
        foreach(var hour in hours)
            db.Add(new RestaurantOpeningInterval{RestaurantId=id,Day=hour.Day,StartMinute=hour.StartMinute,EndMinute=hour.EndMinute});
    }
    private void Audit(Guid actor,Guid target,string type,string action,string correlation)
        =>db.Add(new AuditEntry{ActorId=actor,TargetId=target,TargetType=type,Action=action,CorrelationId=correlation,OccurredAt=clock.UtcNow});

    public async Task<CatalogWriteResult<RestaurantAdminView>> GetRestaurantAsync(Guid actorId,Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actorId,ct))return new(CatalogWriteOutcome.Forbidden);
        var row=await db.Set<Restaurant>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row is null)return new(CatalogWriteOutcome.NotFound);
        var result=View(row,await Hours(id,ct));
        await tx.CommitAsync(ct);
        return new(CatalogWriteOutcome.Success,result);
    }

    public async Task<CatalogWriteResult<RestaurantAdminView>> CreateRestaurantAsync(Guid actorId,RestaurantEdit input,string correlationId,CancellationToken ct)
    {
        if(!ValidCorrelation(correlationId)||input is null||!CatalogManagementRules.TryRestaurant(input.Name,input.Phone,input.Address,input.Status,input.Hours,out var name,out var phone,out var address))
            return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actorId,ct))return new(CatalogWriteOutcome.Forbidden);
        var row=new Restaurant{Name=name,Phone=phone,Address=address,Status=input.Status,CreatedAt=clock.UtcNow};
        db.Add(row);AddHours(row.Id,input.Hours);
        Audit(actorId,row.Id,"Restaurant","catalog.restaurant.created",correlationId);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(CatalogWriteOutcome.Success,View(row,input.Hours.OrderBy(h=>h.Day).ThenBy(h=>h.StartMinute).ToArray()));
    }

    public async Task<CatalogWriteResult<RestaurantAdminView>> UpdateRestaurantAsync(Guid actorId,Guid id,RestaurantEdit input,string version,string correlationId,CancellationToken ct)
    {
        if(!ValidVersion(version)||!ValidCorrelation(correlationId)||input is null||!CatalogManagementRules.TryRestaurant(input.Name,input.Phone,input.Address,input.Status,input.Hours,out var name,out var phone,out var address))
            return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actorId,ct))return new(CatalogWriteOutcome.Forbidden);
        var row=await db.Set<Restaurant>().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row is null)return new(CatalogWriteOutcome.NotFound);
        await db.Entry(row).ReloadAsync(ct);
        if(Version(row.Version)!=version)return new(CatalogWriteOutcome.Conflict);
        row.Name=name;row.Phone=phone;row.Address=address;row.Status=input.Status;
        // Always advance parent version, even when only the schedule changes.
        db.Entry(row).Property(x=>x.Status).IsModified=true;
        await db.Set<RestaurantOpeningInterval>().Where(x=>x.RestaurantId==id).ExecuteDeleteAsync(ct);
        AddHours(id,input.Hours);
        Audit(actorId,id,"Restaurant","catalog.restaurant.updated",correlationId);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(CatalogWriteOutcome.Conflict);}
        await tx.CommitAsync(ct);
        return new(CatalogWriteOutcome.Success,View(row,input.Hours.OrderBy(h=>h.Day).ThenBy(h=>h.StartMinute).ToArray()));
    }

    public async Task<CatalogWriteResult<CategoryAdminView>> GetCategoryAsync(Guid actorId,Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actorId,ct))return new(CatalogWriteOutcome.Forbidden);
        var row=await db.Set<Category>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row is null)return new(CatalogWriteOutcome.NotFound);
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(row));
    }

    public async Task<CatalogWriteResult<CategoryAdminView>> CreateCategoryAsync(Guid actorId,CategoryEdit input,string correlationId,CancellationToken ct)
    {
        if(!ValidCorrelation(correlationId)||input is null||!CatalogManagementRules.TryCategory(input.Name,input.SortOrder,out var name))
            return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actorId,ct))return new(CatalogWriteOutcome.Forbidden);
        var row=new Category{Name=name,SortOrder=input.SortOrder,IsActive=input.IsActive};
        db.Add(row);Audit(actorId,row.Id,"Category","catalog.category.created",correlationId);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(CatalogWriteOutcome.Success,View(row));
    }

    public async Task<CatalogWriteResult<CategoryAdminView>> UpdateCategoryAsync(Guid actorId,Guid id,CategoryEdit input,string version,string correlationId,CancellationToken ct)
    {
        if(!ValidVersion(version)||!ValidCorrelation(correlationId)||input is null||!CatalogManagementRules.TryCategory(input.Name,input.SortOrder,out var name))
            return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actorId,ct))return new(CatalogWriteOutcome.Forbidden);
        var row=await db.Set<Category>().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(row is null)return new(CatalogWriteOutcome.NotFound);
        await db.Entry(row).ReloadAsync(ct);
        if(Version(row.Version)!=version)return new(CatalogWriteOutcome.Conflict);
        row.Name=name;row.SortOrder=input.SortOrder;row.IsActive=input.IsActive;
        db.Entry(row).Property(x=>x.IsActive).IsModified=true;
        Audit(actorId,id,"Category","catalog.category.updated",correlationId);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(CatalogWriteOutcome.Conflict);}
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(row));
    }
}
