using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Api.Features.Account;

[ApiController]
public class AccountController(AccountService account, ICurrentUser currentUser, ICurrentStore currentStore) : ControllerBase
{
    [Authorize]
    [HttpPost("/api/account/change-password")]
    [Audit("account.change_password", AuditGroup.Account, "Đổi mật khẩu")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct) =>
        Ok(await account.ChangePasswordAsync(currentUser.UserId!.Value, currentStore.StoreId, request, ct));

    [HttpPost("/api/auth/forgot-password")]
    [Audit("auth.forgot_password", AuditGroup.Auth, "Yêu cầu quên mật khẩu")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await account.ForgotPasswordAsync(request.Email!, ct);
        return Ok(new MessageResponse(AccountService.NeutralMessage));
    }

    [HttpPost("/api/auth/reset-password")]
    [Audit("auth.reset_password", AuditGroup.Auth, "Đặt lại mật khẩu")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await account.ResetPasswordAsync(request, ct);
        return Ok(new MessageResponse("Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới."));
    }
}
