using FluentValidation;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Products;

public record ApproveRequest(string? Name, decimal? SalePrice, decimal? CostPrice, long? CategoryId);
public record RejectRequest(string? Reason);
public record ApproveBatchRequest(List<long>? Ids);
public record BatchFailureDto(long Id, string Message);
public record ApproveBatchResponse(List<long> Approved, List<BatchFailureDto> Failed);

public class ApproveRequestValidator : AbstractValidator<ApproveRequest>
{
    public ApproveRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => n is null || (!string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 200))
            .WithMessage("Tên sản phẩm không được để trống và tối đa 200 ký tự.");
        RuleFor(x => x.SalePrice).Must(Money).WithMessage("Giá bán phải là số nguyên từ 0.");
        RuleFor(x => x.CostPrice).Must(Money).WithMessage("Giá nhập phải là số nguyên từ 0.");
        RuleFor(x => x.CategoryId).Must(c => c is null or > 0).WithMessage("Vui lòng chọn danh mục.");
    }

    private static bool Money(decimal? p) => p is null || (p >= 0 && p <= 999_999_999_999m && p == decimal.Truncate(p.Value));
}

public class RejectRequestValidator : AbstractValidator<RejectRequest>
{
    public RejectRequestValidator()
    {
        RuleFor(x => x.Reason).Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Vui lòng nhập lý do từ chối.")
            .Must(r => r is null || r.Trim().Length <= 300).WithMessage("Lý do tối đa 300 ký tự.");
    }
}

public class ApproveBatchRequestValidator : AbstractValidator<ApproveBatchRequest>
{
    public const int MaxIds = 100;

    public ApproveBatchRequestValidator()
    {
        RuleFor(x => x.Ids).Must(i => i is { Count: > 0 }).WithMessage("Vui lòng chọn ít nhất một sản phẩm.")
            .Must(i => i is null || i.Distinct().Count() <= MaxIds).WithMessage($"Mỗi lần duyệt tối đa {MaxIds} sản phẩm.")
            .Must(i => i is null || i.All(x => x > 0)).WithMessage("Sản phẩm không hợp lệ.");
    }
}

/// <summary>Duyệt/từ chối sản phẩm do Staff tạo (UC-29, BR-58..63). Mỗi lệnh là một UPDATE nguyên tử có điều kiện `approval_status = 'Pending'` (02 mục 3.2).</summary>
[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[RequireStore]
[Route("api/products")]
public class ProductApprovalController(AppDbContext db, ICurrentStore store, ICurrentUser user, AuditContext audit, ImageLinks images) : ControllerBase
{
    private const string NotPending = "Sản phẩm không ở trạng thái chờ duyệt";

    private class Updated
    {
        public long Id { get; set; }
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public long? CreatedBy { get; set; }
        public decimal SalePrice { get; set; }
        public decimal? CostPrice { get; set; }
    }

    [HttpPost("{id:long}/approve")]
    [Audit("product.approve", AuditGroup.Catalog, "Duyệt sản phẩm")]
    public async Task<IActionResult> Approve(long id, [FromBody] ApproveRequest? r, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var before = await db.FindOrNotFoundAsync<Product>(id, ct);
        if (before.ApprovalStatus != ApprovalStatus.Pending) throw ApiException.Conflict(NotPending);
        if (r?.CategoryId is { } categoryId && !await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
            throw ApiException.Validation("categoryId", "Danh mục không tồn tại.");

        var u = await ApproveAsync(id, r, ct) ?? throw ApiException.Conflict(NotPending);
        SetApproveChanges(u, before.CreatedBy);
        if (r is not null)
        {
            audit.Diff("name", before.Name, u.Name);
            audit.Diff("category_id", before.CategoryId, r.CategoryId ?? before.CategoryId);
            audit.Diff("cost_price", before.CostPrice, u.CostPrice);
        }

        var row = await (from p in db.Products.AsNoTracking().Where(p => p.Id == id)
                         join c in db.Categories on p.CategoryId equals c.Id
                         join un in db.Units on p.UnitId equals un.Id
                         select new { P = p, Category = c.Name, Unit = un.Name }).FirstAsync(ct);
        return Ok(ProductMapper.ToDto(row.P, row.Category, row.Unit, true, images.For(row.P)));
    }

    [HttpPost("{id:long}/reject")]
    [Audit("product.reject", AuditGroup.Catalog, "Từ chối sản phẩm")]
    public async Task<IActionResult> Reject(long id, RejectRequest r, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var before = await db.FindOrNotFoundAsync<Product>(id, ct);
        if (before.ApprovalStatus != ApprovalStatus.Pending) throw ApiException.Conflict(NotPending);

        var reason = r.Reason!.Trim();
        var storeId = store.StoreId!.Value;
        var u = (await db.Database.SqlQuery<Updated>($"""
            update products
               set approval_status = 'Rejected', reviewed_by = {user.UserId}, reviewed_at = now(), reject_reason = {reason}, updated_at = now()
             where store_id = {storeId} and id = {id} and approval_status = 'Pending' and not is_deleted
            returning id, code, name, created_by, sale_price, cost_price
            """).ToListAsync(ct)).SingleOrDefault() ?? throw ApiException.Conflict(NotPending);

        SetApproveChanges(u, before.CreatedBy);
        audit.Changes!["reject_reason"] = reason;
        return Ok(new { id = u.Id, code = u.Code, approvalStatus = "Rejected", rejectReason = reason });
    }

    /// <summary>Duyệt nhiều sản phẩm trong một transaction theo id tăng dần; dòng lỗi báo riêng, mỗi dòng thành công có một dòng audit (BR-62).</summary>
    [HttpPost("approve-batch")]
    [Audit("product.approve", AuditGroup.Catalog, "Duyệt sản phẩm", OnSuccess = false)]
    public async Task<IActionResult> ApproveBatch(ApproveBatchRequest r, CancellationToken ct)
    {
        var approved = new List<long>();
        var failed = new List<BatchFailureDto>();
        var attr = new AuditAttribute("product.approve", AuditGroup.Catalog, "Duyệt sản phẩm");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var id in r.Ids!.Distinct().OrderBy(i => i))
        {
            var u = await ApproveAsync(id, null, ct);
            if (u is null)
            {
                var exists = await db.Products.AnyAsync(p => p.Id == id, ct);
                failed.Add(new(id, exists ? NotPending : "Không tìm thấy sản phẩm."));
                continue;
            }
            approved.Add(id);
            audit.Entity("Product", id);
            audit.Changes = null;
            SetApproveChanges(u, u.CreatedBy);
            AuditRecorder.Record(HttpContext, AuditRecorder.Success(HttpContext, attr));
        }
        await tx.CommitAsync(ct);
        audit.Entity("Product", string.Join(',', approved.Take(5)));
        audit.Changes = null;
        return Ok(new ApproveBatchResponse(approved, failed));
    }

    private async Task<Updated?> ApproveAsync(long id, ApproveRequest? e, CancellationToken ct)
    {
        var storeId = store.StoreId!.Value;
        var name = e?.Name?.Trim();
        return (await db.Database.SqlQuery<Updated>($"""
            update products
               set approval_status = 'Approved', reviewed_by = {user.UserId}, reviewed_at = now(), reject_reason = null,
                   name = coalesce({name}, name), sale_price = coalesce({e?.SalePrice}, sale_price),
                   cost_price = coalesce({e?.CostPrice}, cost_price), category_id = coalesce({e?.CategoryId}, category_id),
                   version = version + 1, updated_at = now()
             where store_id = {storeId} and id = {id} and approval_status = 'Pending' and not is_deleted
            returning id, code, name, created_by, sale_price, cost_price
            """).ToListAsync(ct)).SingleOrDefault();
    }

    private void SetApproveChanges(Updated u, long? createdBy) =>
        audit.Changes = new()
        {
            ["code"] = u.Code, ["created_by"] = createdBy, ["reviewed_by"] = user.UserId, ["sale_price"] = u.SalePrice,
        };
}
