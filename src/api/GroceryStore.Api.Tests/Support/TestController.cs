using FluentValidation;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Tests.Support;

public record TestBody(string? Name, int? Qty);

public class TestBodyValidator : AbstractValidator<TestBody>
{
    public TestBodyValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên không được để trống.");
        RuleFor(x => x.Qty).GreaterThan(0).WithMessage("Số lượng phải lớn hơn 0.");
    }
}

/// <summary>Endpoint chỉ dùng trong test để thử hạ tầng (lỗi, tenant, audit) khi chưa có endpoint nghiệp vụ.</summary>
[ApiController]
[Route("api/_test")]
[Authorize]
public class TestController(AppDbContext db, ICurrentStore store, AuditContext audit) : ControllerBase
{
    [AllowAnonymous, HttpGet("ping")]
    public IActionResult Ping() => Ok(new { ok = true });

    [HttpGet("boom")]
    public IActionResult Boom() => throw new InvalidOperationException("secret detail");

    [HttpGet("store")]
    public IActionResult CurrentStoreId() => Ok(new { storeId = store.StoreId });

    [RequireStore, HttpGet("require-store")]
    public IActionResult RequireStoreEndpoint() => Ok();

    [Authorize(Roles = "Admin,SuperAdmin"), HttpGet("admin-only")]
    public IActionResult AdminOnly() => Ok();

    [HttpPost("validated")]
    public IActionResult Validated(TestBody body) => Ok(body);

    [RequireStore, HttpGet("categories")]
    public async Task<IActionResult> Categories() =>
        Ok(await db.Categories.OrderBy(c => c.Id).Select(c => new { c.Id, c.Name, c.StoreId }).ToListAsync());

    [RequireStore, HttpGet("categories/{id:long}")]
    public async Task<IActionResult> Category(long id)
    {
        var c = await db.FindOrNotFoundAsync<Category>(id);
        return Ok(new { c.Id, c.Name, c.StoreId });
    }

    [RequireStore, HttpPost("categories")]
    [Audit("test.category_create", AuditGroup.Catalog, "Tạo danh mục thử")]
    public async Task<IActionResult> CreateCategory(TestBody body)
    {
        var c = new Category { Name = body.Name! };
        db.Categories.Add(c);
        await db.SaveChangesAsync();
        audit.Entity("Category", c.Id);
        return Ok(new { c.Id, c.Name, c.StoreId });
    }

    [RequireStore, HttpPut("products/{id:long}/price")]
    [Audit("test.product_update", AuditGroup.Catalog, "Sửa sản phẩm thử")]
    public async Task<IActionResult> UpdatePrice(long id, TestBody body)
    {
        var p = await db.FindOrNotFoundAsync<Product>(id);
        audit.Entity("Product", p.Id);
        audit.Diff("sale_price", p.SalePrice, (decimal)body.Qty!.Value);
        audit.Diff("password", "a", "b");
        p.SalePrice = body.Qty.Value;
        await db.SaveChangesAsync();
        return Ok();
    }

    [RequireStore, HttpPost("product-ref/{categoryId:long}")]
    public async Task<IActionResult> ProductWithCategory(long categoryId)
    {
        var unitId = await db.Units.Select(u => u.Id).FirstAsync();
        db.Products.Add(new Product { Code = "SP999999", Name = "Tham chiếu chéo", CategoryId = categoryId, UnitId = unitId, SalePrice = 1000 });
        await db.SaveChangesAsync();
        return Ok();
    }

    [RequireStore, HttpPost("audited")]
    [Audit("test.audited", AuditGroup.Account, "Thao tác thử")]
    public IActionResult Audited(TestBody body)
    {
        audit.Changes = new() { ["name"] = body.Name, ["password"] = "Secret@123", ["refreshToken"] = "abc", ["resetLink"] = "x" };
        return Ok();
    }

    [RequireStore, HttpPost("audited-big")]
    [Audit("test.audited_big", AuditGroup.Account, "Thao tác thử lớn")]
    public IActionResult AuditedBig()
    {
        audit.Changes = new() { ["small"] = "x" };
        for (var i = 0; i < 20; i++) audit.Changes[$"f{i}"] = new string('a', 500);
        return Ok();
    }

    [RequireStore, HttpPost("sale-rollback")]
    [Audit("test.sale", AuditGroup.Invoice, "Bán hàng thử")]
    public async Task<IActionResult> SaleRollback()
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        db.Categories.Add(new Category { Name = "tmp-rollback" });
        await db.SaveChangesAsync();
        throw new InvalidOperationException("lỗi giữa chừng");
    }
}
