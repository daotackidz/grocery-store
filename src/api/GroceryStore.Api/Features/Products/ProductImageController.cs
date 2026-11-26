using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace GroceryStore.Api.Features.Products;

[ApiController]
[Authorize]
[RequireStore]
[Route("api/products/{id:long}/image")]
public class ProductImageController(AppDbContext db, ICurrentStore store, AuditContext audit, IConfiguration config, ILogger<ProductImageController> log) : ControllerBase
{
    private const long MaxBytes = 5 * 1024 * 1024;
    private const int FullSide = 1024, ThumbSide = 200;
    private const long MaxPixels = 50_000_000;
    private const string BadImage = "Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP.";

    private string Root => Path.GetFullPath(config["Storage:RootPath"] ?? "./storage/product-images");

    /// <summary>Chỉ ghép đường dẫn lấy từ DB, không bao giờ từ client; chặn thoát khỏi thư mục gốc.</summary>
    private string Resolve(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(Root, relative));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new ApiException(404, "NOT_FOUND");
        return full;
    }

    private async Task<Product> LiveProductAsync(long id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id && p.IsLive, ct);
        if (product is not null) return product;
        throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
    }

    [HttpGet]
    [Audit("product.image.view", AuditGroup.Catalog, "Tải ảnh sản phẩm", OnSuccess = false)]
    public async Task<IActionResult> Download(long id, string? size, CancellationToken ct)
    {
        if (size is not (null or "full" or "thumb")) throw ApiException.Validation("size", "Kích thước ảnh phải là thumb hoặc full.");
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null) throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == id, ct));
        var relative = size == "thumb" ? product.ImageThumbPath : product.ImagePath;
        if (relative is null) throw new ApiException(404, "NOT_FOUND");
        var path = Resolve(relative);
        if (!System.IO.File.Exists(path)) throw new ApiException(404, "NOT_FOUND");
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return PhysicalFile(path, "image/jpeg");
    }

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

        var folder = $"{store.StoreId}/{id}";
        var name = Guid.NewGuid().ToString("N");
        var fullRel = $"{folder}/{name}.jpg";
        var thumbRel = $"{folder}/{name}_t.jpg";
        var (oldFull, oldThumb) = (product.ImagePath, product.ImageThumbPath);

        // Ghi tệp trước, đổi cột sau, xóa tệp cũ sau commit: lỗi giữa chừng chỉ để lại tệp mồ côi.
        Directory.CreateDirectory(Path.GetDirectoryName(Resolve(fullRel))!);
        await System.IO.File.WriteAllBytesAsync(Resolve(fullRel), full, ct);
        await System.IO.File.WriteAllBytesAsync(Resolve(thumbRel), thumb, ct);
        try
        {
            product.ImagePath = fullRel;
            product.ImageThumbPath = thumbRel;
            db.Entry(product).Property(p => p.StockQty).IsModified = false;
            audit.Changes = new() { ["code"] = product.Code };
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            DeleteFiles(fullRel, thumbRel);
            throw;
        }
        DeleteFiles(oldFull, oldThumb);
        return Ok(new { imageUrl = ProductMapper.ImageUrl(product), thumbUrl = ProductMapper.ThumbUrl(product) });
    }

    [HttpDelete, RequireProductPermission]
    [Audit("product.image.delete", AuditGroup.Catalog, "Xóa ảnh sản phẩm")]
    public async Task<IActionResult> Remove(long id, CancellationToken ct)
    {
        audit.Entity("Product", id);
        var product = await LiveProductAsync(id, ct);
        var (oldFull, oldThumb) = (product.ImagePath, product.ImageThumbPath);
        audit.Changes = new() { ["code"] = product.Code };
        if (oldFull is not null)
        {
            product.ImagePath = null;
            product.ImageThumbPath = null;
            db.Entry(product).Property(p => p.StockQty).IsModified = false;
            await db.SaveChangesAsync(ct);
            DeleteFiles(oldFull, oldThumb);
        }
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

    private void DeleteFiles(params string?[] relatives)
    {
        foreach (var r in relatives.Where(r => r is not null))
        {
            try { System.IO.File.Delete(Resolve(r!)); }
            catch (Exception e) { log.LogWarning(e, "Không xóa được tệp ảnh {Path}", r); }
        }
    }
}
