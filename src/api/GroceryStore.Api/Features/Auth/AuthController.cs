using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Api.Features.Auth;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, ICurrentUser currentUser) : ControllerBase
{
    private string Source => (string)HttpContext.Items[ClientHeaderMiddleware.ItemKey]!;

    [HttpGet("setup-status")]
    public async Task<IActionResult> SetupStatus(CancellationToken ct) => Ok(new { needsSetup = await auth.NeedsSetupAsync(ct) });

    [HttpPost("setup")]
    [Audit("auth.setup", AuditGroup.Auth, "Thiết lập hệ thống lần đầu")]
    public async Task<IActionResult> Setup(SetupRequest request, CancellationToken ct) => Ok(await auth.SetupAsync(request, ct));

    [HttpPost("login")]
    [Audit("auth.login", AuditGroup.Auth, "Đăng nhập")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct) => Ok(await auth.LoginAsync(request, Source, ct));

    [HttpPost("refresh")]
    [Audit("auth.refresh", AuditGroup.Auth, "Làm mới phiên", OnSuccess = false)]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken ct) => Ok(await auth.RefreshAsync(request.RefreshToken!, ct));

    [Authorize]
    [HttpPost("logout")]
    [Audit("auth.logout", AuditGroup.Auth, "Đăng xuất")]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(currentUser.UserId!.Value, request.RefreshToken!, ct);
        return NoContent();
    }
}
