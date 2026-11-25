using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Products;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Stock;

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[RequireStore]
public class StockController(AppDbContext db, ICurrentStore store, ICurrentUser user, AuditContext audit) : ControllerBase
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private class Locked
    {
        public string Code { get; set; } = "";
        public int StockQty { get; set; }
        public bool TrackStock { get; set; }
    }

    /// <summary>Khóa dòng sản phẩm như bán/hủy hóa đơn nên chuỗi sổ tồn luôn liên tục dù có bán song song (BR-20, BR-20a).</summary>
    [HttpPost("api/products/{id:long}/stock-adjustments")]
    [Audit("stock.adjust", AuditGroup.Stock, "Điều chỉnh tồn")]
    public async Task<IActionResult> Adjust(long id, AdjustStockRequest r, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var storeId = store.StoreId!.Value;
        var newQty = r.NewQty!.Value;
        var reason = r.Reason!.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = (await db.Database.SqlQuery<Locked>($"select code, stock_qty, track_stock from products where id = {id} and store_id = {storeId} and is_live for update").ToListAsync(ct)).SingleOrDefault();
        if (row is null) throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
        if (!row.TrackStock) throw ApiException.Validation("newQty", "Sản phẩm không theo dõi tồn nên không điều chỉnh được.");
        if (row.StockQty == newQty) throw ApiException.Validation("newQty", "Tồn không thay đổi.");

        await db.Database.ExecuteSqlAsync($"update products set stock_qty = {newQty}, updated_at = now() where id = {id} and store_id = {storeId}", ct);
        var movement = new StockMovement
        {
            ProductId = id, MovementType = MovementType.Adjust, QuantityDelta = newQty - row.StockQty, QtyBefore = row.StockQty, QtyAfter = newQty,
            Reason = reason, CreatedBy = user.UserId!.Value, CreatedAt = DateTime.UtcNow, // sau khi đã khóa dòng (BUG-043)
        };
        db.StockMovements.Add(movement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        audit.Changes = new() { ["code"] = row.Code, ["reason"] = reason };
        audit.Diff("stock_qty", row.StockQty, newQty);
        return Ok(new StockAdjustmentDto(movement.Id, id, movement.QtyBefore, movement.QtyAfter, movement.QuantityDelta, reason, movement.CreatedAt));
    }

    [HttpGet("api/stock-movements")]
    [Audit("stock.list", AuditGroup.Stock, "Xem sổ tồn", OnSuccess = false)]
    public async Task<IActionResult> List(long? productId, string? search, string? type, string? dateFrom, string? dateTo, long? userId, string? invoiceNo,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1) throw ApiException.Validation("page", "Trang phải từ 1.");
        if (pageSize is < 1 or > 100) throw ApiException.Validation("pageSize", "Số dòng mỗi trang từ 1 đến 100.");
        MovementType? movementType = null;
        if (!string.IsNullOrEmpty(type))
        {
            if (!Enum.TryParse<MovementType>(type, out var t) || !Enum.IsDefined(t))
                throw ApiException.Validation("type", "Loại phải là Initial, Sale, SaleCancel hoặc Adjust.");
            movementType = t;
        }
        var fromDay = ParseDay(dateFrom, "dateFrom");
        var toDay = ParseDay(dateTo, "dateTo");
        if (fromDay > toDay) throw ApiException.Validation("dateTo", "Đến ngày phải sau hoặc bằng từ ngày.");

        // Ngày theo giờ Việt Nam (UTC+7, không có giờ mùa hè); mặc định 30 ngày gần nhất.
        var fromUtc = fromDay is { } f ? ToUtc(f) : DateTime.UtcNow.AddDays(-30);
        var query = from m in db.StockMovements.AsNoTracking().Where(m => m.CreatedAt >= fromUtc)
                    join p in db.Products.IgnoreQueryFilters(["soft_delete"]) on m.ProductId equals p.Id
                    join u in db.Users on m.CreatedBy equals u.Id
                    join i in db.Invoices on m.RefId equals (long?)i.Id into invoices
                    from i in invoices.DefaultIfEmpty()
                    select new { M = m, p.Code, p.Name, p.IsDeleted, UserName = u.FullName, InvoiceNo = m.RefType == "Invoice" ? i.InvoiceNo : null };
        if (toDay is { } d) { var toUtc = ToUtc(d.AddDays(1)); query = query.Where(x => x.M.CreatedAt < toUtc); }
        if (productId is not null) query = query.Where(x => x.M.ProductId == productId);
        if (movementType is not null) query = query.Where(x => x.M.MovementType == movementType);
        if (userId is not null) query = query.Where(x => x.M.CreatedBy == userId);
        if (!string.IsNullOrWhiteSpace(invoiceNo))
        {
            var q = Like(invoiceNo);
            query = query.Where(x => x.InvoiceNo != null && EF.Functions.ILike(x.InvoiceNo, q, "\\"));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var ids = await ProductSearch.IdsAsync(db, store.StoreId!.Value, search, ct, liveOnly: false);
            query = query.Where(x => ids.Contains(x.M.ProductId));
        }

        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.M.CreatedAt).ThenByDescending(x => x.M.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = rows.Select(x => new StockMovementDto(x.M.Id, x.M.CreatedAt, x.M.ProductId, x.Code, x.Name, x.IsDeleted, x.M.MovementType.ToString(),
            x.M.QuantityDelta, x.M.QtyBefore, x.M.QtyAfter, x.M.RefType, x.M.RefId, x.InvoiceNo, x.M.Reason, x.M.CreatedBy, x.UserName)).ToList();
        return Ok(new StockMovementPage(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static string Like(string s) => "%" + s.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private static DateTime ToUtc(DateOnly day) => new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), VietnamOffset).UtcDateTime;

    private static DateOnly? ParseDay(string? s, string field)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (!DateOnly.TryParseExact(s.Trim(), "yyyy-MM-dd", out var d)) throw ApiException.Validation(field, "Ngày phải có dạng yyyy-MM-dd.");
        return d;
    }
}
