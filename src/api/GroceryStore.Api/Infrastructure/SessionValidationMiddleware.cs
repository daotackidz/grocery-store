using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Infrastructure;

/// <summary>
/// Mỗi request đã xác thực: kiểm `ver` với users.token_version, tài khoản chưa khóa, và cửa hàng trong token
/// phải thuộc người dùng (user_stores hoặc users.store_id). Sai thì 401/403 và dòng audit Security.
/// </summary>
public class SessionValidationMiddleware(RequestDelegate next)
{
    private static readonly string[] AllowedWhileMustChange = ["/api/account/change-password", "/api/auth/logout", "/api/auth/refresh", "/api/me"];
    private static readonly string[] ExemptFromInactiveWrite = ["/api/auth", "/api/account", "/api/admin"];

    public async Task InvokeAsync(HttpContext ctx)
    {
        if (ctx.User.Identity?.IsAuthenticated != true)
        {
            await next(ctx);
            return;
        }

        var db = ctx.RequestServices.GetRequiredService<AppDbContext>();
        var userId = long.TryParse(ctx.User.FindFirst("sub")?.Value, out var id) ? id : 0;
        var ver = int.TryParse(ctx.User.FindFirst("ver")?.Value, out var v) ? v : -1;
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.Role, u.Status, u.TokenVersion, u.StoreId, u.MustChangePassword }).FirstOrDefaultAsync(ctx.RequestAborted);
        if (user is null || user.TokenVersion != ver || user.Status == UserStatus.Locked)
            throw new ApiException(401, "TOKEN_VERSION_MISMATCH");

        if (user.MustChangePassword && !AllowedWhileMustChange.Any(p => ctx.Request.Path.Equals(p, StringComparison.OrdinalIgnoreCase)))
            throw new ApiException(403, "PASSWORD_CHANGE_REQUIRED");

        if (long.TryParse(ctx.User.FindFirst("store_id")?.Value, out var storeId))
        {
            var isActive = await db.Stores.Where(s => s.Id == storeId).Select(s => (bool?)s.IsActive).FirstOrDefaultAsync(ctx.RequestAborted);
            var isMember = user.Role == UserRole.Staff
                ? user.StoreId == storeId
                : await db.UserStores.AnyAsync(us => us.UserId == userId && us.StoreId == storeId, ctx.RequestAborted);
            if (!isMember || isActive is null)
            {
                // Dòng audit gắn với cửa hàng của người thực hiện (không phải cửa hàng bị truy cập) để Admin cửa hàng kia không thấy.
                var own = user.Role == UserRole.Staff
                    ? user.StoreId
                    : await OnlyStoreAsync(db, userId, ctx.RequestAborted);
                ctx.RequestServices.GetRequiredService<AuditContext>().SetStore(own);
                throw new ApiException(403, "CROSS_STORE_ACCESS");
            }
            if (user.Role == UserRole.Staff && isActive == false) throw new ApiException(403, "STORE_INACTIVE");
            // Admin xem được cửa hàng ngưng nhưng không ghi được (BR-44); auth/account/admin là ngoại lệ.
            if (isActive == false && !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method) && !HttpMethods.IsOptions(ctx.Request.Method)
                && !ExemptFromInactiveWrite.Any(p => ctx.Request.Path.StartsWithSegments(p)))
                throw new ApiException(403, "STORE_INACTIVE");
        }

        await next(ctx);
    }

    private static async Task<long?> OnlyStoreAsync(AppDbContext db, long userId, CancellationToken ct)
    {
        var ids = await db.UserStores.Where(us => us.UserId == userId).Select(us => us.StoreId).Take(2).ToListAsync(ct);
        return ids.Count == 1 ? ids[0] : null;
    }
}
