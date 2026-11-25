using System.Security.Claims;

namespace GroceryStore.Api.Infrastructure;

/// <summary>Cửa hàng đang chọn, chỉ lấy từ claim store_id (BR-42), không bao giờ từ body/query.</summary>
public interface ICurrentStore
{
    long? StoreId { get; }
}

public interface ICurrentUser
{
    long? UserId { get; }
    string? Username { get; }
    string? Role { get; }
}

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentStore, ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    private string? Claim(string type) => Principal?.FindFirstValue(type);

    public long? StoreId => long.TryParse(Claim("store_id"), out var v) ? v : null;
    public long? UserId => long.TryParse(Claim("sub"), out var v) ? v : null;
    public string? Username => Claim("username");
    public string? Role => Claim("role");
}
