using FluentValidation;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Admin;

public record ChangeRoleRequest(string? Role);
public record AdminAccountDto(long Id, string Username, string FullName, string? Email, string Role, string Status)
{
    public static AdminAccountDto From(User u) => new(u.Id, u.Username, u.FullName, u.Email, u.Role.ToString(), u.Status.ToString());
}

public class ChangeRoleRequestValidator : AbstractValidator<ChangeRoleRequest>
{
    public ChangeRoleRequestValidator() => RuleFor(x => x.Role).Must(r => r is "Admin" or "SuperAdmin").WithMessage("Vai trò phải là Admin hoặc SuperAdmin.");
}

/// <summary>Khóa/mở khóa và đổi vai trò Admin/SuperAdmin (UC-25, BR-40, BR-46): chỉ SuperAdmin.</summary>
[ApiController]
[Authorize(Roles = "SuperAdmin")]
[Route("api/admin/users")]
public class AdminUsersController(AppDbContext db, AuditContext audit) : ControllerBase
{
    [HttpPost("{id:long}/lock")]
    [Audit("admin_user.lock", AuditGroup.Store, "Khóa quản trị viên")]
    public Task<IActionResult> Lock(long id, CancellationToken ct) => ChangeAsync(id, ct, (u, c) =>
    {
        if (u.Status == UserStatus.Locked) throw ApiException.Conflict("Tài khoản đã bị khóa.");
        return Task.FromResult(new Change(true, true, async () =>
        {
            audit.Diff("status", "Active", "Locked");
            u.Status = UserStatus.Locked;
            await db.RevokeRefreshTokensAsync(u.Id, ct: c);
        }));
    });

    [HttpPost("{id:long}/unlock")]
    [Audit("admin_user.unlock", AuditGroup.Store, "Mở khóa quản trị viên")]
    public Task<IActionResult> Unlock(long id, CancellationToken ct) => ChangeAsync(id, ct, (u, _) =>
    {
        if (u.Status == UserStatus.Active) throw ApiException.Conflict("Tài khoản không bị khóa.");
        return Task.FromResult(new Change(false, false, () =>
        {
            audit.Diff("status", "Locked", "Active");
            u.Status = UserStatus.Active;
            u.FailedLoginCount = 0;
            u.LockoutUntil = null;
            return Task.CompletedTask;
        }));
    });

    [HttpPut("{id:long}/role")]
    [Audit("admin_user.change_role", AuditGroup.Store, "Đổi vai trò quản trị viên")]
    public Task<IActionResult> ChangeRole(long id, ChangeRoleRequest r, CancellationToken ct)
    {
        var role = Enum.Parse<UserRole>(r.Role!);
        return ChangeAsync(id, ct, (u, _) =>
        {
            if (u.Role == role) throw ApiException.Conflict("Vai trò không thay đổi.");
            return Task.FromResult(new Change(role == UserRole.Admin, false, () =>
            {
                audit.Diff("role", u.Role.ToString(), role.ToString());
                u.Role = role;
                return Task.CompletedTask;
            }));
        });
    }

    /// <summary>LosesSuperAdmin: thao tác làm mất một SuperAdmin hoạt động; LosesSeat: làm mất một Admin hoạt động của các cửa hàng được gán.</summary>
    private record Change(bool LosesSuperAdmin, bool LosesSeat, Func<Task> Apply);

    private async Task<IActionResult> ChangeAsync(long id, CancellationToken ct, Func<User, CancellationToken, Task<Change>> plan)
    {
        audit.Entity("User", id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Khóa tư vấn + khóa dòng cửa hàng: các request song song xếp hàng, mỗi request đếm lại sau khi request trước commit.
        await db.Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(1)", ct);
        await db.Database.ExecuteSqlAsync($"select id from stores where id in (select store_id from user_stores where user_id = {id}) order by id for update", ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.Role != UserRole.Staff, ct) ?? throw new NotFoundException();
        var change = await plan(user, ct);

        if (user.Status == UserStatus.Active)
        {
            if (change.LosesSuperAdmin && user.Role == UserRole.SuperAdmin
                && !await db.Users.AnyAsync(u => u.Id != id && u.Role == UserRole.SuperAdmin && u.Status == UserStatus.Active, ct))
                throw new ApiException(409, "LAST_SUPERADMIN");
            if (change.LosesSeat)
            {
                var stores = await db.UserStores.Where(us => us.UserId == id).Select(us => us.StoreId).ToListAsync(ct);
                foreach (var storeId in stores)
                {
                    var others = await db.UserStores.Where(us => us.StoreId == storeId && us.UserId != id)
                        .Join(db.Users, us => us.UserId, u => u.Id, (_, u) => u).AnyAsync(u => u.Status == UserStatus.Active, ct);
                    if (!others) throw new ApiException(409, "LAST_ADMIN");
                }
            }
        }

        await change.Apply();
        user.TokenVersion++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(AdminAccountDto.From(user));
    }
}
