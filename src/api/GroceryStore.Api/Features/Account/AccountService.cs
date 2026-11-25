using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Account;

public class AccountService(AppDbContext db, AuthService auth, IPasswordHasher<User> hasher, AuditContext audit,
    IConfiguration config, ILogger<AccountService> logger)
{
    private static readonly TimeSpan ResetLifetime = TimeSpan.FromMinutes(30);
    public const string NeutralMessage = "Nếu email tồn tại trong hệ thống, liên kết đặt lại mật khẩu đã được gửi.";

    public async Task<AuthResponse> ChangePasswordAsync(long userId, long? storeId, ChangePasswordRequest r, CancellationToken ct)
    {
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, r.CurrentPassword!) == PasswordVerificationResult.Failed)
            throw ApiException.Validation("currentPassword", "Mật khẩu hiện tại không đúng.");
        if (r.NewPassword == r.CurrentPassword)
            throw ApiException.Validation("newPassword", "Mật khẩu mới phải khác mật khẩu hiện tại.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        SetPassword(user, r.NewPassword!, mustChange: false);
        await db.SaveChangesAsync(ct);
        await db.RevokeRefreshTokensAsync(user.Id, ct: ct);
        // Phiên hiện tại được cấp lại; token_version tăng nên mọi phiên khác bị vô hiệu.
        var store = storeId is null ? null : await db.Stores.FirstOrDefaultAsync(s => s.Id == storeId, ct);
        var response = await auth.IssueAsync(user, store, ct);
        await tx.CommitAsync(ct);
        audit.Entity("User", user.Id);
        return response;
    }

    public async Task ForgotPasswordAsync(string email, CancellationToken ct)
    {
        var normalized = email.Trim().ToLower();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == normalized && u.Role != UserRole.Staff, ct);
        if (user is null || user.Status == UserStatus.Locked) return;

        var token = TokenService.NewRefreshToken();
        var now = DateTime.UtcNow;
        await db.PasswordResetTokens.Where(t => t.UserId == user.Id && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), ct);
        db.PasswordResetTokens.Add(new PasswordResetToken { UserId = user.Id, TokenHash = TokenService.Hash(token), ExpiresAt = now + ResetLifetime });
        await db.SaveChangesAsync(ct);

        var baseUrl = (config["App:WebBaseUrl"] ?? "http://localhost:4200").TrimEnd('/');
        // Email giả: dev ghi liên kết ra log thay vì gửi thật.
        logger.LogInformation("[EMAIL GIẢ] Gửi tới {Email}: liên kết đặt lại mật khẩu (hiệu lực 30 phút) {Link}",
            user.Email, $"{baseUrl}/dat-lai-mat-khau?token={token}");
        audit.Entity("User", user.Id);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest r, CancellationToken ct)
    {
        var hash = TokenService.Hash(r.Token!);
        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Dùng token nguyên tử: hai request song song cùng liên kết chỉ một request thắng.
        var used = await db.PasswordResetTokens.Where(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), ct);
        if (used == 0) throw new ApiException(422, "RESET_TOKEN_INVALID");

        var userId = await db.PasswordResetTokens.Where(t => t.TokenHash == hash).Select(t => t.UserId).FirstAsync(ct);
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        SetPassword(user, r.NewPassword!, mustChange: false);
        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        await db.SaveChangesAsync(ct);
        await db.RevokeRefreshTokensAsync(user.Id, ct: ct);
        await tx.CommitAsync(ct);
        audit.Actor(user, null);
        audit.Entity("User", user.Id);
    }

    /// <summary>Đặt mật khẩu mới, tăng token_version để mọi access token cũ bị vô hiệu (BR-39).</summary>
    public void SetPassword(User user, string password, bool mustChange)
    {
        user.PasswordHash = hasher.HashPassword(user, password);
        user.MustChangePassword = mustChange;
        user.TokenVersion++;
    }
}
