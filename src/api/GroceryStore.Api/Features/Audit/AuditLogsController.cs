using System.Text.Json;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.AuditLogs;

public record AuditLogDto(long Id, DateTime CreatedAt, long? UserId, string? Username, string? UserRole, long? StoreId, string Source, string Action,
    string ActionGroup, string ActionText, string? EntityType, string? EntityId, string Result, string Level, int? HttpStatus, string? ErrorCode, string? Message);
public record AuditLogDetailDto(long Id, DateTime CreatedAt, long? UserId, string? Username, string? UserRole, long? StoreId, string Source, string Action,
    string ActionGroup, string ActionText, string? EntityType, string? EntityId, string Result, string Level, int? HttpStatus, string? ErrorCode, string? Message,
    string? Ip, string? UserAgent, JsonElement? Changes, string CorrelationId, string? HttpMethod, string? Path, int? DurationMs);
public record AuditLogPage(List<AuditLogDto> Items, int Page, int PageSize, int TotalItems, int TotalPages);

/// <summary>Nhật ký chỉ đọc (BR-51); phạm vi xem theo BR-52, kiểm ở đây chứ không tin client.</summary>
[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[Route("api/audit-logs")]
public class AuditLogsController(AppDbContext db, ICurrentStore store, ICurrentUser user) : ControllerBase
{
    private record Scope(IQueryable<AuditLog> Query, List<long> Assigned, bool SuperAdmin);

    private async Task<Scope> ScopeAsync(CancellationToken ct)
    {
        var sid = store.StoreId;
        if (user.Role != "SuperAdmin")
        {
            if (sid is null) throw new ApiException(403, "STORE_NOT_SELECTED");
            return new Scope(db.AuditLogs.AsNoTracking().Where(a => a.StoreId == sid), [sid.Value], false);
        }
        var assigned = await db.UserStores.Where(us => us.UserId == user.UserId).Select(us => us.StoreId).ToListAsync(ct);
        var query = db.AuditLogs.AsNoTracking().Where(a => (sid != null && a.StoreId == sid) || a.StoreId == null
            || ((a.ActionGroup == AuditGroup.Security || a.ActionGroup == AuditGroup.System) && (a.Level == AuditLevel.Warning || a.Level == AuditLevel.Error)));
        return new Scope(query, assigned, true);
    }

    [HttpGet]
    [Audit("audit.list", AuditGroup.Security, "Xem nhật ký thao tác", OnSuccess = false)]
    public async Task<IActionResult> List(string? from, string? to, string? username, string? group, string? result, string? level, string? source, string? search,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1) throw ApiException.Validation("page", "Trang phải từ 1.");
        if (pageSize is < 1 or > 100) throw ApiException.Validation("pageSize", "Số dòng mỗi trang từ 1 đến 100.");
        var fromTime = ParseTime(from, "from");
        var toTime = ParseTime(to, "to");
        if (fromTime > toTime) throw ApiException.Validation("to", "Đến thời điểm phải sau hoặc bằng từ thời điểm.");
        var groupValue = ParseEnum<AuditGroup>(group, "group", "Nhóm hành động không hợp lệ.");
        var resultValue = ParseEnum<AuditResult>(result, "result", "Kết quả phải là Success hoặc Failure.");
        var levelValue = ParseEnum<AuditLevel>(level, "level", "Mức phải là Info, Warning hoặc Error.");
        var sourceValue = ParseEnum<AuditSource>(source, "source", "Nguồn phải là Web hoặc App.");

        var scope = await ScopeAsync(ct);
        var query = scope.Query.Where(a => a.CreatedAt >= (fromTime ?? DateTime.UtcNow.AddHours(-24)));
        if (toTime is { } t) query = query.Where(a => a.CreatedAt <= t);
        if (groupValue is { } g) query = query.Where(a => a.ActionGroup == g);
        if (resultValue is { } r) query = query.Where(a => a.Result == r);
        if (levelValue is { } l) query = query.Where(a => a.Level == l);
        if (sourceValue is { } s) query = query.Where(a => a.Source == s);
        if (!string.IsNullOrWhiteSpace(username))
        {
            var q = Like(username);
            query = query.Where(a => a.Username != null && EF.Functions.ILike(a.Username, q, "\\"));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            // entity_id của cửa hàng không được gán bị ẩn nên không cho tìm theo nó (tránh dò giá trị).
            var q = Like(search);
            var assigned = scope.Assigned;
            query = query.Where(a => (a.ErrorCode != null && EF.Functions.ILike(a.ErrorCode, q, "\\"))
                || (a.EntityId != null && (a.StoreId == null || assigned.Contains(a.StoreId.Value)) && EF.Functions.ILike(a.EntityId, q, "\\")));
        }

        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = rows.Select(a => ToDto(a, scope)).ToList();
        return Ok(new AuditLogPage(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpGet("{id:long}")]
    [Audit("audit.detail", AuditGroup.Security, "Xem chi tiết nhật ký", OnSuccess = false)]
    public async Task<IActionResult> Get(long id, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        var a = await scope.Query.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException();
        var hidden = IsHidden(a, scope);
        var basic = ToDto(a, scope);
        JsonElement? changes = hidden || a.Changes is null ? null : JsonSerializer.Deserialize<JsonElement>(a.Changes);
        return Ok(new AuditLogDetailDto(basic.Id, basic.CreatedAt, basic.UserId, basic.Username, basic.UserRole, basic.StoreId, basic.Source, basic.Action,
            basic.ActionGroup, basic.ActionText, basic.EntityType, basic.EntityId, basic.Result, basic.Level, basic.HttpStatus, basic.ErrorCode, basic.Message,
            a.Ip?.ToString(), a.UserAgent, changes, a.CorrelationId, hidden ? null : a.HttpMethod, hidden ? null : a.Path, a.DurationMs));
    }

    /// <summary>Dòng của cửa hàng không được gán chỉ giữ nhóm, hành động, kết quả, mã lỗi, người, IP, giờ (02 mục 8b); message/path cũng ẩn vì có thể chứa mã đối tượng.</summary>
    private static bool IsHidden(AuditLog a, Scope scope) => scope.SuperAdmin && a.StoreId is { } s && !scope.Assigned.Contains(s);

    private static AuditLogDto ToDto(AuditLog a, Scope scope)
    {
        var hidden = IsHidden(a, scope);
        return new AuditLogDto(a.Id, a.CreatedAt, a.UserId, a.Username, a.UserRole, a.StoreId, a.Source.ToString(), a.Action, a.ActionGroup.ToString(), a.ActionText,
            a.EntityType, hidden ? null : a.EntityId, a.Result.ToString(), a.Level.ToString(), a.HttpStatus, a.ErrorCode, hidden ? null : a.Message);
    }

    private static string Like(string s) => "%" + s.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private static DateTime? ParseTime(string? s, string field)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (!DateTimeOffset.TryParse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var t))
            throw ApiException.Validation(field, "Thời điểm phải có dạng ISO 8601.");
        return t.UtcDateTime;
    }

    private static T? ParseEnum<T>(string? s, string field, string message) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (!Enum.TryParse<T>(s.Trim(), out var v) || !Enum.IsDefined(v)) throw ApiException.Validation(field, message);
        return v;
    }
}
