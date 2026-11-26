using System.Diagnostics;
using GroceryStore.Api.Domain;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GroceryStore.Api.Infrastructure.Audit;

/// <summary>Gắn trên endpoint ghi: thành công thì ghi 1 dòng Success (BR-48). OnSuccess = false: chỉ dùng để đặt tên cho dòng lỗi.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AuditAttribute(string action, AuditGroup group, string text) : Attribute, IAsyncResultFilter
{
    public string Action { get; } = action;
    public AuditGroup Group { get; } = group;
    public string Text { get; } = text;
    public bool OnSuccess { get; init; } = true;

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var executed = await next();
        var http = context.HttpContext;
        if (OnSuccess && executed.Exception is null && http.Response.StatusCode < 400)
            AuditRecorder.Record(http, AuditRecorder.Success(http, this));
    }
}

public static class AuditRecorder
{
    private static readonly HashSet<string> SecurityCodes =
        ["CROSS_STORE_ACCESS", "FORBIDDEN", "UNAUTHENTICATED", "TOKEN_VERSION_MISMATCH"];
    private static readonly HashSet<string> AuthCodes = ["AUTH_INVALID", "REFRESH_TOKEN_INVALID", "ACCOUNT_LOCKED"];

    public static void Record(HttpContext http, AuditEntry? entry)
    {
        if (entry is not null) http.RequestServices.GetRequiredService<IAuditWriter>().Write(entry);
    }

    public static AuditEntry? Success(HttpContext http, AuditAttribute attr) =>
        Build(http, attr.Action, attr.Group, attr.Text, AuditResult.Success, AuditLevel.Info, null, null);

    /// <summary>Dòng Failure cho response >= 400 (BR-49); null nếu không ghi được (thiếu X-Client hợp lệ nên chưa biết nguồn).</summary>
    public static AuditEntry? Failure(HttpContext http, Endpoint? endpoint)
    {
        var status = http.Response.StatusCode;
        var code = http.Items.TryGetValue(AuditKeys.ErrorCode, out var o) ? (string)o!
            : http.Items.TryGetValue(ProblemWriter.ErrorCodeKey, out var c) ? (string)c! : ErrorCatalog.FromStatus(status);
        var attr = endpoint?.Metadata.GetMetadata<AuditAttribute>();
        var path = http.Request.Path.Value ?? "";

        var group = SecurityCodes.Contains(code) ? AuditGroup.Security
            : AuthCodes.Contains(code) ? AuditGroup.Auth
            : code == "INTERNAL" ? AuditGroup.System
            : attr is null && status == 405 ? AuditGroup.Security
            : attr?.Group ?? PathGroup(path);
        var (action, text) = code switch
        {
            "CROSS_STORE_ACCESS" => ("security.cross_store", "Truy cập dữ liệu cửa hàng khác"),
            "FORBIDDEN" => ("security.forbidden", "Truy cập bị từ chối"),
            "UNAUTHENTICATED" or "TOKEN_VERSION_MISMATCH" => ("security.unauthenticated", "Yêu cầu chưa xác thực"),
            "INTERNAL" => (attr?.Action ?? "system.error", "Lỗi hệ thống"),
            _ when endpoint is null && status == 404 => ("security.route_not_found", "Gọi đường dẫn không tồn tại"),
            _ when attr is null && status == 405 => ("security.method_not_allowed", "Gọi phương thức không được hỗ trợ"),
            _ => (attr?.Action ?? $"{group.ToString().ToLowerInvariant()}.error", $"{attr?.Text ?? "Yêu cầu"} thất bại"),
        };
        var message = status >= 500
            ? http.Items.TryGetValue(AuditKeys.Exception, out var ex) ? (string?)ex : null
            : http.Items.TryGetValue(AuditKeys.Detail, out var d) ? (string?)d : null;
        return Build(http, action, group, text, AuditResult.Failure, status >= 500 ? AuditLevel.Error : AuditLevel.Warning, code, message);
    }

    private static AuditEntry? Build(HttpContext http, string action, AuditGroup group, string text,
        AuditResult result, AuditLevel level, string? errorCode, string? message)
    {
        if (!http.Items.TryGetValue(ClientHeaderMiddleware.ItemKey, out var src)) return null;
        var ac = http.RequestServices.GetRequiredService<AuditContext>();
        var user = http.User;
        long? userId = ac.UserId ?? (long.TryParse(user.FindFirst("sub")?.Value, out var uid) ? uid : null);
        long? storeId = ac.StoreOverridden ? ac.StoreId : long.TryParse(user.FindFirst("store_id")?.Value, out var sid) ? sid : null;
        var started = http.Items.TryGetValue(CorrelationIdMiddleware.StartKey, out var s) ? (long)s! : Stopwatch.GetTimestamp();

        return new AuditEntry
        {
            UserId = userId,
            Username = ac.Username ?? user.FindFirst("username")?.Value,
            UserRole = ac.Role ?? user.FindFirst("role")?.Value,
            StoreId = storeId,
            Source = Enum.Parse<AuditSource>((string)src!),
            Ip = http.Connection.RemoteIpAddress,
            UserAgent = Cut(http.Request.Headers.UserAgent.ToString(), 300),
            Action = action,
            Group = group,
            ActionText = text,
            EntityType = ac.EntityType,
            EntityId = ac.EntityId,
            Result = result,
            Level = level,
            HttpStatus = http.Response.StatusCode,
            ErrorCode = errorCode,
            Message = Cut(message, 500),
            ChangesJson = AuditSanitizer.ToJson(ac.Changes),
            CorrelationId = CorrelationIdMiddleware.Get(http),
            HttpMethod = http.Request.Method,
            Path = Cut(http.Request.Path.Value, 300),
            DurationMs = (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
        };
    }

    private static string? Cut(string? s, int max) => string.IsNullOrEmpty(s) ? null : s.Length <= max ? s : s[..max];

    private static AuditGroup PathGroup(string path)
    {
        var p = path.ToLowerInvariant();
        if (p.StartsWith("/api/auth") || p.StartsWith("/api/me")) return AuditGroup.Auth;
        if (p.StartsWith("/api/account")) return AuditGroup.Account;
        if (p.StartsWith("/api/staff")) return AuditGroup.Staff;
        if (p.StartsWith("/api/admin")) return AuditGroup.Store;
        if (p.StartsWith("/api/invoices")) return AuditGroup.Invoice;
        if (p.StartsWith("/api/stock-movements")) return AuditGroup.Stock;
        if (p.StartsWith("/api/dashboard")) return AuditGroup.Invoice;
        if (p.StartsWith("/api/catalog")) return AuditGroup.Catalog;
        if (p.StartsWith("/api/products") || p.StartsWith("/api/categories") || p.StartsWith("/api/units") || p.StartsWith("/api/labels"))
            return AuditGroup.Catalog;
        // System chỉ dành cho 5xx; route lạ/405 không gắn endpoint xếp vào Security
        return AuditGroup.Security;
    }
}

/// <summary>Sau next, response >= 400 trên /api thì ghi dòng Failure; ghi qua hàng đợi nên không ảnh hưởng request.</summary>
public class AuditMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        var endpoint = ctx.GetEndpoint();
        await next(ctx);
        var skip = endpoint?.Metadata.GetMetadata<SkipFailureAuditAttribute>()?.Statuses.Contains(ctx.Response.StatusCode) == true;
        if (!skip && ctx.Response.StatusCode >= 400 && ctx.Request.Path.StartsWithSegments("/api"))
        {
            var entry = AuditRecorder.Failure(ctx, endpoint);
            if (entry is not null) AuditRecorder.Record(ctx, entry);
        }
    }
}

/// <summary>Bỏ dòng audit Failure tự động cho các mã HTTP chỉ định trên endpoint này (tra cứu không thấy/không hợp lệ không ghi, CH-29).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SkipFailureAuditAttribute(params int[] statuses) : Attribute
{
    public IReadOnlyList<int> Statuses { get; } = statuses;
}
