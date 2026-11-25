using FluentValidation;
using GroceryStore.Api.Domain;

namespace GroceryStore.Api.Features.Catalog;

public record CategoryRequest(string? Name, string? Note);
public record UnitRequest(string? Name);
public record CategoryDto(long Id, string Name, string? Note, int ProductCount)
{
    public static CategoryDto From(Category c, int count) => new(c.Id, c.Name, c.Note, count);
}
public record UnitDto(long Id, string Name, int ProductCount)
{
    public static UnitDto From(Unit u, int count) => new(u.Id, u.Name, count);
}
public record ItemsResponse<T>(List<T> Items);

public class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Tên danh mục không được để trống.")
            .Must(n => n is null || n.Trim().Length <= 100).WithMessage("Tên danh mục tối đa 100 ký tự.");
        RuleFor(x => x.Note).MaximumLength(300).WithMessage("Ghi chú tối đa 300 ký tự.");
    }
}

public class UnitRequestValidator : AbstractValidator<UnitRequest>
{
    public UnitRequestValidator() => RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Tên đơn vị tính không được để trống.")
        .Must(n => n is null || n.Trim().Length <= 30).WithMessage("Tên đơn vị tính tối đa 30 ký tự.");
}
