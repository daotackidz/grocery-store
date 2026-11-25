using FluentValidation;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;

namespace GroceryStore.Api.Features.Staff;

public record CreateStaffRequest(string? FullName, string? Username, string? Password, bool CanManageProducts);
public record UpdateStaffRequest(string? FullName, bool CanManageProducts);
public record StaffPasswordRequest(string? Password);
public record TransferStaffRequest(long TargetStoreId);

public record StaffDto(long Id, string Username, string FullName, string Status, bool CanManageProducts, bool MustChangePassword, DateTime CreatedAt)
{
    public static StaffDto From(User u) => new(u.Id, u.Username, u.FullName, u.Status.ToString(), u.CanManageProducts, u.MustChangePassword, u.CreatedAt);
}

public record StaffListResponse(List<StaffDto> Items, int Page, int PageSize, int TotalItems, int TotalPages);

public class CreateStaffRequestValidator : AbstractValidator<CreateStaffRequest>
{
    public CreateStaffRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ tên không được để trống.").MaximumLength(100).WithMessage("Họ tên tối đa 100 ký tự.");
        RuleFor(x => x.Username).NotEmpty().WithMessage("Tên đăng nhập không được để trống.")
            .MaximumLength(50).WithMessage("Tên đăng nhập tối đa 50 ký tự.")
            .Must(u => u is null || !u.Any(char.IsWhiteSpace)).WithMessage("Tên đăng nhập không được chứa khoảng trắng.");
        RuleFor(x => x.Password).Strong();
    }
}

public class UpdateStaffRequestValidator : AbstractValidator<UpdateStaffRequest>
{
    public UpdateStaffRequestValidator() =>
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ tên không được để trống.").MaximumLength(100).WithMessage("Họ tên tối đa 100 ký tự.");
}

public class StaffPasswordRequestValidator : AbstractValidator<StaffPasswordRequest>
{
    public StaffPasswordRequestValidator() => RuleFor(x => x.Password).Strong();
}

public class TransferStaffRequestValidator : AbstractValidator<TransferStaffRequest>
{
    public TransferStaffRequestValidator() => RuleFor(x => x.TargetStoreId).GreaterThan(0).WithMessage("Vui lòng chọn cửa hàng đích.");
}
