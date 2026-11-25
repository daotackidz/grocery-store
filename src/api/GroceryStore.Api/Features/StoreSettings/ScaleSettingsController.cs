using FluentValidation;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.StoreSettings;

public record ScaleSettingsDto(bool ScaleEnabled, string ScalePrefix, int ScalePriceUnit);
public record UpdateScaleSettingsRequest(bool? ScaleEnabled, string? ScalePrefix, int? ScalePriceUnit);

public class UpdateScaleSettingsRequestValidator : AbstractValidator<UpdateScaleSettingsRequest>
{
    public UpdateScaleSettingsRequestValidator()
    {
        RuleFor(x => x.ScaleEnabled).Must(v => v is not null).WithMessage("Vui lòng chọn bật hoặc tắt mã cân.");
        RuleFor(x => x.ScalePrefix).Must(p => p is not null && System.Text.RegularExpressions.Regex.IsMatch(p, "^2[0-9]$")).WithMessage("Tiền tố phải từ 20 đến 29.");
        RuleFor(x => x.ScalePriceUnit).Must(u => u is 1 or 10 or 100).WithMessage("Đơn vị giá phải là 1, 10 hoặc 100.");
    }
}

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[RequireStore]
[Route("api/stores/current/scale-settings")]
public class ScaleSettingsController(AppDbContext db, ICurrentStore store, AuditContext audit) : ControllerBase
{
    [HttpGet]
    [Audit("store.scale_view", AuditGroup.Store, "Xem cấu hình cân", OnSuccess = false)]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(Map(await db.Stores.AsNoTracking().FirstAsync(s => s.Id == store.StoreId, ct)));

    [HttpPut]
    [Audit("store.scale_config", AuditGroup.Store, "Đổi cấu hình mã cân")]
    public async Task<IActionResult> Update(UpdateScaleSettingsRequest r, CancellationToken ct)
    {
        var s = await db.Stores.FirstAsync(x => x.Id == store.StoreId, ct);
        audit.Entity("Store", s.Id);
        audit.Diff("scale_enabled", s.ScaleEnabled, r.ScaleEnabled!.Value);
        audit.Diff("scale_prefix", s.ScalePrefix.Trim(), r.ScalePrefix);
        audit.Diff("scale_price_unit", (int)s.ScalePriceUnit, r.ScalePriceUnit!.Value);
        s.ScaleEnabled = r.ScaleEnabled.Value;
        s.ScalePrefix = r.ScalePrefix!;
        s.ScalePriceUnit = (short)r.ScalePriceUnit.Value;
        await db.SaveChangesAsync(ct);
        return Ok(Map(s));
    }

    private static ScaleSettingsDto Map(Store s) => new(s.ScaleEnabled, s.ScalePrefix.Trim(), s.ScalePriceUnit);
}
