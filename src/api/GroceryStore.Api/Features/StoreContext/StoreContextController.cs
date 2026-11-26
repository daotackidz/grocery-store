using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.StoreContext;

public record MeResponse(UserDto User, long? CurrentStoreId, long? LastStoreId, List<StoreDto> Stores);

[ApiController]
[Authorize]
public class StoreContextController(AppDbContext db, AuthService auth, ICurrentUser currentUser, ICurrentStore currentStore) : ControllerBase
{
    [HttpGet("/api/me")]
    [Audit("auth.me", AuditGroup.Auth, "Xem thông tin phiên", OnSuccess = false)]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == currentUser.UserId, ct);
        var stores = user.Role == UserRole.Staff
            ? await db.Stores.Where(s => s.Id == user.StoreId).ToListAsync(ct)
            : await db.UserStores.Where(us => us.UserId == user.Id)
                .Join(db.Stores, us => us.StoreId, s => s.Id, (_, s) => s).OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);
        return Ok(new MeResponse(UserDto.From(user), currentStore.StoreId, user.LastStoreId, stores.Select(StoreDto.From).ToList()));
    }

    [HttpPost("/api/auth/select-store")]
    [Audit("auth.select_store", AuditGroup.Auth, "Chọn cửa hàng")]
    public async Task<IActionResult> SelectStore(SelectStoreRequest request, CancellationToken ct) =>
        Ok(await auth.SelectStoreAsync(currentUser.UserId!.Value, request, ct));
}
