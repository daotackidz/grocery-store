using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Catalog;

[ApiController]
[Authorize]
[RequireStore]
[Route("api/units")]
public class UnitsController(AppDbContext db, ICurrentStore store, ICurrentUser user, AuditContext audit) : ControllerBase
{
    [HttpGet]
    [Audit("catalog.unit_list", AuditGroup.Catalog, "Xem đơn vị tính", OnSuccess = false)]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var counts = await db.Products.GroupBy(p => p.UnitId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var items = await db.Units.OrderBy(u => u.Name).ThenBy(u => u.Id).ToListAsync(ct);
        return Ok(new ItemsResponse<UnitDto>(items.Select(u => UnitDto.From(u, counts.GetValueOrDefault(u.Id))).ToList()));
    }

    [HttpPost, RequireProductPermission]
    [Audit("catalog.unit_create", AuditGroup.Catalog, "Thêm đơn vị tính")]
    public async Task<IActionResult> Create(UnitRequest r, CancellationToken ct)
    {
        var name = r.Name!.Trim();
        if (await db.Units.AnyAsync(u => u.Name.ToLower() == name.ToLower(), ct)) throw Duplicate();
        var unit = new Unit { Name = name };
        db.Units.Add(unit);
        await SaveAsync(ct);
        audit.Entity("Unit", unit.Id);
        return StatusCode(201, UnitDto.From(unit, 0));
    }

    [HttpPut("{id:long}"), RequireProductPermission]
    [Audit("catalog.unit_update", AuditGroup.Catalog, "Sửa đơn vị tính")]
    public async Task<IActionResult> Update(long id, UnitRequest r, CancellationToken ct)
    {
        var unit = await db.FindOrNotFoundAsync<Unit>(id, ct);
        audit.Entity("Unit", id);
        var name = r.Name!.Trim();
        if (await db.Units.AnyAsync(u => u.Id != id && u.Name.ToLower() == name.ToLower(), ct)) throw Duplicate();
        audit.Diff("name", unit.Name, name);
        unit.Name = name;
        await SaveAsync(ct);
        return Ok(UnitDto.From(unit, await db.Products.CountAsync(p => p.UnitId == id, ct)));
    }

    [HttpDelete("{id:long}"), Authorize(Roles = "Admin,SuperAdmin")]
    [Audit("catalog.unit_delete", AuditGroup.Catalog, "Xóa đơn vị tính")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        audit.Entity("Unit", id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"select id from units where id = {id} and store_id = {store.StoreId} and not is_deleted for update", ct);
        var unit = await db.FindOrNotFoundAsync<Unit>(id, ct);
        var used = await db.Products.CountAsync(p => p.UnitId == id, ct);
        if (used > 0) throw new ApiException(409, "IN_USE", $"Còn {used} sản phẩm đang dùng đơn vị tính này.");
        unit.IsDeleted = true;
        unit.DeletedAt = DateTime.UtcNow;
        unit.DeletedBy = user.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private static ApiException Duplicate() => new(409, "NAME_DUPLICATED", "Tên đơn vị tính đã tồn tại.");

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw Duplicate();
        }
    }
}
