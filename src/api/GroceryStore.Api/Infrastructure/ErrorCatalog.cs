using System.Text.Json.Serialization;

namespace GroceryStore.Api.Infrastructure;

public static class ErrorCatalog
{
    private static readonly Dictionary<string, (int Status, string Title, string Detail)> Items = new()
    {
        ["BAD_REQUEST"] = (400, "Yêu cầu không hợp lệ", "Yêu cầu không hợp lệ."),
        ["INVALID_CLIENT"] = (400, "Thiếu thông tin ứng dụng", "Thiếu hoặc sai thông tin ứng dụng gọi."),
        ["UNAUTHENTICATED"] = (401, "Chưa đăng nhập", "Vui lòng đăng nhập."),
        ["TOKEN_VERSION_MISMATCH"] = (401, "Phiên không còn hiệu lực", "Phiên đăng nhập không còn hiệu lực."),
        ["REFRESH_TOKEN_INVALID"] = (401, "Phiên hết hạn", "Phiên đăng nhập đã hết hạn."),
        ["AUTH_INVALID"] = (401, "Đăng nhập thất bại", "Tên đăng nhập hoặc mật khẩu không đúng."),
        ["FORBIDDEN"] = (403, "Không có quyền", "Bạn không có quyền thực hiện thao tác này."),
        ["CROSS_STORE_ACCESS"] = (403, "Không có quyền với cửa hàng", "Bạn không có quyền truy cập cửa hàng này."),
        ["STORE_NOT_SELECTED"] = (403, "Chưa chọn cửa hàng", "Vui lòng chọn cửa hàng trước."),
        ["STORE_INACTIVE"] = (403, "Cửa hàng ngưng hoạt động", "Cửa hàng đã ngưng hoạt động."),
        ["ACCOUNT_LOCKED"] = (403, "Tài khoản bị khóa", "Tài khoản đang bị khóa."),
        ["PASSWORD_CHANGE_REQUIRED"] = (403, "Cần đổi mật khẩu", "Bạn phải đổi mật khẩu trước khi tiếp tục."),
        ["NOT_FOUND"] = (404, "Không tìm thấy", "Không tìm thấy dữ liệu."),
        ["METHOD_NOT_ALLOWED"] = (405, "Phương thức không được hỗ trợ", "Phương thức không được hỗ trợ."),
        ["CONFLICT"] = (409, "Xung đột dữ liệu", "Dữ liệu bị trùng hoặc xung đột."),
        ["USERNAME_DUPLICATED"] = (409, "Tên đăng nhập đã tồn tại", "Tên đăng nhập đã tồn tại."),
        ["EMAIL_DUPLICATED"] = (409, "Email đã tồn tại", "Email đã được dùng bởi tài khoản khác."),
        ["STORE_CODE_DUPLICATED"] = (409, "Mã cửa hàng đã tồn tại", "Mã cửa hàng đã tồn tại."),
        ["LAST_ADMIN"] = (409, "Không thể gỡ quản trị viên cuối", "Cửa hàng phải còn ít nhất một quản trị viên hoạt động."),
        ["LABEL_OTHER_STORE"] = (422, "Tem của cửa hàng khác", "Tem này thuộc cửa hàng khác."),
        ["LABEL_HAS_BARCODE"] = (422, "Sản phẩm đã có mã vạch", "Sản phẩm đã có mã vạch, không cần in tem"),
        ["PRODUCT_NOT_APPROVED"] = (422, "Sản phẩm chưa được duyệt", "Sản phẩm chưa được duyệt"),
        ["VERSION_CONFLICT"] = (409, "Dữ liệu đã thay đổi", "Dữ liệu đã thay đổi, vui lòng tải lại."),
        ["BARCODE_DUPLICATED"] = (409, "Mã vạch đã tồn tại", "Mã vạch đã được dùng cho sản phẩm khác."),
        ["PRODUCT_HAS_BARCODE"] = (409, "Sản phẩm đã có mã vạch", "Sản phẩm đã có mã vạch, sửa trong Sửa sản phẩm."),
        ["NAME_DUPLICATED"] = (409, "Tên đã tồn tại", "Tên đã tồn tại trong cửa hàng."),
        ["IN_USE"] = (409, "Đang được sử dụng", "Còn sản phẩm đang sử dụng."),
        ["LAST_SUPERADMIN"] = (409, "Không thể thao tác SuperAdmin cuối", "Hệ thống phải còn ít nhất một SuperAdmin hoạt động."),
        ["PRICE_CHANGED"] = (409, "Giá đã thay đổi", "Giá một số sản phẩm đã thay đổi, vui lòng xác nhận giá mới."),
        ["INVOICE_ALREADY_CANCELLED"] = (409, "Hóa đơn đã hủy", "Hóa đơn này đã được hủy trước đó."),
        ["SCALE_CODE_DUPLICATED"] = (409, "Mã hàng cân đã dùng", "Mã hàng cân đã được dùng cho sản phẩm khác."),
        ["SCALE_CONFIG_CHANGED"] = (409, "Cấu hình mã cân đã đổi", "Cấu hình mã cân đã thay đổi, vui lòng quét lại tem."),
        ["SCALE_INVALID"] = (422, "Mã cân không hợp lệ", "Mã cân không hợp lệ"),
        ["SCALE_ZERO_PRICE"] = (422, "Tem cân có giá 0", "Tem cân có giá 0"),
        ["SCALE_PRODUCT_NOT_FOUND"] = (404, "Không tìm thấy hàng cân", "Không tìm thấy hàng cân."),
        ["VALIDATION_FAILED"] = (422, "Dữ liệu không hợp lệ", "Một hoặc nhiều trường không hợp lệ."),
        ["PRODUCT_UNAVAILABLE"] = (422, "Sản phẩm không khả dụng", "Có sản phẩm không tồn tại hoặc đã bị xóa."),
        ["RESET_TOKEN_INVALID"] = (422, "Liên kết không hợp lệ", "Liên kết đặt lại mật khẩu không hợp lệ, đã được sử dụng hoặc đã hết hạn."),
        ["IMAGE_STORAGE_UNAVAILABLE"] = (503, "Kho ảnh không khả dụng", "Chưa tải được ảnh, vui lòng thử lại."),
        ["INTERNAL"] = (500, "Lỗi hệ thống", "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau."),
    };

    public static (int Status, string Title, string Detail) Get(string code) => Items[code];

    public static string FromStatus(int status) => status switch
    {
        400 => "BAD_REQUEST",
        401 => "UNAUTHENTICATED",
        403 => "FORBIDDEN",
        404 => "NOT_FOUND",
        405 => "METHOD_NOT_ALLOWED",
        409 => "CONFLICT",
        422 => "VALIDATION_FAILED",
        _ => status >= 500 ? "INTERNAL" : "BAD_REQUEST",
    };
}

public class ApiProblem
{
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public int Status { get; set; }
    public string Detail { get; set; } = "";
    public string Instance { get; set; } = "";
    public string Code { get; set; } = "";
    public string TraceId { get; set; } = "";
    public string CorrelationId { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IDictionary<string, string[]>? Errors { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Details { get; set; }
}

public static class ProblemWriter
{
    public const string ErrorCodeKey = "error.code";

    public static Task WriteAsync(HttpContext ctx, string code, string? detail = null, IDictionary<string, string[]>? errors = null, object? details = null)
        => WriteAsync(ctx, ErrorCatalog.Get(code).Status, code, detail, errors, details);

    public static Task WriteAsync(HttpContext ctx, int status, string code, string? detail = null, IDictionary<string, string[]>? errors = null, object? details = null)
    {
        var info = ErrorCatalog.Get(code);
        ctx.Items[ErrorCodeKey] = code;
        ctx.Items[Audit.AuditKeys.Detail] = detail ?? info.Detail;
        ctx.Response.StatusCode = status;
        if (status == 401) ctx.Response.Headers.WWWAuthenticate = "Bearer";
        return ctx.Response.WriteAsJsonAsync(new ApiProblem
        {
            Type = $"https://httpstatuses.io/{status}",
            Title = info.Title,
            Status = status,
            Detail = detail ?? info.Detail,
            Instance = ctx.Request.Path,
            Code = code,
            TraceId = System.Diagnostics.Activity.Current?.Id ?? ctx.TraceIdentifier,
            CorrelationId = CorrelationIdMiddleware.Get(ctx),
            Errors = errors,
            Details = details,
        }, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
    }
}
