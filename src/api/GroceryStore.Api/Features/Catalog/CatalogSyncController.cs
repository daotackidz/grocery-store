using System.Globalization;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Products;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Catalog;

public record CatalogItemDto(long Id, string Code, string? Barcode, string? ScaleCode, string Name, long UnitId, string UnitName, decimal SalePrice, string ApprovalStatus, string? ThumbUrl,
    DateTimeOffset? ImageExpiresAt, bool ImageUnavailable, string? ExpiryDate = null);
public record CatalogScaleDto(bool ScaleEnabled, string ScalePrefix, int ScalePriceUnit);
public record CatalogSyncResponse(List<CatalogItemDto> Upserts, List<long> RemovedIds, string? NextCursor, DateTime NextSince, CatalogScaleDto Scale);

[ApiController]
[Authorize]
[RequireStore]
[Route("api/catalog/sync")]
public class CatalogSyncController(AppDbContext db, ICurrentStore store, ImageLinks images) : ControllerBase
{
    private const int Margin = 10;

    [HttpGet]
    [Audit("catalog.sync", AuditGroup.Catalog, "Đồng bộ danh mục", OnSuccess = false)]
    public async Task<IActionResult> Sync(string? since, string? cursor, int limit = 500, CancellationToken ct = default)
    {
        if (limit is < 1 or > 1000) throw ApiException.Validation("limit", "Số dòng mỗi trang từ 1 đến 1000.");
        DateTime? sinceUtc = null;
        if (!string.IsNullOrEmpty(since))
        {
            if (!DateTimeOffset.TryParse(since, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var s))
                throw ApiException.Validation("since", "Mốc đồng bộ không hợp lệ.");
            sinceUtc = s.UtcDateTime;
        }

        DateTime? lastTs = null; long lastId = 0; DateTime nextSince;
        if (!string.IsNullOrEmpty(cursor))
        {
            var parts = cursor.Split('.');
            if (parts.Length != 3 || !long.TryParse(parts[0], out var t1) || !long.TryParse(parts[1], out lastId) || !long.TryParse(parts[2], out var t2))
                throw ApiException.Validation("cursor", "Con trỏ phân trang không hợp lệ.");
            lastTs = new DateTime(t1, DateTimeKind.Utc);
            nextSince = new DateTime(t2, DateTimeKind.Utc);
        }
        else
        {
            var now = await db.Database.SqlQuery<DateTime>($"select clock_timestamp() as \"Value\"").SingleAsync(ct);
            nextSince = DateTime.SpecifyKind(now, DateTimeKind.Utc).AddSeconds(-Margin);
        }

        var q = db.Products.AsNoTracking().IgnoreQueryFilters(["soft_delete"]).Where(p => p.StoreId == store.StoreId);
        q = sinceUtc is null ? q.Where(p => p.IsLive) : q.Where(p => p.CatalogUpdatedAt > sinceUtc);
        if (lastTs is not null) q = q.Where(p => p.CatalogUpdatedAt > lastTs || (p.CatalogUpdatedAt == lastTs && p.Id > lastId));

        var rows = await (from p in q
                          join u in db.Units.IgnoreQueryFilters(["soft_delete"]) on p.UnitId equals u.Id
                          orderby p.CatalogUpdatedAt, p.Id
                          select new { p, UnitName = u.Name }).Take(limit + 1).ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            rows.RemoveAt(limit);
            var last = rows[^1].p;
            next = $"{last.CatalogUpdatedAt.Ticks}.{last.Id}.{nextSince.Ticks}";
        }

        var upserts = rows.Where(r => r.p.IsLive).Select(r => { var img = images.For(r.p); return new CatalogItemDto(r.p.Id, r.p.Code, r.p.Barcode, r.p.ScaleCode, r.p.Name, r.p.UnitId, r.UnitName,
            r.p.SalePrice, r.p.ApprovalStatus.ToString(), img.ThumbUrl, img.ImageExpiresAt, img.ImageUnavailable, ProductMapper.ExpiryText(r.p.ExpiryDate)); }).ToList();
        var removed = rows.Where(r => !r.p.IsLive).Select(r => r.p.Id).ToList();
        var st = await db.Stores.AsNoTracking().FirstAsync(s => s.Id == store.StoreId, ct);
        return Ok(new CatalogSyncResponse(upserts, removed, next, nextSince, new CatalogScaleDto(st.ScaleEnabled, st.ScalePrefix.Trim(), st.ScalePriceUnit)));
    }
}
