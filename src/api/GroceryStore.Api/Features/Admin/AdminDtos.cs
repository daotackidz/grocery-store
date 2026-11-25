using FluentValidation;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;

namespace GroceryStore.Api.Features.Admin;

public static class StoreColors
{
    public static readonly string[] Allowed = ["#D97757", "#6A9BCC", "#788C5D", "#C46686", "#2E9191", "#6B4D9E"];
}

public record CreateStoreRequest(string? StoreCode, string? Name, string? Address, string? Phone, string? Color);
public record UpdateStoreRequest(string? StoreCode, string? Name, string? Address, string? Phone, string? Color);
public record AssignAdminRequest(string? Username, string? FullName, string? Email, string? Password, string? Role)
{
    /// <summary>Chỉ gửi username = gán Admin có sẵn; gửi thêm họ tên, email, mật khẩu, vai trò = tạo Admin mới.</summary>
    public bool IsNew => !string.IsNullOrWhiteSpace(FullName) || !string.IsNullOrWhiteSpace(Email) || !string.IsNullOrWhiteSpace(Password) || !string.IsNullOrWhiteSpace(Role);
}

public record StoreAdminDto(long Id, string StoreCode, string Name, string? Address, string? Phone, string Color, bool IsActive, int AdminCount, DateTime CreatedAt);
public record StoreAdminListResponse(List<StoreAdminDto> Items);
public record AdminUserDto(long UserId, string Username, string FullName, string? Email, string Role, string Status, DateTime AssignedAt)
{
    public static AdminUserDto From(User u, UserStore us) =>
        new(u.Id, u.Username, u.FullName, u.Email, u.Role.ToString(), u.Status.ToString(), us.CreatedAt);
}
public record AdminUserListResponse(List<AdminUserDto> Items, int ActiveSuperAdminCount);

public class CreateStoreRequestValidator : AbstractValidator<CreateStoreRequest>
{
    public CreateStoreRequestValidator()
    {
        RuleFor(x => x.StoreCode).NotEmpty().WithMessage("Mã cửa hàng không được để trống.")
            .Matches("^[A-Z0-9]{2,10}$").WithMessage("Mã cửa hàng gồm 2-10 ký tự A-Z hoặc 0-9.");
        StoreFields.Apply(this, x => x.Name, x => x.Address, x => x.Phone, x => x.Color);
    }
}

public class UpdateStoreRequestValidator : AbstractValidator<UpdateStoreRequest>
{
    public UpdateStoreRequestValidator() => StoreFields.Apply(this, x => x.Name, x => x.Address, x => x.Phone, x => x.Color);
}

internal static class StoreFields
{
    public static void Apply<T>(AbstractValidator<T> v, System.Linq.Expressions.Expression<Func<T, string?>> name,
        System.Linq.Expressions.Expression<Func<T, string?>> address, System.Linq.Expressions.Expression<Func<T, string?>> phone,
        System.Linq.Expressions.Expression<Func<T, string?>> color)
    {
        v.RuleFor(name).NotEmpty().WithMessage("Tên cửa hàng không được để trống.").MaximumLength(200).WithMessage("Tên cửa hàng tối đa 200 ký tự.");
        v.RuleFor(address).MaximumLength(300).WithMessage("Địa chỉ tối đa 300 ký tự.");
        v.RuleFor(phone).MaximumLength(20).WithMessage("Số điện thoại tối đa 20 ký tự.");
        v.RuleFor(color).Must(c => c is null || StoreColors.Allowed.Contains(c.ToUpperInvariant()))
            .WithMessage("Màu cửa hàng phải là một trong 6 màu được hỗ trợ.");
    }
}

public class AssignAdminRequestValidator : AbstractValidator<AssignAdminRequest>
{
    public AssignAdminRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("Tên đăng nhập không được để trống.")
            .MaximumLength(50).WithMessage("Tên đăng nhập tối đa 50 ký tự.")
            .Must(u => u is null || !u.Any(char.IsWhiteSpace)).WithMessage("Tên đăng nhập không được chứa khoảng trắng.");
        When(x => x.IsNew, () =>
        {
            RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ tên không được để trống.").MaximumLength(100).WithMessage("Họ tên tối đa 100 ký tự.");
            RuleFor(x => x.Email).NotEmpty().WithMessage("Email không được để trống.")
                .EmailAddress().WithMessage("Email không đúng định dạng.").MaximumLength(255).WithMessage("Email tối đa 255 ký tự.");
            RuleFor(x => x.Password).Strong();
            RuleFor(x => x.Role).Must(r => r is "Admin" or "SuperAdmin").WithMessage("Vai trò phải là Admin hoặc SuperAdmin.");
        });
    }
}
