using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Account;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Staff;

/// <summary>Nhân viên của cửa hàng đang chọn (UC-06, 07, 26). Admin/SuperAdmin; token của cửa hàng đã được middleware kiểm thành viên.</summary>
[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[RequireStore]
[Route("api/staff")]
public class StaffController(AppDbContext db, ICurrentUser currentUser, ICurrentStore currentStore, AuditContext audit,
    IPasswordHasher<User> hasher, AccountService account) : ControllerBase
{
    private long StoreId => currentStore.StoreId!.Value;

    private async Task<User> FindStaffAsync(long id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role == UserRole.Staff && u.StoreId == StoreId, ct);
        if (user is not null) return user;
        // Staff có ở cửa hàng khác: client vẫn nhận 404, audit ghi truy cập chéo.
        throw new NotFoundException(await db.Users.AnyAsync(u => u.Id == id && u.Role == UserRole.Staff, ct));
    }

    [HttpGet]
    [Audit("staff.list", AuditGroup.Staff, "Xem danh sách nhân viên", OnSuccess = false)]
    public async Task<IActionResult> List(string? q, string? status, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1) throw ApiException.Validation("page", "Trang phải từ 1.");
        if (pageSize is < 1 or > 100) throw ApiException.Validation("pageSize", "Số dòng mỗi trang từ 1 đến 100.");
        var query = db.Users.AsNoTracking().Where(u => u.Role == UserRole.Staff && u.StoreId == StoreId);
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<UserStatus>(status, true, out var s)) throw ApiException.Validation("status", "Trạng thái phải là Active hoặc Locked.");
            query = query.Where(u => u.Status == s);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(u => u.Username.ToLower().Contains(term) || u.FullName.ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new StaffListResponse(items.Select(StaffDto.From).ToList(), page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize)));
    }

    [HttpPost]
    [Audit("staff.create", AuditGroup.Staff, "Tạo nhân viên")]
    public async Task<IActionResult> Create(CreateStaffRequest r, CancellationToken ct)
    {
        var username = r.Username!.Trim();
        if (await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct)) throw new ApiException(409, "USERNAME_DUPLICATED");
        var user = new User
        {
            Username = username, FullName = r.FullName!.Trim(), Role = UserRole.Staff, StoreId = StoreId,
            CanManageProducts = r.CanManageProducts, MustChangePassword = true, CreatedByUserId = currentUser.UserId,
        };
        user.PasswordHash = hasher.HashPassword(user, r.Password!);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new ApiException(409, "USERNAME_DUPLICATED");
        }
        audit.Entity("User", user.Id);
        return StatusCode(201, StaffDto.From(user));
    }

    [HttpPut("{id:long}")]
    [Audit("staff.update", AuditGroup.Staff, "Sửa nhân viên")]
    public async Task<IActionResult> Update(long id, UpdateStaffRequest r, CancellationToken ct)
    {
        var user = await FindStaffAsync(id, ct);
        audit.Entity("User", id);
        audit.Diff("full_name", user.FullName, r.FullName!.Trim());
        audit.Diff("can_manage_products", user.CanManageProducts, r.CanManageProducts);
        user.FullName = r.FullName!.Trim();
        user.CanManageProducts = r.CanManageProducts;
        await db.SaveChangesAsync(ct);
        return Ok(StaffDto.From(user));
    }

    [HttpPost("{id:long}/lock")]
    [Audit("staff.lock", AuditGroup.Staff, "Khóa nhân viên")]
    public async Task<IActionResult> Lock(long id, CancellationToken ct)
    {
        var user = await FindStaffAsync(id, ct);
        audit.Entity("User", id);
        if (user.Status == UserStatus.Locked) throw ApiException.Conflict("Nhân viên đã bị khóa.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        user.Status = UserStatus.Locked;
        user.TokenVersion++;
        await db.SaveChangesAsync(ct);
        await db.RevokeRefreshTokensAsync(id, ct: ct);
        await tx.CommitAsync(ct);
        audit.Diff("status", "Active", "Locked");
        return Ok(StaffDto.From(user));
    }

    [HttpPost("{id:long}/unlock")]
    [Audit("staff.unlock", AuditGroup.Staff, "Mở khóa nhân viên")]
    public async Task<IActionResult> Unlock(long id, CancellationToken ct)
    {
        var user = await FindStaffAsync(id, ct);
        audit.Entity("User", id);
        if (user.Status == UserStatus.Active) throw ApiException.Conflict("Nhân viên không bị khóa.");
        user.Status = UserStatus.Active;
        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        await db.SaveChangesAsync(ct);
        audit.Diff("status", "Locked", "Active");
        return Ok(StaffDto.From(user));
    }

    [HttpPost("{id:long}/reset-password")]
    [Audit("staff.reset_password", AuditGroup.Staff, "Đặt lại mật khẩu nhân viên")]
    public async Task<IActionResult> ResetPassword(long id, StaffPasswordRequest r, CancellationToken ct)
    {
        var user = await FindStaffAsync(id, ct);
        audit.Entity("User", id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        account.SetPassword(user, r.Password!, mustChange: true);
        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        await db.SaveChangesAsync(ct);
        await db.RevokeRefreshTokensAsync(id, ct: ct);
        await tx.CommitAsync(ct);
        return Ok(StaffDto.From(user));
    }

    [HttpPost("{id:long}/transfer")]
    [Audit("staff.transfer", AuditGroup.Staff, "Chuyển nhân viên sang cửa hàng khác")]
    public async Task<IActionResult> Transfer(long id, TransferStaffRequest r, CancellationToken ct)
    {
        var user = await FindStaffAsync(id, ct);
        audit.Entity("User", id);
        var actorId = currentUser.UserId!.Value;
        if (r.TargetStoreId == StoreId) throw ApiException.Validation("targetStoreId", "Cửa hàng đích phải khác cửa hàng hiện tại.");
        // Cửa hàng đích không tồn tại hoặc không được gán đều trả 403, không lộ sự tồn tại.
        if (!await db.UserStores.AnyAsync(us => us.UserId == actorId && us.StoreId == r.TargetStoreId, ct))
            throw new ApiException(403, "CROSS_STORE_ACCESS");
        var target = await db.Stores.FirstAsync(s => s.Id == r.TargetStoreId, ct);
        if (!target.IsActive) throw ApiException.Validation("targetStoreId", "Cửa hàng đích đang ngưng hoạt động.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StaffTransfers.Add(new StaffTransfer { UserId = id, FromStoreId = StoreId, ToStoreId = target.Id, TransferredByUserId = actorId });
        user.StoreId = target.Id;
        user.CanManageProducts = false;
        user.TokenVersion++;
        await db.SaveChangesAsync(ct);
        await db.RevokeRefreshTokensAsync(id, ct: ct);
        await tx.CommitAsync(ct);
        audit.Diff("store_id", StoreId, target.Id);
        return Ok(StaffDto.From(user));
    }
}
