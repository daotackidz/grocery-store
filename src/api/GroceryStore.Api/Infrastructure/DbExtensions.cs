using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Infrastructure;

public static class DbExtensions
{
    /// <summary>Thu hồi refresh token còn hiệu lực của người dùng (toàn bộ, hoặc chỉ của một cửa hàng).</summary>
    public static Task<int> RevokeRefreshTokensAsync(this AppDbContext db, long userId, long? storeId = null, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null && (storeId == null || t.StoreId == storeId))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    public static bool IsUniqueViolation(this DbUpdateException ex) =>
        ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation };

    /// <summary>
    /// Tìm theo id trong cửa hàng hiện tại. Không thấy thì 404; nếu bản ghi có ở cửa hàng khác thì đánh dấu truy cập chéo
    /// (client vẫn nhận 404, audit ghi CROSS_STORE_ACCESS).
    /// </summary>
    public static async Task<T> FindOrNotFoundAsync<T>(this AppDbContext db, long id, CancellationToken ct = default)
        where T : BaseEntity, IStoreOwned
    {
        var entity = await db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entity is not null) return entity;
        var other = await db.Set<T>().IgnoreQueryFilters(["tenant"]).AnyAsync(e => e.Id == id, ct);
        throw new NotFoundException(other);
    }
}
