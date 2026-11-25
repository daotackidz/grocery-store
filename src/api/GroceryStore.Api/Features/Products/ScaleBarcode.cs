using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;

namespace GroceryStore.Api.Features.Products;

/// <summary>Giải mã tem cân EAN-13 theo BR-53: tiền tố 2 số, mã hàng 5 số, giá trị 5 số, số kiểm tra.</summary>
public static class ScaleBarcode
{
    public static bool IsCandidate(string text, Store store) =>
        store.ScaleEnabled && text.Length == 13 && text.All(char.IsAsciiDigit) && text.StartsWith(store.ScalePrefix.Trim(), StringComparison.Ordinal);

    public static bool CheckDigitOk(string text)
    {
        var sum = 0;
        for (var i = 0; i < 12; i++) sum += (text[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return (10 - sum % 10) % 10 == text[12] - '0';
    }

    /// <summary>Trả mã hàng cân và thành tiền; ném lỗi riêng cho số kiểm tra sai và giá 0.</summary>
    public static (string Plu, decimal Amount) Decode(string text, Store store)
    {
        if (!CheckDigitOk(text)) throw new ApiException(422, "SCALE_INVALID");
        var amount = int.Parse(text.AsSpan(7, 5)) * (decimal)store.ScalePriceUnit;
        if (amount == 0) throw new ApiException(422, "SCALE_ZERO_PRICE");
        return (text.Substring(2, 5), amount);
    }
}
