using FluentValidation;
using GroceryStore.Api.Domain;

namespace GroceryStore.Api.Features.Invoices;

public record InvoiceLineRequest(long ProductId, int Quantity, decimal? UnitPrice, string? ScaleBarcode = null);
public record CreateInvoiceRequest(Guid? ClientRequestId, PaymentMethod? PaymentMethod, decimal? CashReceived, string? Note, List<InvoiceLineRequest>? Items);

public record InvoiceItemDto(long Id, long ProductId, string ProductCode, string ProductName, string UnitName, decimal UnitPrice, int Quantity, decimal LineTotal, bool IsScaleItem = false);
public record InvoiceDto(long Id, string InvoiceNo, DateOnly BusinessDate, long SellerId, string SellerName, PaymentMethod PaymentMethod, decimal TotalAmount,
    decimal CashReceived, decimal ChangeAmount, InvoiceStatus Status, string? Note, Guid ClientRequestId, DateTime CreatedAt, List<InvoiceItemDto> Items,
    DateTime? CancelledAt = null, long? CancelledBy = null, string? CancelReason = null, string? CancelledByName = null);

public record InvoiceSummaryDto(long Id, string InvoiceNo, DateOnly BusinessDate, long SellerId, string SellerName, PaymentMethod PaymentMethod, decimal TotalAmount,
    InvoiceStatus Status, DateTime CreatedAt);
public record InvoicePage(List<InvoiceSummaryDto> Items, int Page, int PageSize, int TotalItems, int TotalPages, decimal CompletedTotal, int CompletedCount, int CancelledCount);
public record CancelInvoiceRequest(string? Reason);

public class CancelInvoiceRequestValidator : AbstractValidator<CancelInvoiceRequest>
{
    public CancelInvoiceRequestValidator()
    {
        RuleFor(x => x.Reason).Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Vui lòng nhập lý do hủy.")
            .Must(r => r is null || r.Trim().Length <= 300).WithMessage("Lý do tối đa 300 ký tự.");
    }
}

public record PriceChangeDto(long ProductId, decimal OldPrice, decimal NewPrice);

public class CreateInvoiceRequestValidator : AbstractValidator<CreateInvoiceRequest>
{
    public const int MaxLines = 200;
    private const decimal MaxMoney = 999_999_999_999m;

    public CreateInvoiceRequestValidator()
    {
        RuleFor(x => x.ClientRequestId).Must(g => g is not null && g != Guid.Empty).WithMessage("Thiếu mã yêu cầu (clientRequestId).");
        RuleFor(x => x.PaymentMethod).Must(p => p is not null).WithMessage("Vui lòng chọn phương thức thanh toán.");
        RuleFor(x => x.CashReceived).Must(c => c is null || (c >= 0 && c <= MaxMoney && c == decimal.Truncate(c.Value))).WithMessage("Tiền khách đưa phải là số nguyên từ 0.");
        RuleFor(x => x.Note).Must(n => n is null || n.Trim().Length <= 300).WithMessage("Ghi chú tối đa 300 ký tự.");
        RuleFor(x => x.Items).Must(i => i is { Count: > 0 }).WithMessage("Giỏ hàng trống.")
            .Must(i => i is null || i.Count <= MaxLines).WithMessage($"Hóa đơn tối đa {MaxLines} dòng.");
        RuleForEach(x => x.Items).ChildRules(l =>
        {
            // Dòng hàng cân (Q-16): chỉ cần chuỗi tem; server tự lấy sản phẩm, số lượng và thành tiền.
            l.RuleFor(i => i.ScaleBarcode).Must(b => b is null || (b.Trim().Length == 13 && b.Trim().All(char.IsAsciiDigit))).WithMessage("Tem cân phải gồm 13 chữ số.");
            l.When(i => string.IsNullOrWhiteSpace(i.ScaleBarcode), () =>
            {
                l.RuleFor(i => i.ProductId).GreaterThan(0).WithMessage("Sản phẩm không hợp lệ.");
                l.RuleFor(i => i.Quantity).InclusiveBetween(1, 9999).WithMessage("Số lượng phải từ 1 đến 9999.");
                l.RuleFor(i => i.UnitPrice).Must(p => p is not null && p >= 0 && p <= MaxMoney && p == decimal.Truncate(p.Value)).WithMessage("Đơn giá phải là số nguyên từ 0.");
            });
        });
    }
}
