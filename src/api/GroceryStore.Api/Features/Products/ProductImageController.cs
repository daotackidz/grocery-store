using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using GroceryStore.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace GroceryStore.Api.Features.Products;

[ApiController]
[Authorize]
[RequireStore]
[Route("api/products/{id:long}/image")]
public class ProductImageController(AppDbContext db, ICurrentStore store, AuditContext audit, IImageStorage storage, ImageLinks images, ILogger<ProductImageController> log) : ControllerBase
{
    private const long MaxBytes = 5 * 1024 * 1024;
    private const int FullSide = 1024, ThumbSide = 200;
    private const long MaxPixels = 50_000_000;
    private const string BadImage = "Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP.";
    private const string CacheControl = "private, max-age=31536000, immutable";

    private async Task<Product> LiveProductAsync(long id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id && p.IsLive, ct);
        if (product is not null) return product;
        throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
    }

    private async Task<Product> FindForReadAsync(long id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null) throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
        return product;
    }

    /// <summary>Khóa dòng rồi đọc lại giá trị mới nhất: hai yêu cầu song song cùng sản phẩm xử lý lần lượt, không để blob mồ côi.</summary>
    private async Task LockAsync(Product product, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"select 1 from products where id = {product.Id} for update", ct);
        await db.Entry(product).ReloadAsync(ct);
        if (db.Entry(product).State == EntityState.Detached) throw new NotFoundException();
    }

    /// <summary>Blob cũ chỉ xóa khi nằm ở kho đang bật; ảnh ổ đĩa khi bật Azure để nguyên.</summary>
    private string?[] OldBlobs(Product product) =>
        product.ImageStorage == images.Active ? [product.ImagePath, product.ImageThumbPath] : [];

    [HttpGet]
    [Audit("product.image.view", AuditGroup.Catalog, "Tải ảnh sản phẩm", OnSuccess = false)]
    public async Task<IActionResult> Download(long id, string? size, CancellationToken ct)
    {
        if (size is not (null or "full" or "thumb")) throw ApiException.Validation("size", "Kích thước ảnh phải là thumb hoặc full.");
        var product = await FindForReadAsync(id, ct);
        if (!images.Has(product)) throw new ApiException(404, "NOT_FOUND");
        var stream = await storage.OpenReadAsync(size == "thumb" ? product.ImageThumbPath! : product.ImagePath!, ct)
            ?? throw new ApiException(404, "NOT_FOUND");
        Response.Headers.CacheControl = CacheControl;
        return File(stream, "image/jpeg");
    }

    /// <summary>Link mới cho một sản phẩm (client gọi khi link SAS hết hạn).</summary>
    [HttpGet("link")]
    [Audit("product.image.view", AuditGroup.Catalog, "Tải ảnh sản phẩm", OnSuccess = false)]
    public async Task<IActionResult> Link(long id, CancellationToken ct)
        => Ok(images.For(await FindForReadAsync(id, ct)));

    [HttpPut, RequireProductPermission]
    [Audit("product.image.update", AuditGroup.Catalog, "Cập nhật ảnh sản phẩm")]
    public async Task<IActionResult> Upload(long id, IFormFile? file, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var product = await LiveProductAsync(id, ct);
        if (file is null || file.Length == 0 || file.Length > MaxBytes) throw ApiException.Validation("file", BadImage);

        byte[] full, thumb;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms, ct);
            ms.Position = 0;
            using var codec = SKCodec.Create(ms);
            if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)
                || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
                throw ApiException.Validation("file", BadImage);
            using var decoded = SKBitmap.Decode(codec);
            if (decoded is null) throw ApiException.Validation("file", BadImage);
            using var image = Orient(decoded, codec.EncodedOrigin);
            full = Encode(image, FullSide);
            thumb = Encode(image, ThumbSide);
        }

        var name = Guid.NewGuid().ToString("N");
        var fullKey = $"{store.StoreId}/{id}/{name}.jpg";
        var thumbKey = $"{store.StoreId}/{id}/{name}_t.jpg";

        // Ghi blob trước, đổi cột sau, xóa blob cũ sau commit: lỗi giữa chừng không để blob mồ côi và không đổi sản phẩm.
        var fullSaved = false;
        try
        {
            await storage.SaveAsync(fullKey, full, "image/jpeg", ct, CacheControl);
            fullSaved = true;
            await storage.SaveAsync(thumbKey, thumb, "image/jpeg", ct, CacheControl);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "Không ghi được ảnh sản phẩm {ProductId} lên kho ảnh", id);
            if (fullSaved) await DeleteQuietly(fullKey);
            throw new ApiException(503, "IMAGE_STORAGE_UNAVAILABLE");
        }

        string?[] stale;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await LockAsync(product, ct);
            stale = OldBlobs(product);
            product.ImagePath = fullKey;
            product.ImageThumbPath = thumbKey;
            product.ImageStorage = images.Active;
            db.Entry(product).Property(p => p.StockQty).IsModified = false;
            audit.Changes = new() { ["code"] = product.Code };
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await DeleteQuietly(fullKey, thumbKey);
            throw;
        }
        await DeleteQuietly(stale);
        return Ok(images.For(product));
    }

    [HttpDelete, RequireProductPermission]
    [Audit("product.image.delete", AuditGroup.Catalog, "Xóa ảnh sản phẩm")]
    public async Task<IActionResult> Remove(long id, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var product = await LiveProductAsync(id, ct);
        audit.Changes = new() { ["code"] = product.Code };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(product, ct);
        // Xóa blob trước trong khóa dòng: lỗi kho thì 503 và dòng sản phẩm không đổi (rollback), không để blob mồ côi.
        try
        {
            foreach (var key in OldBlobs(product).Where(k => k is not null))
                await storage.DeleteAsync(key!, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogWarning(e, "Không xóa được ảnh sản phẩm {ProductId} khỏi kho ảnh", id);
            throw new ApiException(503, "IMAGE_STORAGE_UNAVAILABLE");
        }
        if (product.ImagePath is not null)
        {
            product.ImagePath = null;
            product.ImageThumbPath = null;
            product.ImageStorage = null;
            db.Entry(product).Property(p => p.StockQty).IsModified = false;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var (turn, swap) = origin switch
        {
            SKEncodedOrigin.RightTop => (90f, true),
            SKEncodedOrigin.BottomRight => (180f, false),
            SKEncodedOrigin.LeftBottom => (270f, true),
            _ => (0f, false),
        };
        if (turn == 0) return source.Copy();
        var result = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height);
        using var canvas = new SKCanvas(result);
        canvas.Translate(result.Width / 2f, result.Height / 2f);
        canvas.RotateDegrees(turn);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions());
        return result;
    }

    /// <summary>Thu nhỏ (không phóng to) về cạnh dài tối đa `side`, nền trắng cho ảnh trong suốt, JPEG chất lượng 80.</summary>
    private static byte[] Encode(SKBitmap source, int side)
    {
        var scale = Math.Min(1d, side / (double)Math.Max(source.Width, source.Height));
        var (w, h) = (Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale)));
        using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.White);
        using var src = SKImage.FromBitmap(source);
        surface.Canvas.DrawImage(src, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var snapshot = surface.Snapshot();
        using var data = snapshot.Encode(SKEncodedImageFormat.Jpeg, 80);
        return data.ToArray();
    }

    private async Task DeleteQuietly(params string?[] keys)
    {
        foreach (var key in keys.Where(k => k is not null))
        {
            try { await storage.DeleteAsync(key!, CancellationToken.None); }
            catch (Exception e) { log.LogWarning(e, "Không xóa được ảnh {Key}", key); }
        }
    }
}
