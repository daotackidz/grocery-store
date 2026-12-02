using FluentValidation;
using GroceryStore.Api.Domain;

namespace GroceryStore.Api.Features.Products;

public record ProductDto(long Id, string Code, string? Barcode, string Name, long CategoryId, string CategoryName, long UnitId, string UnitName,
    decimal SalePrice, int StockQty, bool TrackStock, int Version, DateTime CreatedAt, DateTime UpdatedAt, string ApprovalStatus, string? ImageUrl = null, string? ThumbUrl = null, string? ScaleCode = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? ScaleAmount = null,
    DateTimeOffset? ImageExpiresAt = null, bool ImageUnavailable = false, string? ExpiryDate = null);

/// <summary>Bản dành cho Admin: thêm giá nhập. Staff luôn nhận <see cref="ProductDto"/> (không có trường costPrice, BR-14).</summary>
public record ProductAdminDto(long Id, string Code, string? Barcode, string Name, long CategoryId, string CategoryName, long UnitId, string UnitName,
    decimal SalePrice, int StockQty, bool TrackStock, int Version, DateTime CreatedAt, DateTime UpdatedAt, string ApprovalStatus, decimal? CostPrice,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? CreatedByName = null, string? ImageUrl = null, string? ThumbUrl = null, string? ScaleCode = null, decimal? ScaleAmount = null,
    DateTimeOffset? ImageExpiresAt = null, bool ImageUnavailable = false, string? ExpiryDate = null)
    : ProductDto(Id, Code, Barcode, Name, CategoryId, CategoryName, UnitId, UnitName, SalePrice, StockQty, TrackStock, Version, CreatedAt, UpdatedAt, ApprovalStatus, ImageUrl, ThumbUrl, ScaleCode, ScaleAmount, ImageExpiresAt, ImageUnavailable, ExpiryDate);

/// <summary>Dòng của GET /api/products/mine: không có giá nhập, thêm lý do từ chối.</summary>
public record MyProductDto(long Id, string Code, string? Barcode, string Name, long CategoryId, string CategoryName, long UnitId, string UnitName,
    decimal SalePrice, int StockQty, bool TrackStock, int Version, DateTime CreatedAt, DateTime UpdatedAt, string ApprovalStatus, string? RejectReason, string? CreatedByName, string? ImageUrl, string? ThumbUrl,
    DateTimeOffset? ImageExpiresAt, bool ImageUnavailable, string? ExpiryDate = null);

public record WarningDto(string Code, string Message,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] long? ProductId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? HasBarcode = null);
public record ProductResponse(object Product, List<WarningDto> Warnings);
public record ProductPage(List<object> Items, int Page, int PageSize, int TotalItems, int TotalPages);

public record CreateProductRequest(string? Name, long CategoryId, long UnitId, decimal? SalePrice, decimal? CostPrice, string? Barcode, int? StockQty, bool? TrackStock, Guid? ClientRequestId = null, string? ScaleCode = null, System.Text.Json.JsonElement ExpiryDate = default);
public record AttachBarcodeRequest(string? Barcode);
public record UpdateProductRequest(string? Code, string? Name, long CategoryId, long UnitId, decimal? SalePrice, System.Text.Json.JsonElement CostPrice, string? Barcode,
    bool? TrackStock, int? StockQty, int? Version, System.Text.Json.JsonElement ScaleCode = default, System.Text.Json.JsonElement ExpiryDate = default);

public static class ProductMapper
{
    /// <summary>URL có khóa `v` = guid của tệp, đổi mỗi lần thay ảnh nên client đệm theo URL được (BR-71).</summary>
    public static string? ImageUrl(Product p) => p.ImagePath is null ? null : $"/api/products/{p.Id}/image?size=full&v={Path.GetFileNameWithoutExtension(p.ImagePath)}";
    public static string? ThumbUrl(Product p) => p.ImageThumbPath is null ? null : $"/api/products/{p.Id}/image?size=thumb&v={Path.GetFileNameWithoutExtension(p.ImagePath)}";

    public static ProductDto ToDto(Product p, string categoryName, string unitName, bool includeCost, ImageRef img, string? createdByName = null) => includeCost
        ? new ProductAdminDto(p.Id, p.Code, p.Barcode, p.Name, p.CategoryId, categoryName, p.UnitId, unitName, p.SalePrice, p.StockQty, p.TrackStock,
            p.Version, p.CreatedAt, p.UpdatedAt, p.ApprovalStatus.ToString(), p.CostPrice, createdByName, img.ImageUrl, img.ThumbUrl, p.ScaleCode,
            ImageExpiresAt: img.ImageExpiresAt, ImageUnavailable: img.ImageUnavailable, ExpiryDate: ExpiryText(p.ExpiryDate))
        : new ProductDto(p.Id, p.Code, p.Barcode, p.Name, p.CategoryId, categoryName, p.UnitId, unitName, p.SalePrice, p.StockQty, p.TrackStock,
            p.Version, p.CreatedAt, p.UpdatedAt, p.ApprovalStatus.ToString(), img.ImageUrl, img.ThumbUrl, p.ScaleCode,
            ImageExpiresAt: img.ImageExpiresAt, ImageUnavailable: img.ImageUnavailable, ExpiryDate: ExpiryText(p.ExpiryDate));

    public static string? ExpiryText(DateOnly? d) => d?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}

public static class ProductRules
{
    private const decimal MaxMoney = 999_999_999_999m;

    public static void Money<T>(AbstractValidator<T> v, System.Linq.Expressions.Expression<Func<T, decimal?>> sale, System.Linq.Expressions.Expression<Func<T, decimal?>> cost)
    {
        v.RuleFor(sale).Must(p => p is not null).WithMessage("Giá bán không được để trống.")
            .Must(p => p is null || (p >= 0 && p <= MaxMoney && p == decimal.Truncate(p.Value))).WithMessage("Giá bán phải là số nguyên từ 0.");
        v.RuleFor(cost).Must(p => p is null || (p >= 0 && p <= MaxMoney && p == decimal.Truncate(p.Value))).WithMessage("Giá nhập phải là số nguyên từ 0.");
    }

    /// <summary>Không gửi (Undefined) hoặc null tường minh là hợp lệ; còn lại phải là số nguyên từ 0.</summary>
    public static bool CostOk(System.Text.Json.JsonElement e) => e.ValueKind is System.Text.Json.JsonValueKind.Undefined or System.Text.Json.JsonValueKind.Null
        || (e.ValueKind == System.Text.Json.JsonValueKind.Number && e.TryGetDecimal(out var d) && d >= 0 && d <= MaxMoney && d == decimal.Truncate(d));

    /// <summary>BR-04b: UPC-A 12 số và EAN-13 bắt đầu 0 là cùng một mã; trả các dạng cần thử khi so khớp.</summary>
    public static string[] BarcodeForms(string b)
    {
        if (b.Length == 12 && b.All(char.IsAsciiDigit)) return [b, "0" + b];
        if (b.Length == 13 && b[0] == '0' && b.All(char.IsAsciiDigit)) return [b, b[1..]];
        return [b];
    }

    public static bool ScaleCodeOk(string? c) => string.IsNullOrWhiteSpace(c) || System.Text.RegularExpressions.Regex.IsMatch(c.Trim(), "^[0-9]{5}$");

    /// <summary>Không gửi hoặc null là hợp lệ; còn lại phải là chuỗi rỗng hoặc đúng 5 chữ số.</summary>
    public static bool ScaleCodeOk(System.Text.Json.JsonElement e) => e.ValueKind is System.Text.Json.JsonValueKind.Undefined or System.Text.Json.JsonValueKind.Null
        || (e.ValueKind == System.Text.Json.JsonValueKind.String && ScaleCodeOk(e.GetString()));

    /// <summary>Không gửi hoặc null là hợp lệ; còn lại phải là chuỗi yyyy-MM-dd có thật, năm 2000..2099 (HSD-4).</summary>
    public static bool ExpiryOk(System.Text.Json.JsonElement e) => e.ValueKind is System.Text.Json.JsonValueKind.Undefined or System.Text.Json.JsonValueKind.Null
        || (e.ValueKind == System.Text.Json.JsonValueKind.String && ParseExpiry(e.GetString()) is not null);

    public static DateOnly? ParseExpiry(string? s) =>
        s is not null && DateOnly.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
        && d.Year is >= 2000 and <= 2099 ? d : null;

    public static DateOnly? ExpiryValue(System.Text.Json.JsonElement e) => e.ValueKind == System.Text.Json.JsonValueKind.String ? ParseExpiry(e.GetString()) : null;

    public static bool BarcodeOk(string? b) => string.IsNullOrWhiteSpace(b) || System.Text.RegularExpressions.Regex.IsMatch(b.Trim(), "^[A-Za-z0-9]{6,14}$");
}

public class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Tên sản phẩm không được để trống.")
            .Must(n => n is null || n.Trim().Length <= 200).WithMessage("Tên sản phẩm tối đa 200 ký tự.");
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Vui lòng chọn danh mục.");
        RuleFor(x => x.UnitId).GreaterThan(0).WithMessage("Vui lòng chọn đơn vị tính.");
        ProductRules.Money(this, x => x.SalePrice, x => x.CostPrice);
        RuleFor(x => x.Barcode).Must(ProductRules.BarcodeOk).WithMessage("Mã vạch gồm 6-14 ký tự chữ hoặc số, không có dấu cách hay dấu hai chấm.");
        RuleFor(x => x.StockQty).Must(q => q is null || (q >= 0 && q <= 1_000_000_000)).WithMessage("Tồn ban đầu phải là số nguyên từ 0.");
        RuleFor(x => x.ScaleCode).Must(ProductRules.ScaleCodeOk).WithMessage("Mã hàng cân gồm đúng 5 chữ số.");
        RuleFor(x => x.ExpiryDate).Must(ProductRules.ExpiryOk).WithMessage("Hạn sử dụng không hợp lệ.");
    }
}

public class AttachBarcodeRequestValidator : AbstractValidator<AttachBarcodeRequest>
{
    public AttachBarcodeRequestValidator()
    {
        RuleFor(x => x.Barcode).Must(b => !string.IsNullOrWhiteSpace(b)).WithMessage("Mã vạch không được để trống.")
            .Must(ProductRules.BarcodeOk).WithMessage("Mã vạch gồm 6-14 ký tự chữ hoặc số, không có dấu cách hay dấu hai chấm.");
    }
}

public class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Tên sản phẩm không được để trống.")
            .Must(n => n is null || n.Trim().Length <= 200).WithMessage("Tên sản phẩm tối đa 200 ký tự.");
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Vui lòng chọn danh mục.");
        RuleFor(x => x.UnitId).GreaterThan(0).WithMessage("Vui lòng chọn đơn vị tính.");
        ProductRules.Money(this, x => x.SalePrice, _ => null);
        RuleFor(x => x.CostPrice).Must(ProductRules.CostOk).WithMessage("Giá nhập phải là số nguyên từ 0.");
        RuleFor(x => x.Barcode).Must(ProductRules.BarcodeOk).WithMessage("Mã vạch gồm 6-14 ký tự chữ hoặc số, không có dấu cách hay dấu hai chấm.");
        RuleFor(x => x.Version).Must(v => v is not null).WithMessage("Thiếu phiên bản dữ liệu (version).");
        RuleFor(x => x.StockQty).Must(q => q is null || (q >= 0 && q <= 1_000_000_000)).WithMessage("Tồn phải là số nguyên từ 0.");
        RuleFor(x => x.ScaleCode).Must(ProductRules.ScaleCodeOk).WithMessage("Mã hàng cân gồm đúng 5 chữ số.");
        RuleFor(x => x.ExpiryDate).Must(ProductRules.ExpiryOk).WithMessage("Hạn sử dụng không hợp lệ.");
    }
}
