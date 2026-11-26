using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure.Storage;

namespace GroceryStore.Api.Features.Products;

/// <summary>Thông tin ảnh trả cho client. Unavailable = có ảnh nhưng nằm ở kho không còn bật (UC31-19).</summary>
public record ImageRef(string? ImageUrl, string? ThumbUrl, DateTimeOffset? ImageExpiresAt, bool ImageUnavailable);

public class ImageLinks(IImageStorage storage, IConfiguration config)
{
    private readonly TimeSpan lifetime = TimeSpan.FromSeconds(config.GetValue("Storage:Azure:SasLifetimeSeconds", 600));

    /// <summary>Nơi lưu đang bật: Azure nếu có chuỗi kết nối, ngược lại ổ đĩa.</summary>
    public string Active { get; } = storage is AzureImageStorage ? "Azure" : "Disk";

    public bool Has(Product p) => p.ImageThumbPath is not null && p.ImageStorage == Active;

    public ImageRef For(Product p)
    {
        if (p.ImageThumbPath is null) return new(null, null, null, false);
        if (!Has(p)) return new(null, null, null, true);
        var full = storage.GetReadLink(p.ImagePath!, lifetime);
        var thumb = storage.GetReadLink(p.ImageThumbPath, lifetime);
        return full is null || thumb is null
            ? new(ProductMapper.ImageUrl(p), ProductMapper.ThumbUrl(p), null, false)
            : new(full.Url.ToString(), thumb.Url.ToString(), full.ExpiresAt, false);
    }
}
