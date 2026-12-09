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

// Internal operations. HTTP exposure requires separate acceptance and contract review.
public sealed class PostgresMealAdministration(DaqeeqaDbContext db,IClock clock,IStaffPermissionService permissions):IMealAdministration
{
    private static string Version(uint v)=>Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(v.ToString(CultureInfo.InvariantCulture)));
    private Task<bool> Allowed(Guid actor,CancellationToken ct)=>permissions.AllowsAsync(actor,StaffPermission.ManageCatalog,ct);
    private static bool ValidToken(string? token,int max)=>!string.IsNullOrWhiteSpace(token)&&token.Length<=max;
    private void Audit(Guid actor,Guid target,string type,string action,string correlation)
        =>db.Add(new AuditEntry{ActorId=actor,TargetId=target,TargetType=type,Action=action,CorrelationId=correlation,OccurredAt=clock.UtcNow});
    private static MenuAdminView View(Menu m)=>new(m.Id,m.RestaurantId,m.Name,m.IsActive,Version(m.Version));
    private static MealAdminView View(Meal m,IEnumerable<OptionGroup> groups,IEnumerable<MealOption> options)
    {
        var lookup=options.ToLookup(o=>o.OptionGroupId);
        return new(m.Id,m.MenuId,m.CategoryId,m.Name,m.Description,m.AmountMinor,m.Currency,m.IsAvailable,Version(m.Version),
            groups.OrderBy(g=>g.Id).Select(g=>new OptionGroupRead(g.Id,g.Name,g.MinSelections,g.MaxSelections,
                lookup[g.Id].OrderBy(o=>o.Id).Select(o=>new MealOptionRead(o.Id,o.Name,o.AmountMinor,o.Currency,o.IsAvailable)).ToArray())).ToArray());
    }

    public async Task<CatalogWriteResult<MenuAdminView>> GetMenuAsync(Guid actor,Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        var m=await db.Set<Menu>().AsNoTracking().SingleOrDefaultAsync(m=>m.Id==id,ct);
        if(m is null)return new(CatalogWriteOutcome.NotFound);
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(m));
    }

    public async Task<CatalogWriteResult<MenuAdminView>> CreateMenuAsync(Guid actor,Guid restaurantId,string name,bool active,string correlationId,CancellationToken ct)
    {
        if(!MealManagementRules.ValidName(name)||!ValidToken(correlationId,128))return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        if(!await db.Set<Restaurant>().AnyAsync(r=>r.Id==restaurantId,ct))return new(CatalogWriteOutcome.NotFound);
        var menu=new Menu{RestaurantId=restaurantId,Name=name.Trim(),IsActive=active};
        db.Add(menu);Audit(actor,menu.Id,"Menu","catalog.menu.created",correlationId);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(menu));
    }

    public async Task<CatalogWriteResult<MenuAdminView>> UpdateMenuAsync(Guid actor,Guid id,string name,bool active,string version,string correlationId,CancellationToken ct)
    {
        if(!MealManagementRules.ValidName(name)||!ValidToken(correlationId,128)||!ValidToken(version,64))return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        var m=await db.Set<Menu>().SingleOrDefaultAsync(m=>m.Id==id,ct);
        if(m is null)return new(CatalogWriteOutcome.NotFound);
        await db.Entry(m).ReloadAsync(ct);
        if(Version(m.Version)!=version)return new(CatalogWriteOutcome.Conflict);
        m.Name=name.Trim();m.IsActive=active;db.Entry(m).Property(x=>x.IsActive).IsModified=true;
        Audit(actor,id,"Menu","catalog.menu.updated",correlationId);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(CatalogWriteOutcome.Conflict);}
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(m));
    }

    private async Task<(List<OptionGroup> Groups,List<MealOption> Options)> Children(Guid id,bool tracked,CancellationToken ct)
    {
        IQueryable<OptionGroup> g=db.Set<OptionGroup>();IQueryable<MealOption> o=db.Set<MealOption>();
        if(!tracked){g=g.AsNoTracking();o=o.AsNoTracking();}
        var groups=await g.Where(x=>x.MealId==id).OrderBy(x=>x.Id).Take(21).ToListAsync(ct);
        var ids=groups.Select(x=>x.Id).ToArray();
        var options=await o.Where(x=>ids.Contains(x.OptionGroupId)).OrderBy(x=>x.Id).Take(401).ToListAsync(ct);
        return (groups,options);
    }

    private static bool Bounded(List<OptionGroup> groups,List<MealOption> options)
        =>groups.Count<=MealManagementRules.MaxGroups&&options.Count<=400&&options.GroupBy(x=>x.OptionGroupId).All(x=>x.Count()<=MealManagementRules.MaxOptionsPerGroup);

    public async Task<CatalogWriteResult<MealAdminView>> GetMealAsync(Guid actor,Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        var m=await db.Set<Meal>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(m is null)return new(CatalogWriteOutcome.NotFound);
        var (groups,options)=await Children(id,false,ct);
        if(!Bounded(groups,options))return new(CatalogWriteOutcome.Invalid);
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(m,groups,options));
    }

    private void Apply(Meal m,MealEdit edit,List<OptionGroup> groups,List<MealOption> options)
    {
        m.CategoryId=edit.CategoryId;m.Name=edit.Name.Trim();m.Description=edit.Description?.Trim();
        m.AmountMinor=edit.AmountMinor;m.IsAvailable=edit.IsAvailable;
        foreach(var input in edit.Groups)
        {
            var g=input.Id.HasValue?groups.Single(x=>x.Id==input.Id):new OptionGroup{MealId=m.Id,Name=input.Name.Trim()};
            if(input.Id is null){db.Add(g);groups.Add(g);}
            g.Name=input.Name.Trim();g.MinSelections=input.MinSelections;g.MaxSelections=input.MaxSelections;
            foreach(var item in input.Options)
            {
                var o=item.Id.HasValue?options.Single(x=>x.Id==item.Id):new MealOption{OptionGroupId=g.Id,Name=item.Name.Trim(),Currency=m.Currency};
                if(item.Id is null){db.Add(o);options.Add(o);}
                o.Name=item.Name.Trim();o.AmountMinor=item.AmountMinor;o.IsAvailable=item.IsAvailable;
            }
        }
    }

    public async Task<CatalogWriteResult<MealAdminView>> CreateMealAsync(Guid actor,Guid menuId,MealEdit edit,string correlationId,CancellationToken ct)
    {
        if(!MealManagementRules.IsValid(edit)||!MealManagementRules.PreservesIdentities(edit,[],[])||!ValidToken(correlationId,128))
            return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        if(!await db.Set<Menu>().AnyAsync(x=>x.Id==menuId,ct)||!await db.Set<Category>().AnyAsync(x=>x.Id==edit.CategoryId,ct))
            return new(CatalogWriteOutcome.NotFound);
        var m=new Meal{MenuId=menuId,Name=edit.Name.Trim(),Currency="YER"};
        db.Add(m);List<OptionGroup> groups=[];List<MealOption> options=[];
        Apply(m,edit,groups,options);Audit(actor,m.Id,"Meal","catalog.meal.created",correlationId);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(m,groups,options));
    }

    public async Task<CatalogWriteResult<MealAdminView>> UpdateMealAsync(Guid actor,Guid id,MealEdit edit,string version,string correlationId,CancellationToken ct)
    {
        if(!MealManagementRules.IsValid(edit)||!ValidToken(version,64)||!ValidToken(correlationId,128))return new(CatalogWriteOutcome.Invalid);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
        await IdentityWriteLocks.Administration(db,ct);
        if(!await Allowed(actor,ct))return new(CatalogWriteOutcome.Forbidden);
        var m=await db.Set<Meal>().SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(m is null)return new(CatalogWriteOutcome.NotFound);
        await db.Entry(m).ReloadAsync(ct);
        if(Version(m.Version)!=version)return new(CatalogWriteOutcome.Conflict);
        if(m.Currency!="YER")return new(CatalogWriteOutcome.Invalid);
        if(!await db.Set<Category>().AnyAsync(x=>x.Id==edit.CategoryId,ct))return new(CatalogWriteOutcome.NotFound);
        var (groups,options)=await Children(id,true,ct);
        if(!Bounded(groups,options)||options.Any(x=>x.Currency!=m.Currency)||!MealManagementRules.PreservesIdentities(edit,groups,options))
            return new(CatalogWriteOutcome.Invalid);
        Apply(m,edit,groups,options);
        // A change only to children still invalidates the aggregate version.
        db.Entry(m).Property(x=>x.IsAvailable).IsModified=true;
        Audit(actor,id,"Meal","catalog.meal.updated",correlationId);
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){return new(CatalogWriteOutcome.Conflict);}
        await tx.CommitAsync(ct);return new(CatalogWriteOutcome.Success,View(m,groups,options));
    }
}
