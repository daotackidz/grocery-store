using FluentValidation;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Products;

public record LabelItem(long ProductId, int Copies);
public record LabelRequest(List<LabelItem>? Items);
public record LabelDto(string QrContent, string Name, decimal SalePrice, string Code);
public record LabelResponse(List<LabelDto> Labels);

public class LabelRequestValidator : AbstractValidator<LabelRequest>
{
    public const int MaxTotal = 2000;

    public LabelRequestValidator()
    {
        RuleFor(x => x.Items).Must(i => i is { Count: > 0 }).WithMessage("Vui lòng chọn ít nhất một sản phẩm.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).GreaterThan(0).WithMessage("Sản phẩm không hợp lệ.");
            item.RuleFor(i => i.Copies).InclusiveBetween(1, 200).WithMessage("Số bản in mỗi sản phẩm từ 1 đến 200.");
        }).When(x => x.Items is not null);
        RuleFor(x => x.Items).Must(i => i is null || i.Sum(x => (long)Math.Clamp(x.Copies, 0, 200)) <= MaxTotal)
            .WithMessage($"Tổng số tem mỗi lần in tối đa {MaxTotal}.");
    }
}

/// <summary>Dữ liệu tem QR (UC-13): nội dung `<store_code>:<code>` kèm tên, giá hiện tại, mã. Ảnh QR do client dựng.</summary>
[ApiController]
[Authorize]
[RequireStore]
[Route("api/labels")]
public class LabelsController(AppDbContext db, ICurrentStore store, AuditContext audit) : ControllerBase
{
    [HttpPost, RequireProductPermission]
    [Audit("catalog.label_print", AuditGroup.Catalog, "In tem")]
    public async Task<IActionResult> Create(LabelRequest r, CancellationToken ct)
    {
        var ids = r.Items!.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(p => p.IsLive && ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var missing = ids.FirstOrDefault(id => !products.ContainsKey(id));
        if (missing != 0)
            throw new NotFoundException(await db.Products.IgnoreQueryFilters(["tenant"]).AnyAsync(p => p.Id == missing, ct));

        var pending = products.Values.Where(p => p.ApprovalStatus == ApprovalStatus.Pending).OrderBy(p => p.Id).ToList();
        if (pending.Count > 0)
            throw new ApiException(422, "PRODUCT_NOT_APPROVED", null,
                new Dictionary<string, string[]>
                {
                    ["productId"] = pending.Select(p => p.Id.ToString()).ToArray(),
                    ["code"] = pending.Select(p => p.Code).ToArray(),
                });

        var blocked = products.Values.Where(p => p.Barcode != null).OrderBy(p => p.Id).ToList();
        if (blocked.Count > 0)
            throw new ApiException(422, "LABEL_HAS_BARCODE", "Sản phẩm đã có mã vạch, không cần in tem",
                new Dictionary<string, string[]>
                {
                    ["productId"] = blocked.Select(p => p.Id.ToString()).ToArray(),
                    ["code"] = blocked.Select(p => p.Code).ToArray(),
                });

        var storeCode = await db.Stores.Where(s => s.Id == store.StoreId).Select(s => s.StoreCode).FirstAsync(ct);
        var labels = new List<LabelDto>();
        foreach (var item in r.Items!)
        {
            var p = products[item.ProductId];
            for (var i = 0; i < item.Copies; i++) labels.Add(new LabelDto($"{storeCode}:{p.Code}", p.Name, p.SalePrice, p.Code));
        }
        audit.Entity("Product", string.Join(',', ids.Take(5)));
        audit.Changes = new() { ["products"] = ids.Count, ["labels"] = labels.Count };
        return Ok(new LabelResponse(labels));
    }
}
