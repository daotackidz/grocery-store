using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Products;

[ApiController]
[Authorize]
[RequireStore]
[Route("api/products")]
public class ProductsController(AppDbContext db, ICurrentStore store, ICurrentUser user, AuditContext audit, ImageLinks images) : ControllerBase
{
    private const int LowStockThreshold = 5;
    private bool IsStaff => user.Role == "Staff";

    private class Row
    {
        public Product P { get; set; } = null!;
        public string CategoryName { get; set; } = "";
        public string UnitName { get; set; } = "";
        public string? CreatedByName { get; set; }
    }

    private IQueryable<Row> Rows() =>
        from p in db.Products.AsNoTracking().Where(p => p.IsLive)
        join c in db.Categories on p.CategoryId equals c.Id
        join u in db.Units on p.UnitId equals u.Id
        join cu in db.Users on p.CreatedBy equals (long?)cu.Id into cus
        from cu in cus.DefaultIfEmpty()
        select new Row { P = p, CategoryName = c.Name, UnitName = u.Name, CreatedByName = cu.FullName };

    private ProductDto Map(Row r) => ProductMapper.ToDto(r.P, r.CategoryName, r.UnitName, !IsStaff, images.For(r.P), r.CreatedByName);

    [HttpGet]
    [Audit("product.list", AuditGroup.Catalog, "Xem danh sách sản phẩm", OnSuccess = false)]
    public async Task<IActionResult> List(string? search, long? categoryId, string? stock, string? sort, string? approvalStatus, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1) throw ApiException.Validation("page", "Trang phải từ 1.");
        if (pageSize is < 1 or > 100) throw ApiException.Validation("pageSize", "Số dòng mỗi trang từ 1 đến 100.");
        var query = Rows();
        if (!string.IsNullOrEmpty(approvalStatus))
        {
            if (IsStaff) throw ApiException.Forbidden();
            if (!Enum.TryParse<ApprovalStatus>(approvalStatus, out var wanted) || wanted == ApprovalStatus.Rejected)
                throw ApiException.Validation("approvalStatus", "Trạng thái duyệt phải là Pending hoặc Approved.");
            query = query.Where(r => r.P.ApprovalStatus == wanted);
        }
        if (categoryId is not null) query = query.Where(r => r.P.CategoryId == categoryId);
        query = (stock ?? "all") switch
        {
            "all" => query,
            "low" => query.Where(r => r.P.TrackStock && r.P.StockQty <= LowStockThreshold),
            "out" => query.Where(r => r.P.TrackStock && r.P.StockQty <= 0),
            _ => throw ApiException.Validation("stock", "Bộ lọc tồn phải là all, low hoặc out."),
        };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var ids = await ProductSearch.IdsAsync(db, store.StoreId!.Value, search, ct);
            query = query.Where(r => ids.Contains(r.P.Id));
        }
        query = (sort ?? "name") switch
        {
            "name" => query.OrderBy(r => r.P.Name).ThenBy(r => r.P.Id),
            "-name" => query.OrderByDescending(r => r.P.Name).ThenBy(r => r.P.Id),
            "code" => query.OrderBy(r => r.P.Code),
            "-code" => query.OrderByDescending(r => r.P.Code),
            "salePrice" => query.OrderBy(r => r.P.SalePrice).ThenBy(r => r.P.Id),
            "-salePrice" => query.OrderByDescending(r => r.P.SalePrice).ThenBy(r => r.P.Id),
            "stockQty" => query.OrderBy(r => r.P.StockQty).ThenBy(r => r.P.Id),
            "-stockQty" => query.OrderByDescending(r => r.P.StockQty).ThenBy(r => r.P.Id),
            _ => throw ApiException.Validation("sort", "Sắp xếp theo name, code, salePrice hoặc stockQty (thêm dấu - để giảm dần)."),
        };
        var total = await query.CountAsync(ct);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new ProductPage(rows.Select(r => (object)Map(r)).ToList(), page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize)));
    }

    /// <summary>Sản phẩm do chính người gọi tạo, gồm cả Rejected kèm lý do (BR-60, UC29-6); mới nhất trước.</summary>
    [HttpGet("mine")]
    [Audit("product.mine", AuditGroup.Catalog, "Xem sản phẩm đã tạo", OnSuccess = false)]
    public async Task<IActionResult> Mine(int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1) throw ApiException.Validation("page", "Trang phải từ 1.");
        if (pageSize is < 1 or > 100) throw ApiException.Validation("pageSize", "Số dòng mỗi trang từ 1 đến 100.");
        var me = user.UserId;
        var query = from p in db.Products.AsNoTracking().Where(p => p.CreatedBy == me)
                    join c in db.Categories on p.CategoryId equals c.Id
                    join u in db.Units on p.UnitId equals u.Id
                    join cu in db.Users on p.CreatedBy equals (long?)cu.Id into cus
                    from cu in cus.DefaultIfEmpty()
                    orderby p.CreatedAt descending, p.Id descending
                    select new { P = p, Category = c.Name, Unit = u.Name, CreatedByName = cu.FullName };
        var total = await query.CountAsync(ct);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = rows.Select(r => { var img = images.For(r.P); return (object)new MyProductDto(r.P.Id, r.P.Code, r.P.Barcode, r.P.Name, r.P.CategoryId, r.Category, r.P.UnitId, r.Unit,
            r.P.SalePrice, r.P.StockQty, r.P.TrackStock, r.P.Version, r.P.CreatedAt, r.P.UpdatedAt, r.P.ApprovalStatus.ToString(), r.P.RejectReason, r.CreatedByName, img.ImageUrl, img.ThumbUrl, img.ImageExpiresAt, img.ImageUnavailable, ProductMapper.ExpiryText(r.P.ExpiryDate)); }).ToList();
        return Ok(new ProductPage(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize)));
    }

    /// <summary>Tra cứu theo nội dung tem QR hoặc barcode (BR-02a, 04, 05). Không thấy/sai cửa hàng không ghi audit (CH-29).</summary>
    [HttpGet("lookup")]
    [SkipFailureAudit(404, 422)]
    public async Task<IActionResult> Lookup(string? q, CancellationToken ct)
    {
        var text = q?.Trim();
        if (string.IsNullOrEmpty(text)) throw ApiException.Validation("q", "Vui lòng nhập mã cần tra cứu.");

        // BR-04: barcode so đúng từng ký tự trước; không khớp mới xét tem `<store_code>:<code>` hoặc `code` gõ tay.
        var forms = ProductRules.BarcodeForms(text);
        var row = await Rows().OrderBy(r => r.P.Id).FirstOrDefaultAsync(r => forms.Contains(r.P.Barcode!), ct);
        var currentStore = await db.Stores.AsNoTracking().FirstAsync(s => s.Id == store.StoreId, ct);
        if (row is null && ScaleBarcode.IsCandidate(text, currentStore))
        {
            var (plu, amount) = ScaleBarcode.Decode(text, currentStore);
            var scaleRow = await Rows().FirstOrDefaultAsync(r => r.P.ScaleCode == plu, ct)
                ?? throw new ApiException(404, "SCALE_PRODUCT_NOT_FOUND", $"Không tìm thấy hàng cân mã {plu}");
            return Ok(Map(scaleRow) with { ScaleAmount = amount });
        }
        if (row is null)
        {
            string code;
            var colon = text.IndexOf(':');
            if (colon >= 0)
            {
                var labelStore = text[..colon].Trim().ToUpperInvariant();
                var currentCode = await db.Stores.Where(s => s.Id == store.StoreId).Select(s => s.StoreCode).FirstAsync(ct);
                if (!string.Equals(labelStore, currentCode, StringComparison.OrdinalIgnoreCase))
                    throw new ApiException(422, "LABEL_OTHER_STORE", $"Tem này thuộc cửa hàng khác ({labelStore}).",
                        new Dictionary<string, string[]> { ["storeCode"] = [labelStore] });
                code = text[(colon + 1)..].Trim().ToUpperInvariant();
            }
            else code = text.ToUpperInvariant();
            row = await Rows().FirstOrDefaultAsync(r => r.P.Code == code, ct);
        }
        if (row is null) throw new ApiException(404, "NOT_FOUND", "Không tìm thấy sản phẩm.");
        return Ok(Map(row));
    }

    [HttpGet("{id:long}")]
    [Audit("product.detail", AuditGroup.Catalog, "Xem chi tiết sản phẩm", OnSuccess = false)]
    public async Task<IActionResult> Get(long id, CancellationToken ct)
    {
        var row = await Rows().FirstOrDefaultAsync(r => r.P.Id == id, ct);
        if (row is null) throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
        return Ok(Map(row));
    }

    [HttpPost, RequireProductPermission]
    [Audit("catalog.product_create", AuditGroup.Catalog, "Thêm sản phẩm")]
    public async Task<IActionResult> Create(CreateProductRequest r, CancellationToken ct)
    {
        var storeId = store.StoreId!.Value;
        var name = r.Name!.Trim();
        var barcode = string.IsNullOrWhiteSpace(r.Barcode) ? null : r.Barcode.Trim();
        var cost = IsStaff ? null : r.CostPrice; // Staff không gửi/không lưu giá nhập (Q-03)
        var scaleCode = IsStaff || string.IsNullOrWhiteSpace(r.ScaleCode) ? null : r.ScaleCode.Trim(); // chỉ Admin gán mã hàng cân (BR-56)
        var track = scaleCode is null && (r.TrackStock ?? false); // hàng cân không theo dõi tồn (BR-56)
        var qty = track ? r.StockQty ?? 0 : 0;

        if (r.ClientRequestId is { } requestId)
        {
            var existing = await db.Products.AsNoTracking().Where(p => p.ClientRequestId == requestId).Select(p => p.Id).FirstOrDefaultAsync(ct);
            if (existing != 0) return await ReplayAsync(existing, ct);
        }

        if (barcode is not null) await EnsureBarcodeFreeAsync(barcode, null, ct);
        if (scaleCode is not null) await EnsureScaleFreeAsync(scaleCode, null, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Khóa share dòng danh mục/đơn vị: xóa song song (khóa update) phải chờ; không có dòng nghĩa là không thuộc cửa hàng hoặc đã xóa.
        await EnsureOwnedAsync("categories", r.CategoryId, "categoryId", "Danh mục không tồn tại.", ct);
        await EnsureOwnedAsync("units", r.UnitId, "unitId", "Đơn vị tính không tồn tại.", ct);

        // Cấp mã nguyên tử (02 mục 5.1); khóa dòng đếm đến hết transaction nên các request cùng cửa hàng xếp hàng, rollback thì trả số.
        var next = (await db.Database.SqlQuery<int>($"""
            insert into store_counters (store_id, counter_key, last_value) values ({storeId}, 'product_code', 1)
            on conflict (store_id, counter_key) do update set last_value = store_counters.last_value + 1, updated_at = now()
            returning last_value as "Value"
            """).ToListAsync(ct)).Single();

        var product = new Product
        {
            Code = $"SP{next:D6}", Barcode = barcode, Name = name, CategoryId = r.CategoryId, UnitId = r.UnitId, SalePrice = r.SalePrice!.Value,
            CostPrice = cost, StockQty = qty, TrackStock = track, ScaleCode = scaleCode, ExpiryDate = ProductRules.ExpiryValue(r.ExpiryDate), CreatedBy = user.UserId, ClientRequestId = r.ClientRequestId,
            ApprovalStatus = IsStaff ? ApprovalStatus.Pending : ApprovalStatus.Approved, // BR-58
        };
        db.Products.Add(product);
        try
        {
            await db.SaveChangesAsync(ct);
            if (qty > 0)
            {
                db.StockMovements.Add(new StockMovement
                {
                    ProductId = product.Id, MovementType = MovementType.Initial, QuantityDelta = qty, QtyBefore = 0, QtyAfter = qty, CreatedBy = user.UserId!.Value, CreatedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (r.ClientRequestId is { } again)
            {
                var existing = await db.Products.AsNoTracking().Where(p => p.ClientRequestId == again).Select(p => p.Id).FirstOrDefaultAsync(ct);
                if (existing != 0) return await ReplayAsync(existing, ct);
            }
            if (barcode is not null) await EnsureBarcodeFreeAsync(barcode, null, ct);
            if (scaleCode is not null) await EnsureScaleFreeAsync(scaleCode, null, ct);
            throw;
        }

        audit.Entity("Product", product.Id);
        audit.Changes = new() { ["code"] = product.Code, ["name"] = product.Name, ["sale_price"] = product.SalePrice };
        if (scaleCode is not null) audit.Changes["scale_code"] = scaleCode;
        if (product.ExpiryDate is not null) audit.Changes["expiry_date"] = ProductMapper.ExpiryText(product.ExpiryDate);

        var warnings = await WarningsAsync(product.Id, name, r.UnitId, product.SalePrice, cost, ct);
        var row = await Rows().FirstAsync(x => x.P.Id == product.Id, ct);
        return StatusCode(201, new ProductResponse(Map(row), warnings));
    }

    private async Task<IActionResult> ReplayAsync(long id, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var row = await Rows().FirstOrDefaultAsync(x => x.P.Id == id, ct) ?? throw new NotFoundException();
        return Ok(new ProductResponse(Map(row), []));
    }

    /// <summary>BR-05a: gắn mã quét vào sản phẩm chưa có barcode. Khóa dòng nên hai yêu cầu song song chỉ một thành công.</summary>
    [HttpPost("{id:long}/barcode"), RequireProductPermission]
    [Audit("catalog.product_attach_barcode", AuditGroup.Catalog, "Gắn mã vạch vào sản phẩm")]
    public async Task<IActionResult> AttachBarcode(long id, AttachBarcodeRequest r, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var storeId = store.StoreId!.Value;
        var barcode = r.Barcode!.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.Database.SqlQuery<int>($"select stock_qty as \"Value\" from products where id = {id} and store_id = {storeId} and is_live for update").ToListAsync(ct);
        if (locked.Count == 0) throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
        var product = await db.Products.FirstAsync(p => p.Id == id, ct);
        if (product.Barcode is not null) throw new ApiException(409, "PRODUCT_HAS_BARCODE");
        await EnsureBarcodeFreeAsync(barcode, id, ct);

        audit.Diff("barcode", product.Barcode, barcode);
        product.Barcode = barcode;
        db.Entry(product).Property(p => p.StockQty).IsModified = false;
        db.Entry(product).Property(p => p.Version).OriginalValue = product.Version;
        product.Version += 1;
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            await EnsureBarcodeFreeAsync(barcode, id, ct);
            throw;
        }
        return Ok(Map(await Rows().FirstAsync(x => x.P.Id == id, ct)));
    }

    [HttpPut("{id:long}"), RequireProductPermission]
    [Audit("catalog.product_update", AuditGroup.Catalog, "Sửa sản phẩm")]
    public async Task<IActionResult> Update(long id, UpdateProductRequest r, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var storeId = store.StoreId!.Value;
        var barcode = string.IsNullOrWhiteSpace(r.Barcode) ? null : r.Barcode.Trim();
        var name = r.Name!.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Khóa dòng trước khi đọc: hai PUT cùng version xếp hàng, request sau thấy version đã tăng. Tồn đọc lại dưới khóa nên chính xác.
        var locked = await db.Database.SqlQuery<int>($"select stock_qty as \"Value\" from products where id = {id} and store_id = {storeId} and is_live for update").ToListAsync(ct);
        if (locked.Count == 0) throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
        var product = await db.Products.FirstAsync(p => p.Id == id, ct);

        if (product.Version != r.Version) throw new ApiException(409, "VERSION_CONFLICT");
        if (r.Code is not null && !string.Equals(r.Code, product.Code, StringComparison.OrdinalIgnoreCase))
            throw ApiException.Validation("code", "Mã sản phẩm không được thay đổi.");
        await EnsureOwnedAsync("categories", r.CategoryId, "categoryId", "Danh mục không tồn tại.", ct);
        await EnsureOwnedAsync("units", r.UnitId, "unitId", "Đơn vị tính không tồn tại.", ct);
        if (barcode is not null && barcode != product.Barcode) await EnsureBarcodeFreeAsync(barcode, id, ct);

        // Không gửi = giữ nguyên; null/rỗng = xóa mã; Staff gửi lên bị bỏ qua.
        var scaleCode = product.ScaleCode;
        if (!IsStaff && r.ScaleCode.ValueKind != System.Text.Json.JsonValueKind.Undefined)
            scaleCode = r.ScaleCode.ValueKind == System.Text.Json.JsonValueKind.Null || string.IsNullOrWhiteSpace(r.ScaleCode.GetString()) ? null : r.ScaleCode.GetString()!.Trim();
        if (scaleCode is not null && scaleCode != product.ScaleCode) await EnsureScaleFreeAsync(scaleCode, id, ct);
        audit.Diff("scale_code", product.ScaleCode, scaleCode);
        product.ScaleCode = scaleCode;

        audit.Diff("name", product.Name, name);
        audit.Diff("category_id", product.CategoryId, r.CategoryId);
        audit.Diff("unit_id", product.UnitId, r.UnitId);
        audit.Diff("sale_price", product.SalePrice, r.SalePrice!.Value);
        audit.Diff("barcode", product.Barcode, barcode);
        product.Name = name;
        product.CategoryId = r.CategoryId;
        product.UnitId = r.UnitId;
        product.SalePrice = r.SalePrice!.Value;
        product.Barcode = barcode;
        if (!IsStaff) // Staff không thấy giá nhập nên sửa không được làm mất nó
        {
            if (r.CostPrice.ValueKind != System.Text.Json.JsonValueKind.Undefined) // không gửi trường = giữ nguyên; null tường minh = xóa
            {
                var newCost = r.CostPrice.ValueKind == System.Text.Json.JsonValueKind.Null ? (decimal?)null : r.CostPrice.GetDecimal();
                audit.Diff("cost_price", product.CostPrice, newCost);
                product.CostPrice = newCost;
            }
        }

        // Không gửi khóa = giữ nguyên (app cũ không xóa nhầm hạn); null = xóa; chuỗi = đặt.
        if (r.ExpiryDate.ValueKind != System.Text.Json.JsonValueKind.Undefined)
        {
            var newExpiry = ProductRules.ExpiryValue(r.ExpiryDate);
            audit.Diff("expiry_date", ProductMapper.ExpiryText(product.ExpiryDate), ProductMapper.ExpiryText(newExpiry));
            product.ExpiryDate = newExpiry;
        }

        // Tồn không đổi qua PUT (Q-07); chỉ đổi cờ theo dõi tồn mới kéo theo dòng Adjust để giữ tồn = tổng sổ (BR-16a).
        var newTrack = scaleCode is null && (r.TrackStock ?? product.TrackStock); // hàng cân luôn tắt theo dõi tồn (BR-56)
        if (newTrack != product.TrackStock)
        {
            audit.Diff("track_stock", product.TrackStock, newTrack);
            var before = locked[0];
            var after = newTrack ? r.StockQty ?? 0 : 0;
            product.TrackStock = newTrack;
            product.StockQty = after;
            if (after != before)
            {
                db.StockMovements.Add(new StockMovement
                {
                    ProductId = id, MovementType = MovementType.Adjust, QuantityDelta = after - before, QtyBefore = before, QtyAfter = after,
                    Reason = newTrack ? "Bật theo dõi tồn" : "Tắt theo dõi tồn", CreatedBy = user.UserId!.Value, CreatedAt = DateTime.UtcNow,
                });
            }
        }
        else
        {
            db.Entry(product).Property(p => p.StockQty).IsModified = false;
        }

        db.Entry(product).Property(p => p.Version).OriginalValue = r.Version!.Value;
        product.Version = r.Version.Value + 1;
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ApiException(409, "VERSION_CONFLICT");
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (barcode is not null) await EnsureBarcodeFreeAsync(barcode, id, ct);
            if (scaleCode is not null) await EnsureScaleFreeAsync(scaleCode, id, ct);
            throw;
        }

        var warnings = await WarningsAsync(id, name, r.UnitId, product.SalePrice, IsStaff ? null : product.CostPrice, ct);
        return Ok(new ProductResponse(Map(await Rows().FirstAsync(x => x.P.Id == id, ct)), warnings));
    }

    [HttpDelete("{id:long}"), Authorize(Roles = "Admin,SuperAdmin")]
    [Audit("catalog.product_delete", AuditGroup.Catalog, "Xóa sản phẩm")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var product = await db.FindOrNotFoundAsync<Product>(id, ct);
        audit.Changes = new() { ["code"] = product.Code, ["name"] = product.Name };
        product.IsDeleted = true;
        product.DeletedAt = DateTime.UtcNow;
        product.DeletedBy = user.UserId;
        db.Entry(product).Property(p => p.StockQty).IsModified = false;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<List<WarningDto>> WarningsAsync(long id, string name, long unitId, decimal sale, decimal? cost, CancellationToken ct)
    {
        var warnings = new List<WarningDto>();
        var lower = name.ToLower();
        var same = await db.Products.Where(p => p.IsLive && p.Id != id && p.UnitId == unitId && p.Name.ToLower() == lower)
            .Select(p => new { p.Id, p.Code, p.Barcode }).FirstOrDefaultAsync(ct);
        if (same is not null) warnings.Add(new("DUPLICATE_NAME_UNIT", $"Đã có sản phẩm cùng tên và đơn vị tính ({same.Code}).", same.Id, same.Barcode is not null));
        if (cost is not null && sale < cost) warnings.Add(new("PRICE_BELOW_COST", "Giá bán thấp hơn giá nhập."));
        return warnings;
    }

    private async Task EnsureOwnedAsync(string table, long id, string field, string message, CancellationToken ct)
    {
        var storeId = store.StoreId!.Value;
        var found = table == "categories"
            ? await db.Database.SqlQuery<long>($"select id as \"Value\" from categories where id = {id} and store_id = {storeId} and not is_deleted for share").ToListAsync(ct)
            : await db.Database.SqlQuery<long>($"select id as \"Value\" from units where id = {id} and store_id = {storeId} and not is_deleted for share").ToListAsync(ct);
        if (found.Count == 0) throw ApiException.Validation(field, message);
    }

    private async Task EnsureScaleFreeAsync(string scaleCode, long? exceptId, CancellationToken ct)
    {
        var other = await db.Products.Where(p => p.IsLive && p.ScaleCode == scaleCode && p.Id != exceptId).Select(p => p.Name).FirstOrDefaultAsync(ct);
        if (other is not null) throw new ApiException(409, "SCALE_CODE_DUPLICATED", $"Mã hàng cân đã dùng cho sản phẩm {other}.");
    }

    private async Task EnsureBarcodeFreeAsync(string barcode, long? exceptId, CancellationToken ct)
    {
        var forms = ProductRules.BarcodeForms(barcode);
        var other = await db.Products.Where(p => p.IsLive && forms.Contains(p.Barcode!) && p.Id != exceptId).Select(p => p.Name).FirstOrDefaultAsync(ct);
        if (other is not null) throw new ApiException(409, "BARCODE_DUPLICATED", $"Mã vạch đã được dùng cho sản phẩm {other}.");
    }
}
