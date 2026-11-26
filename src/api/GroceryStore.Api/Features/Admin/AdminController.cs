using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Admin;

/// <summary>Quản lý cửa hàng và Admin (UC-25): chỉ SuperAdmin, không cần chọn cửa hàng.</summary>
[ApiController]
[Authorize(Roles = "SuperAdmin")]
[Route("api/admin/stores")]
public class AdminController(AppDbContext db, ICurrentUser currentUser, AuditContext audit, IPasswordHasher<User> hasher) : ControllerBase
{
    private long ActorId => currentUser.UserId!.Value;

    private static StoreAdminDto ToDto(Store s, int adminCount) =>
        new(s.Id, s.StoreCode, s.Name, s.Address, s.Phone, s.Color, s.IsActive, adminCount, s.CreatedAt);

    private async Task<Store> FindStoreAsync(long id, CancellationToken ct) =>
        await db.Stores.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException();

    private async Task<StoreAdminDto> DtoAsync(Store s, CancellationToken ct) =>
        ToDto(s, await db.UserStores.CountAsync(us => us.StoreId == s.Id, ct));

    [HttpGet]
    [Audit("store.list", AuditGroup.Store, "Xem danh sách cửa hàng", OnSuccess = false)]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var counts = await db.UserStores.GroupBy(us => us.StoreId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var stores = await db.Stores.OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);
        return Ok(new StoreAdminListResponse(stores.Select(s => ToDto(s, counts.GetValueOrDefault(s.Id))).ToList()));
    }

    [HttpPost]
    [Audit("store.create", AuditGroup.Store, "Tạo cửa hàng")]
    public async Task<IActionResult> Create(CreateStoreRequest r, CancellationToken ct)
    {
        var code = r.StoreCode!;
        if (await db.Stores.AnyAsync(s => s.StoreCode.ToLower() == code.ToLower(), ct))
            throw new ApiException(409, "STORE_CODE_DUPLICATED");
        var store = new Store
        {
            StoreCode = code, Name = r.Name!.Trim(), Address = r.Address?.Trim(), Phone = r.Phone?.Trim(),
            Color = r.Color?.ToUpperInvariant() ?? StoreColors.Allowed[0], CreatedByUserId = ActorId,
        };
        db.Stores.Add(store);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new ApiException(409, "STORE_CODE_DUPLICATED");
        }
        audit.Entity("Store", store.Id);
        return StatusCode(201, ToDto(store, 0));
    }

    [HttpPut("{id:long}")]
    [Audit("store.update", AuditGroup.Store, "Sửa cửa hàng")]
    public async Task<IActionResult> Update(long id, UpdateStoreRequest r, CancellationToken ct)
    {
        var store = await FindStoreAsync(id, ct);
        audit.Entity("Store", id);
        if (r.StoreCode is not null && r.StoreCode != store.StoreCode)
            throw ApiException.Validation("storeCode", "Mã cửa hàng không được thay đổi.");
        var color = r.Color?.ToUpperInvariant() ?? store.Color;
        audit.Diff("name", store.Name, r.Name!.Trim());
        audit.Diff("address", store.Address, r.Address?.Trim());
        audit.Diff("phone", store.Phone, r.Phone?.Trim());
        audit.Diff("color", store.Color, color);
        store.Name = r.Name!.Trim();
        store.Address = r.Address?.Trim();
        store.Phone = r.Phone?.Trim();
        store.Color = color;
        await db.SaveChangesAsync(ct);
        return Ok(await DtoAsync(store, ct));
    }

    [HttpPost("{id:long}/deactivate")]
    [Audit("store.deactivate", AuditGroup.Store, "Ngưng hoạt động cửa hàng")]
    public Task<IActionResult> Deactivate(long id, CancellationToken ct) => SetActiveAsync(id, false, ct);

    [HttpPost("{id:long}/activate")]
    [Audit("store.activate", AuditGroup.Store, "Mở lại cửa hàng")]
    public Task<IActionResult> Activate(long id, CancellationToken ct) => SetActiveAsync(id, true, ct);

    private async Task<IActionResult> SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        var store = await FindStoreAsync(id, ct);
        audit.Entity("Store", id);
        if (store.IsActive == active)
            throw ApiException.Conflict(active ? "Cửa hàng đang hoạt động." : "Cửa hàng đã ngưng hoạt động.");
        audit.Diff("is_active", store.IsActive, active);
        store.IsActive = active;
        await db.SaveChangesAsync(ct);
        return Ok(await DtoAsync(store, ct));
    }

    [HttpGet("{id:long}/admins")]
    [Audit("store.admin_list", AuditGroup.Store, "Xem quản trị viên cửa hàng", OnSuccess = false)]
    public async Task<IActionResult> ListAdmins(long id, CancellationToken ct)
    {
        await FindStoreAsync(id, ct);
        var rows = await db.UserStores.Where(us => us.StoreId == id)
            .Join(db.Users, us => us.UserId, u => u.Id, (us, u) => new { u, us }).OrderBy(x => x.u.Username).ToListAsync(ct);
        var superAdmins = await db.Users.CountAsync(u => u.Role == UserRole.SuperAdmin && u.Status == UserStatus.Active, ct);
        return Ok(new AdminUserListResponse(rows.Select(x => AdminUserDto.From(x.u, x.us)).ToList(), superAdmins));
    }

    [HttpPost("{id:long}/admins")]
    [Audit("store.admin_assign", AuditGroup.Store, "Gán quản trị viên vào cửa hàng")]
    public async Task<IActionResult> AssignAdmin(long id, AssignAdminRequest r, CancellationToken ct)
    {
        await FindStoreAsync(id, ct);
        audit.Entity("Store", id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        User user;
        if (r.IsNew)
        {
            var username = r.Username!.Trim();
            var email = r.Email!.Trim();
            if (await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct)) throw new ApiException(409, "USERNAME_DUPLICATED");
            if (await db.Users.AnyAsync(u => u.Email != null && u.Email.ToLower() == email.ToLower(), ct)) throw new ApiException(409, "EMAIL_DUPLICATED");
            user = new User
            {
                Username = username, Email = email, FullName = r.FullName!.Trim(),
                Role = Enum.Parse<UserRole>(r.Role!), MustChangePassword = true, CreatedByUserId = ActorId,
            };
            user.PasswordHash = hasher.HashPassword(user, r.Password!);
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            var name = r.Username!.Trim();
            user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == name.ToLower() && u.Role != UserRole.Staff, ct)
                ?? throw ApiException.Validation("username", "Không tìm thấy quản trị viên với tên đăng nhập này.");
            if (await db.UserStores.AnyAsync(us => us.UserId == user.Id && us.StoreId == id, ct))
                throw ApiException.Conflict("Quản trị viên đã thuộc cửa hàng này.");
        }
        var link = new UserStore { UserId = user.Id, StoreId = id, AssignedByUserId = ActorId };
        db.UserStores.Add(link);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        audit.Changes = new() { ["admin"] = user.Username, ["created"] = r.IsNew };
        return StatusCode(201, AdminUserDto.From(user, link));
    }

    [HttpDelete("{id:long}/admins/{userId:long}")]
    [Audit("store.admin_remove", AuditGroup.Store, "Gỡ quản trị viên khỏi cửa hàng")]
    public async Task<IActionResult> RemoveAdmin(long id, long userId, CancellationToken ct)
    {
        audit.Entity("Store", id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Khóa dòng cửa hàng để các request gỡ song song được xếp hàng, mỗi request đếm lại Admin còn lại (BR-40).
        await db.Database.ExecuteSqlAsync($"select id from stores where id = {id} for update", ct);
        if (!await db.Stores.AnyAsync(s => s.Id == id, ct)) throw new NotFoundException();
        var link = await db.UserStores.FirstOrDefaultAsync(us => us.StoreId == id && us.UserId == userId, ct) ?? throw new NotFoundException();

        var remainingActive = await db.UserStores.Where(us => us.StoreId == id && us.UserId != userId)
            .Join(db.Users, us => us.UserId, u => u.Id, (_, u) => u).CountAsync(u => u.Status == UserStatus.Active, ct);
        if (remainingActive == 0) throw new ApiException(409, "LAST_ADMIN");

        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        db.UserStores.Remove(link);
        user.TokenVersion++;
        if (user.LastStoreId == id) user.LastStoreId = null;
        await db.SaveChangesAsync(ct);
        await db.RevokeRefreshTokensAsync(userId, id, ct);
        await tx.CommitAsync(ct);
        audit.Changes = new() { ["admin"] = user.Username };
        return NoContent();
    }
}
