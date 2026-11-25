namespace GroceryStore.Api.Infrastructure;

/// <summary>Lỗi nghiệp vụ có mã ổn định theo docs/04 mục 4.</summary>
public class ApiException(int status, string code, string? detail = null, IDictionary<string, string[]>? errors = null)
    : Exception(detail ?? ErrorCatalog.Get(code).Detail)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public IDictionary<string, string[]>? Errors { get; } = errors;
    public object? Details { get; init; }

    public static ApiException Forbidden(string? detail = null) => new(403, "FORBIDDEN", detail);
    public static ApiException Conflict(string? detail = null) => new(409, "CONFLICT", detail);
    public static ApiException Validation(string field, string message) =>
        new(422, "VALIDATION_FAILED", null, new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>404 do bản ghi không thấy; CrossStore = bản ghi có ở cửa hàng khác (client vẫn nhận 404, audit ghi CROSS_STORE_ACCESS).</summary>
public class NotFoundException(bool crossStore = false) : ApiException(404, "NOT_FOUND")
{
    public bool CrossStore { get; } = crossStore;
}
