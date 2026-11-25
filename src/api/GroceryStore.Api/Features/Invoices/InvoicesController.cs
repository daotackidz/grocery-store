using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Products;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Invoices;

[ApiController]
[Authorize]
[RequireStore]
[Route("api/invoices")]
public class InvoicesController(AppDbContext db, ICurrentStore store, ICurrentUser user, AuditContext audit) : ControllerBase
{
    private class Locked
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public decimal SalePrice { get; set; }
        public string UnitName { get; set; } = "";
        public bool TrackStock { get; set; }
        public int QtyAfter { get; set; }
    }

    [HttpPost]
    [Audit("invoice.create", AuditGroup.Invoice, "Tạo hóa đơn")]
    public async Task<IActionResult> Create(CreateInvoiceRequest r, CancellationToken ct)
    {
        var storeId = store.StoreId!.Value;
        var requestId = r.ClientRequestId!.Value;

        var existing = await LoadByRequestAsync(requestId, ct);
        if (existing is not null) return Replay(existing);

        var lines = r.Items!;
        var method = r.PaymentMethod!.Value;
        var sellerName = await db.Users.Where(u => u.Id == user.UserId).Select(u => u.FullName).FirstAsync(ct);
        var isScale = (InvoiceLineRequest l) => !string.IsNullOrWhiteSpace(l.ScaleBarcode);
        var wanted = lines.Where(l => !isScale(l)).GroupBy(l => l.ProductId).OrderBy(g => g.Key).Select(g => (Id: g.Key, Qty: g.Sum(l => l.Quantity))).ToList();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var businessDate = (await db.Database.SqlQuery<DateOnly>($"select (now() at time zone 'Asia/Ho_Chi_Minh')::date as \"Value\"").ToListAsync(ct)).Single();

        // Thứ tự product_id tăng dần để hai giỏ A+B và B+A không khóa chéo (02 mục 5.2).
        var found = new Dictionary<long, Locked>();
        var missing = new List<long>();
        foreach (var (id, qty) in wanted)
        {
            var row = (await db.Database.SqlQuery<Locked>($"""
                update products
                   set stock_qty = case when track_stock then stock_qty - {qty} else stock_qty end, updated_at = now()
                 where store_id = {storeId} and id = {id} and is_live
                returning code, name, sale_price, track_stock, stock_qty as qty_after,
                    (select name from units u where u.store_id = products.store_id and u.id = unit_id) as unit_name
                """).ToListAsync(ct)).SingleOrDefault();
            if (row is null) missing.Add(id); else found[id] = row;
        }
        if (missing.Count > 0)
            throw new ApiException(422, "PRODUCT_UNAVAILABLE", null,
                new Dictionary<string, string[]> { ["productId"] = missing.Select(i => i.ToString()).ToArray() });

        var changes = lines.Where(l => !isScale(l) && l.UnitPrice != found[l.ProductId].SalePrice).GroupBy(l => l.ProductId)
            .Select(g => new PriceChangeDto(g.Key, g.First().UnitPrice!.Value, found[g.Key].SalePrice)).ToList();
        if (changes.Count > 0) throw new ApiException(409, "PRICE_CHANGED") { Details = new { priceChanges = changes } };

        var scaleLines = await DecodeScaleLinesAsync(lines, storeId, ct);
        var total = lines.Select((l, i) => isScale(l) ? scaleLines[i].Amount : found[l.ProductId].SalePrice * l.Quantity).Sum();
        decimal cash;
        if (method == PaymentMethod.Cash)
        {
            cash = r.CashReceived ?? 0;
            if (cash < total) throw ApiException.Validation("cashReceived", "Chưa đủ tiền.");
        }
        else cash = total;

        var counterKey = $"invoice:{businessDate:yyyyMMdd}";
        var next = (await db.Database.SqlQuery<int>($"""
            insert into store_counters (store_id, counter_key, last_value) values ({storeId}, {counterKey}, 1)
            on conflict (store_id, counter_key) do update set last_value = store_counters.last_value + 1, updated_at = now()
            returning last_value as "Value"
            """).ToListAsync(ct)).Single();

        var invoice = new Invoice
        {
            InvoiceNo = $"HD{businessDate:yyyyMMdd}-{next:D4}", BusinessDate = businessDate, SellerId = user.UserId!.Value, SellerName = sellerName,
            PaymentMethod = method, TotalAmount = total, CashReceived = cash, ChangeAmount = cash - total,
            Note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim(), ClientRequestId = requestId,
        };
        db.Invoices.Add(invoice);
        try
        {
            await db.SaveChangesAsync(ct);
            for (var i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                if (isScale(l))
                {
                    var s = scaleLines[i];
                    db.InvoiceItems.Add(new InvoiceItem
                    {
                        InvoiceId = invoice.Id, ProductId = s.ProductId, ProductCode = s.Code, ProductName = s.Name, UnitName = s.UnitName,
                        UnitPrice = s.Amount, Quantity = 1, LineTotal = s.Amount, IsScaleItem = true,
                    });
                    continue;
                }
                var p = found[l.ProductId];
                db.InvoiceItems.Add(new InvoiceItem
                {
                    InvoiceId = invoice.Id, ProductId = l.ProductId, ProductCode = p.Code, ProductName = p.Name, UnitName = p.UnitName,
                    UnitPrice = p.SalePrice, Quantity = l.Quantity, LineTotal = p.SalePrice * l.Quantity,
                });
            }
            foreach (var (id, qty) in wanted.Where(w => found[w.Id].TrackStock))
            {
                var after = found[id].QtyAfter;
                db.StockMovements.Add(new StockMovement
                {
                    ProductId = id, MovementType = MovementType.Sale, QuantityDelta = -qty, QtyBefore = after + qty, QtyAfter = after,
                    RefType = "Invoice", RefId = invoice.Id, CreatedBy = user.UserId!.Value, CreatedAt = DateTime.UtcNow,
                });
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var again = await LoadByRequestAsync(requestId, ct);
            if (again is null) throw;
            return Replay(again);
        }

        audit.Entity("Invoice", invoice.Id);
        audit.Changes = new() { ["invoice_no"] = invoice.InvoiceNo, ["total_amount"] = invoice.TotalAmount, ["payment_method"] = invoice.PaymentMethod.ToString() };
        return StatusCode(201, await LoadByRequestAsync(requestId, ct));
    }

    private record ScaleLine(long ProductId, string Code, string Name, string UnitName, decimal Amount);

    /// <summary>Q-16: giải mã lại tem theo cấu hình hiện tại, không tin giá client; trả theo chỉ số dòng.</summary>
    private async Task<Dictionary<int, ScaleLine>> DecodeScaleLinesAsync(List<InvoiceLineRequest> lines, long storeId, CancellationToken ct)
    {
        var result = new Dictionary<int, ScaleLine>();
        if (lines.All(l => string.IsNullOrWhiteSpace(l.ScaleBarcode))) return result;
        var cfg = await db.Stores.AsNoTracking().FirstAsync(s => s.Id == storeId, ct);
        for (var i = 0; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i].ScaleBarcode)) continue;
            var text = lines[i].ScaleBarcode!.Trim();
            if (!ScaleBarcode.IsCandidate(text, cfg)) throw new ApiException(409, "SCALE_CONFIG_CHANGED");
            var (plu, amount) = ScaleBarcode.Decode(text, cfg);
            var p = await (from x in db.Products.AsNoTracking().Where(x => x.IsLive && x.ScaleCode == plu)
                           join u in db.Units on x.UnitId equals u.Id
                           select new ScaleLine(x.Id, x.Code, x.Name, u.Name, amount)).FirstOrDefaultAsync(ct)
                ?? throw new ApiException(422, "SCALE_PRODUCT_NOT_FOUND", $"Không tìm thấy hàng cân mã {plu}");
            result[i] = p;
        }
        return result;
    }

    private IActionResult Replay(InvoiceDto dto)
    {
        audit.Entity("Invoice", dto.Id);
        return Ok(dto);
    }

    private async Task<InvoiceDto?> LoadByRequestAsync(Guid requestId, CancellationToken ct)
    {
        var i = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(x => x.ClientRequestId == requestId, ct);
        return i is null ? null : await ToDtoAsync(i, ct);
    }

    private async Task<InvoiceDto> ToDtoAsync(Invoice i, CancellationToken ct)
    {
        var items = await db.InvoiceItems.AsNoTracking().Where(x => x.InvoiceId == i.Id).OrderBy(x => x.Id)
            .Select(x => new InvoiceItemDto(x.Id, x.ProductId, x.ProductCode, x.ProductName, x.UnitName, x.UnitPrice, x.Quantity, x.LineTotal, x.IsScaleItem)).ToListAsync(ct);
        var cancelledByName = i.CancelledBy is null ? null
            : await db.Users.AsNoTracking().Where(u => u.Id == i.CancelledBy).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        return new InvoiceDto(i.Id, i.InvoiceNo, i.BusinessDate, i.SellerId, i.SellerName, i.PaymentMethod, i.TotalAmount, i.CashReceived, i.ChangeAmount,
            i.Status, i.Note, i.ClientRequestId, i.CreatedAt, items, i.CancelledAt, i.CancelledBy, i.CancelReason, cancelledByName);
    }

    private async Task<DateOnly> TodayAsync(CancellationToken ct) =>
        (await db.Database.SqlQuery<DateOnly>($"select (now() at time zone 'Asia/Ho_Chi_Minh')::date as \"Value\"").ToListAsync(ct)).Single();

    [HttpGet]
    [Audit("invoice.list", AuditGroup.Invoice, "Xem danh sách hóa đơn", OnSuccess = false)]
    public async Task<IActionResult> List(DateOnly? dateFrom, DateOnly? dateTo, long? sellerId, InvoiceStatus? status, string? search,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1) throw ApiException.Validation("page", "Trang phải từ 1.");
        if (pageSize is < 1 or > 100) throw ApiException.Validation("pageSize", "Số dòng mỗi trang từ 1 đến 100.");
        if (dateFrom > dateTo) throw ApiException.Validation("dateTo", "Đến ngày phải sau hoặc bằng từ ngày.");

        var query = db.Invoices.AsNoTracking().AsQueryable();
        if (user.Role == "Staff")
        {
            // BR-19, UC22-2: Staff chỉ thấy hóa đơn của mình trong ngày VN hiện tại, bỏ qua bộ lọc ngày và người bán.
            var today = await TodayAsync(ct);
            var me = user.UserId!.Value;
            query = query.Where(i => i.SellerId == me && i.BusinessDate == today);
        }
        else
        {
            if (dateFrom is not null) query = query.Where(i => i.BusinessDate >= dateFrom);
            if (dateTo is not null) query = query.Where(i => i.BusinessDate <= dateTo);
            if (sellerId is not null) query = query.Where(i => i.SellerId == sellerId);
        }
        if (status is not null) query = query.Where(i => i.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            query = query.Where(i => EF.Functions.ILike(i.InvoiceNo, "%" + q + "%", "\\"));
        }

        var totalItems = await query.CountAsync(ct);
        var completedTotal = await query.Where(i => i.Status == InvoiceStatus.Completed).SumAsync(i => (decimal?)i.TotalAmount, ct) ?? 0;
        var completedCount = await query.CountAsync(i => i.Status == InvoiceStatus.Completed, ct);
        var items = await query.OrderByDescending(i => i.BusinessDate).ThenByDescending(i => i.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(i => new InvoiceSummaryDto(i.Id, i.InvoiceNo, i.BusinessDate, i.SellerId, i.SellerName, i.PaymentMethod, i.TotalAmount, i.Status, i.CreatedAt))
            .ToListAsync(ct);
        return Ok(new InvoicePage(items, page, pageSize, totalItems, (int)Math.Ceiling(totalItems / (double)pageSize), completedTotal, completedCount, totalItems - completedCount));
    }

    [HttpGet("{id:long}")]
    [Audit("invoice.detail", AuditGroup.Invoice, "Xem chi tiết hóa đơn", OnSuccess = false)]
    public async Task<IActionResult> Get(long id, CancellationToken ct)
    {
        var i = await db.FindOrNotFoundAsync<Invoice>(id, ct);
        if (user.Role == "Staff" && (i.SellerId != user.UserId || i.BusinessDate != await TodayAsync(ct))) throw new NotFoundException();
        return Ok(await ToDtoAsync(i, ct));
    }

    [HttpPost("{id:long}/cancel")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    [Audit("invoice.cancel", AuditGroup.Invoice, "Hủy hóa đơn")]
    public async Task<IActionResult> Cancel(long id, CancelInvoiceRequest r, CancellationToken ct)
    {
        var storeId = store.StoreId!.Value;
        var reason = r.Reason!.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.Database.SqlQuery<long>($"select id as \"Value\" from invoices where store_id = {storeId} and id = {id} for update").ToListAsync(ct);
        if (locked.Count == 0)
            throw new NotFoundException(await db.Invoices.IgnoreQueryFilters(["tenant"]).AnyAsync(x => x.Id == id, ct));

        var invoice = await db.Invoices.FirstAsync(x => x.Id == id, ct);
        if (invoice.Status != InvoiceStatus.Completed) throw new ApiException(409, "INVOICE_ALREADY_CANCELLED");

        // Hoàn đúng theo các dòng Sale đã ghi sổ, product_id tăng dần như lúc bán để không khóa chéo.
        var sales = await db.StockMovements.AsNoTracking()
            .Where(m => m.RefType == "Invoice" && m.RefId == id && m.MovementType == MovementType.Sale)
            .OrderBy(m => m.ProductId).Select(m => new { m.ProductId, Qty = -m.QuantityDelta }).ToListAsync(ct);
        foreach (var s in sales)
        {
            var rows = await db.Database.SqlQuery<int>($"""
                update products set stock_qty = stock_qty + {s.Qty}, updated_at = now()
                 where store_id = {storeId} and id = {s.ProductId} and track_stock
                returning stock_qty as "Value"
                """).ToListAsync(ct);
            if (rows.Count == 0) continue; // đã tắt theo dõi tồn sau khi bán: không đổi tồn, không ghi sổ (BR-20a)
            var after = rows[0];
            db.StockMovements.Add(new StockMovement
            {
                ProductId = s.ProductId, MovementType = MovementType.SaleCancel, QuantityDelta = s.Qty, QtyBefore = after - s.Qty, QtyAfter = after,
                RefType = "Invoice", RefId = id, Reason = reason, CreatedBy = user.UserId!.Value, CreatedAt = DateTime.UtcNow,
            });
        }

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelledAt = DateTime.UtcNow;
        invoice.CancelledBy = user.UserId!.Value;
        invoice.CancelReason = reason;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        audit.Entity("Invoice", id);
        audit.Changes = new() { ["invoice_no"] = invoice.InvoiceNo, ["cancel_reason"] = reason };
        return Ok(await ToDtoAsync(invoice, ct));
    }
}
