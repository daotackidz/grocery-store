using FluentValidation;
using GroceryStore.Api.Domain;

namespace GroceryStore.Api.Features.Auth;

public record SetupRequest(string? StoreName, string? StoreCode, string? FullName, string? Username, string? Email, string? Password, string? ConfirmPassword);
public record LoginRequest(string? Username, string? Password);
public record RefreshRequest(string? RefreshToken);
public record LogoutRequest(string? RefreshToken);
public record SelectStoreRequest(long StoreId, string? RefreshToken);

public record UserDto(long Id, string Username, string FullName, string? Email, string Role, bool CanManageProducts, bool MustChangePassword)
{
    public static UserDto From(User u) => new(u.Id, u.Username, u.FullName, u.Email, u.Role.ToString(), u.CanManageProducts, u.MustChangePassword);
}

public record StoreDto(long Id, string StoreCode, string Name, string Color, bool IsActive)
{
    public static StoreDto From(Store s) => new(s.Id, s.StoreCode, s.Name, s.Color, s.IsActive);
}

public record AuthResponse(string AccessToken, string RefreshToken, int ExpiresIn, bool RequiresStoreSelection, UserDto User, StoreDto? Store);

public static class PasswordRules
{
    /// <summary>BR-38: tối thiểu 8 ký tự, có chữ và số.</summary>
    public static IRuleBuilderOptions<T, string?> Strong<T>(this IRuleBuilder<T, string?> rule) => rule
        .NotEmpty().WithMessage("Mật khẩu không được để trống.")
        .MinimumLength(8).WithMessage("Mật khẩu phải có ít nhất 8 ký tự.")
        .Must(p => p is not null && p.Any(char.IsLetter) && p.Any(char.IsDigit)).WithMessage("Mật khẩu phải gồm cả chữ và số.");
}

public class SetupRequestValidator : AbstractValidator<SetupRequest>
{
    public SetupRequestValidator()
    {
        RuleFor(x => x.StoreName).NotEmpty().WithMessage("Tên cửa hàng không được để trống.")
            .MaximumLength(200).WithMessage("Tên cửa hàng tối đa 200 ký tự.");
        RuleFor(x => x.StoreCode).NotEmpty().WithMessage("Mã cửa hàng không được để trống.")
            .Matches("^[A-Z0-9]{2,10}$").WithMessage("Mã cửa hàng gồm 2-10 ký tự A-Z hoặc 0-9.");
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ tên không được để trống.")
            .MaximumLength(100).WithMessage("Họ tên tối đa 100 ký tự.");
        RuleFor(x => x.Username).NotEmpty().WithMessage("Tên đăng nhập không được để trống.")
            .MaximumLength(50).WithMessage("Tên đăng nhập tối đa 50 ký tự.")
            .Must(u => u is null || !u.Any(char.IsWhiteSpace)).WithMessage("Tên đăng nhập không được chứa khoảng trắng.");
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email không được để trống.")
            .EmailAddress().WithMessage("Email không đúng định dạng.")
            .MaximumLength(255).WithMessage("Email tối đa 255 ký tự.");
        RuleFor(x => x.Password).Strong();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Mật khẩu nhập lại không khớp.");
    }
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("Tên đăng nhập không được để trống.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Mật khẩu không được để trống.");
    }
}

public class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator() => RuleFor(x => x.RefreshToken).NotEmpty().WithMessage("Thiếu refresh token.");
}

public class LogoutRequestValidator : AbstractValidator<LogoutRequest>
{
    public LogoutRequestValidator() => RuleFor(x => x.RefreshToken).NotEmpty().WithMessage("Thiếu refresh token.");
}

public class SelectStoreRequestValidator : AbstractValidator<SelectStoreRequest>
{
    public SelectStoreRequestValidator() => RuleFor(x => x.StoreId).GreaterThan(0).WithMessage("Vui lòng chọn cửa hàng.");
}
