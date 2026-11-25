using System.Text.Json;
using GroceryStore.Api.Domain;

namespace GroceryStore.Api.Infrastructure.Audit;

public static class AuditKeys
{
    public const string ErrorCode = "audit.errorCode";
    public const string Exception = "audit.exception";
    public const string Detail = "audit.detail";
}

/// <summary>
/// Thông tin bổ sung cho dòng audit của request hiện tại (đối tượng bị tác động, thay đổi, người thao tác khi chưa có token).
/// </summary>
public class AuditContext
{
    public long? UserId { get; set; }
    public string? Username { get; set; }
    public string? Role { get; set; }
    public bool StoreOverridden { get; private set; }
    public long? StoreId { get; private set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public Dictionary<string, object?>? Changes { get; set; }

    public void SetStore(long? storeId)
    {
        StoreOverridden = true;
        StoreId = storeId;
    }

    public void Actor(User user, long? storeId)
    {
        UserId = user.Id;
        Username = user.Username;
        Role = user.Role.ToString();
        SetStore(storeId);
    }

    public void Entity(string type, object id)
    {
        EntityType = type;
        EntityId = id.ToString();
    }

    /// <summary>Ghi nhận thay đổi một trường theo dạng {"field":{"old":..,"new":..}}; bỏ qua nếu không đổi.</summary>
    public void Diff(string field, object? oldValue, object? newValue)
    {
        if (Equals(oldValue, newValue)) return;
        (Changes ??= [])[field] = new Dictionary<string, object?> { ["old"] = oldValue, ["new"] = newValue };
    }
}

public static class AuditSanitizer
{
    private const int MaxBytes = 4096;
    private static readonly string[] Blocked = ["password", "token", "secret", "hash", "authorization", "reset"];

    /// <summary>Loại khóa nhạy cảm (BR-50) và cắt còn tối đa 4 KB mà vẫn là JSON hợp lệ.</summary>
    public static string? ToJson(Dictionary<string, object?>? changes)
    {
        if (changes is null || changes.Count == 0) return null;
        var kept = new Dictionary<string, object?>();
        foreach (var (key, value) in changes)
        {
            if (IsBlocked(key)) continue;
            kept[key] = Clean(value);
            if (JsonSerializer.SerializeToUtf8Bytes(kept).Length > MaxBytes)
            {
                kept.Remove(key);
                kept["_truncated"] = true;
                break;
            }
        }
        return kept.Count == 0 ? null : JsonSerializer.Serialize(kept);
    }

    private static bool IsBlocked(string key) => Blocked.Any(b => key.Contains(b, StringComparison.OrdinalIgnoreCase));

    private static object? Clean(object? value) => value is IDictionary<string, object?> d
        ? d.Where(kv => !IsBlocked(kv.Key)).ToDictionary(kv => kv.Key, kv => Clean(kv.Value))
        : value;
}
