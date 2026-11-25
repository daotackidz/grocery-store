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
[Route("api/categories")]
public class CategoriesController(AppDbContext db, ICurrentStore store, ICurrentUser user, AuditContext audit) : ControllerBase
{
    [HttpGet]
    [Audit("catalog.category_list", AuditGroup.Catalog, "Xem danh mục", OnSuccess = false)]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var counts = await db.Products.GroupBy(p => p.CategoryId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var items = await db.Categories.OrderBy(c => c.Name).ThenBy(c => c.Id).ToListAsync(ct);
        return Ok(new ItemsResponse<CategoryDto>(items.Select(c => CategoryDto.From(c, counts.GetValueOrDefault(c.Id))).ToList()));
    }

    [HttpPost, RequireProductPermission]
    [Audit("catalog.category_create", AuditGroup.Catalog, "Thêm danh mục")]
    public async Task<IActionResult> Create(CategoryRequest r, CancellationToken ct)
    {
        var name = r.Name!.Trim();
        if (await db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower(), ct)) throw Duplicate();
        var category = new Category { Name = name, Note = NullIfBlank(r.Note) };
        db.Categories.Add(category);
        await SaveAsync(ct);
        audit.Entity("Category", category.Id);
        return StatusCode(201, CategoryDto.From(category, 0));
    }

    [HttpPut("{id:long}"), RequireProductPermission]
    [Audit("catalog.category_update", AuditGroup.Catalog, "Sửa danh mục")]
    public async Task<IActionResult> Update(long id, CategoryRequest r, CancellationToken ct)
    {
        var category = await db.FindOrNotFoundAsync<Category>(id, ct);
        audit.Entity("Category", id);
        var name = r.Name!.Trim();
        if (await db.Categories.AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower(), ct)) throw Duplicate();
        audit.Diff("name", category.Name, name);
        audit.Diff("note", category.Note, NullIfBlank(r.Note));
        category.Name = name;
        category.Note = NullIfBlank(r.Note);
        await SaveAsync(ct);
        return Ok(CategoryDto.From(category, await db.Products.CountAsync(p => p.CategoryId == id, ct)));
    }

    [HttpDelete("{id:long}"), Authorize(Roles = "Admin,SuperAdmin")]
    [Audit("catalog.category_delete", AuditGroup.Catalog, "Xóa danh mục")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        audit.Entity("Category", id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Khóa dòng: tạo sản phẩm song song (khóa share cùng dòng) xếp hàng với việc đếm và xóa.
        await db.Database.ExecuteSqlAsync($"select id from categories where id = {id} and store_id = {store.StoreId} and not is_deleted for update", ct);
        var category = await db.FindOrNotFoundAsync<Category>(id, ct);
        var used = await db.Products.CountAsync(p => p.CategoryId == id, ct);
        if (used > 0) throw new ApiException(409, "IN_USE", $"Còn {used} sản phẩm đang dùng danh mục này.");
        category.IsDeleted = true;
        category.DeletedAt = DateTime.UtcNow;
        category.DeletedBy = user.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private static ApiException Duplicate() => new(409, "NAME_DUPLICATED", "Tên danh mục đã tồn tại.");
    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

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
