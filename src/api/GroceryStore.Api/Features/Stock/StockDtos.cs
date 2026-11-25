using FluentValidation;

namespace GroceryStore.Api.Features.Stock;

public record AdjustStockRequest(int? NewQty, string? Reason);
public record StockAdjustmentDto(long MovementId, long ProductId, int QtyBefore, int QtyAfter, int QuantityDelta, string Reason, DateTime CreatedAt);

public record StockMovementDto(long Id, DateTime CreatedAt, long ProductId, string ProductCode, string ProductName, bool ProductDeleted, string MovementType,
    int QuantityDelta, int QtyBefore, int QtyAfter, string? RefType, long? RefId, string? InvoiceNo, string? Reason, long CreatedBy, string CreatedByName);
public record StockMovementPage(List<StockMovementDto> Items, int Page, int PageSize, int TotalItems, int TotalPages);

public class AdjustStockRequestValidator : AbstractValidator<AdjustStockRequest>
{
    public const int MaxQty = 999_999;

    public AdjustStockRequestValidator()
    {
        RuleFor(x => x.NewQty).Must(q => q is not null).WithMessage("Vui lòng nhập tồn mới.")
            .Must(q => q is null or >= 0 and <= MaxQty).WithMessage($"Tồn mới phải là số nguyên từ 0 đến {MaxQty}.");
        RuleFor(x => x.Reason).Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Vui lòng nhập lý do điều chỉnh.")
            .Must(r => r is null || r.Trim().Length <= 300).WithMessage("Lý do tối đa 300 ký tự.");
    }
}
