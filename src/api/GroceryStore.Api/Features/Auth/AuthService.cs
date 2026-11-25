using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GroceryStore.Api.Features.Auth;

public class AuthService(AppDbContext db, TokenService tokens, IOptions<JwtOptions> jwt, AuditContext audit, IPasswordHasher<User> hasher)
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private readonly IPasswordHasher<User> _hasher = hasher;
    private static readonly User DummyUser = new();
    // Băm giả cùng thuật toán/tham số để tên không tồn tại tốn thời gian như tên có thật (chống dò tên qua thời gian).
    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<User>().HashPassword(DummyUser, "Dummy@Pass123"));

    public async Task<bool> NeedsSetupAsync(CancellationToken ct) => !await db.Users.AnyAsync(ct);

    public async Task<AuthResponse> SetupAsync(SetupRequest r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Khóa tư vấn: 2 request setup song song được xếp hàng, request sau thấy đã có tài khoản.
        await db.Database.ExecuteSqlRawAsync("select pg_advisory_xact_lock(2)", ct);
        if (await db.Users.AnyAsync(ct)) throw ApiException.Forbidden("Hệ thống đã được thiết lập.");

        var store = new Store { StoreCode = r.StoreCode!, Name = r.StoreName!.Trim() };
        var user = new User
        {
            Username = r.Username!.Trim(), Email = r.Email!.Trim(), FullName = r.FullName!.Trim(),
            Role = UserRole.SuperAdmin, MustChangePassword = false,
        };
        user.PasswordHash = _hasher.HashPassword(user, r.Password!);
        db.Stores.Add(store);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        store.CreatedByUserId = user.Id;
        db.UserStores.Add(new UserStore { UserId = user.Id, StoreId = store.Id, AssignedByUserId = user.Id });
        var response = await IssueAsync(user, store, ct);
        await tx.CommitAsync(ct);

        audit.Actor(user, store.Id);
        audit.Entity("Store", store.Id);
        return response;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest r, string source, CancellationToken ct)
    {
        var name = r.Username!.Trim();
        audit.Username = name; // dòng audit lỗi ghi tên đã gõ, không bao giờ ghi mật khẩu
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == name.ToLower(), ct);
        if (user is null)
        {
            _hasher.VerifyHashedPassword(DummyUser, DummyHash.Value, r.Password!);
            throw new ApiException(401, "AUTH_INVALID");
        }

        audit.UserId = user.Id;
        audit.Role = user.Role.ToString();
        audit.SetStore(null); // BR-52: lần đăng nhập sai không gắn cửa hàng; thành công thì Actor() gán lại

        var now = DateTime.UtcNow;
        if (user.LockoutUntil > now)
            throw new ApiException(403, "ACCOUNT_LOCKED", "Tài khoản bị khóa tạm thời 15 phút do nhập sai mật khẩu nhiều lần.");

        if (_hasher.VerifyHashedPassword(user, user.PasswordHash, r.Password!) == PasswordVerificationResult.Failed)
        {
            if (user.LockoutUntil is not null)
            {
                user.FailedLoginCount = 0; // hết thời gian khóa tạm, đếm lại
                user.LockoutUntil = null;
            }
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedLogins) user.LockoutUntil = now + LockoutDuration;
            await db.SaveChangesAsync(ct);
            throw new ApiException(401, "AUTH_INVALID");
        }

        if (user.Status == UserStatus.Locked)
            throw new ApiException(403, "ACCOUNT_LOCKED", "Tài khoản đã bị khóa, liên hệ chủ cửa hàng.");
        if (user.Role == UserRole.Staff && source == "Web")
            throw ApiException.Forbidden("Tài khoản không có quyền truy cập web quản trị.");

        Store? store = null;
        if (user.Role == UserRole.Staff)
        {
            store = await db.Stores.FirstAsync(s => s.Id == user.StoreId, ct);
            if (!store.IsActive) throw new ApiException(403, "STORE_INACTIVE");
        }
        else
        {
            var assigned = await db.UserStores.Where(us => us.UserId == user.Id)
                .Join(db.Stores, us => us.StoreId, s => s.Id, (_, s) => s).Take(2).ToListAsync(ct);
            if (assigned.Count == 1) store = assigned[0];
        }

        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        var response = await IssueAsync(user, store, ct);
        audit.Actor(user, store?.Id);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.Hash(refreshToken);
        var now = DateTime.UtcNow;
        var old = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (old is null || old.RevokedAt is not null || old.ExpiresAt <= now) throw new ApiException(401, "REFRESH_TOKEN_INVALID");

        // Thu hồi nguyên tử: hai request cùng dùng một token chỉ một request thắng.
        var revoked = await db.RefreshTokens.Where(t => t.Id == old.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        if (revoked == 0) throw new ApiException(401, "REFRESH_TOKEN_INVALID");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == old.UserId, ct);
        if (user is null || user.Status == UserStatus.Locked) throw new ApiException(401, "REFRESH_TOKEN_INVALID");
        Store? store = null;
        if (old.StoreId is { } sid)
        {
            store = await db.Stores.FirstOrDefaultAsync(s => s.Id == sid, ct);
            if (store is null || !await IsMemberAsync(user, sid, ct)) throw new ApiException(401, "REFRESH_TOKEN_INVALID");
        }
        return await IssueAsync(user, store, ct, replaces: old.Id);
    }

    public async Task LogoutAsync(long userId, string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.Hash(refreshToken);
        var now = DateTime.UtcNow;
        await db.RefreshTokens.Where(t => t.TokenHash == hash && t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    public async Task<AuthResponse> SelectStoreAsync(long userId, SelectStoreRequest r, CancellationToken ct)
    {
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        var store = await db.Stores.FirstOrDefaultAsync(s => s.Id == r.StoreId, ct);
        audit.Entity("Store", r.StoreId);
        // Cửa hàng không tồn tại và cửa hàng chưa được gán cùng trả 403, không lộ sự tồn tại.
        if (store is null || !await IsMemberAsync(user, store.Id, ct))
        {
            audit.SetStore(user.Role == UserRole.Staff ? user.StoreId : null);
            throw new ApiException(403, "CROSS_STORE_ACCESS");
        }
        if (user.Role == UserRole.Staff && !store.IsActive) throw new ApiException(403, "STORE_INACTIVE");

        if (!string.IsNullOrEmpty(r.RefreshToken))
        {
            var hash = TokenService.Hash(r.RefreshToken);
            var now = DateTime.UtcNow;
            await db.RefreshTokens.Where(t => t.TokenHash == hash && t.UserId == userId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        }
        var response = await IssueAsync(user, store, ct);
        audit.SetStore(store.Id);
        return response;
    }

    public async Task<bool> IsMemberAsync(User user, long storeId, CancellationToken ct) =>
        user.Role == UserRole.Staff
            ? user.StoreId == storeId
            : await db.UserStores.AnyAsync(us => us.UserId == user.Id && us.StoreId == storeId, ct);

    public async Task<AuthResponse> IssueAsync(User user, Store? store, CancellationToken ct, long? replaces = null)
    {
        var (access, expiresIn) = tokens.CreateAccessToken(user, store?.Id);
        var refresh = TokenService.NewRefreshToken();
        var row = new RefreshToken
        {
            UserId = user.Id, StoreId = store?.Id, TokenHash = TokenService.Hash(refresh),
            ExpiresAt = DateTime.UtcNow.AddDays(jwt.Value.RefreshDays),
        };
        db.RefreshTokens.Add(row);
        if (store is not null) user.LastStoreId = store.Id;
        await db.SaveChangesAsync(ct);
        if (replaces is not null)
            await db.RefreshTokens.Where(t => t.Id == replaces).ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedById, row.Id), ct);
        return new AuthResponse(access, refresh, expiresIn, store is null, UserDto.From(user), store is null ? null : StoreDto.From(store));
    }
}
