using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Infrastructure;

/// <summary>Kết quả lỗi theo định dạng ProblemDetails của docs/04.</summary>
public class ProblemResult(string code, string? detail = null, IDictionary<string, string[]>? errors = null) : IActionResult
{
    public Task ExecuteResultAsync(ActionContext context) => ProblemWriter.WriteAsync(context.HttpContext, code, detail, errors);
}

/// <summary>Chạy mọi IValidator tương ứng với tham số action; sai thì 422 VALIDATION_FAILED.</summary>
public class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, string[]>();
        foreach (var arg in context.ActionArguments.Values.Where(a => a is not null))
        {
            var validatorType = typeof(IValidator<>).MakeGenericType(arg!.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator) continue;
            var result = await validator.ValidateAsync(new ValidationContext<object>(arg));
            foreach (var group in result.Errors.GroupBy(e => CamelCase(e.PropertyName)))
                errors[group.Key] = group.Select(e => e.ErrorMessage).Distinct().ToArray();
        }
        if (errors.Count > 0)
        {
            context.Result = new ProblemResult("VALIDATION_FAILED", null, errors);
            return;
        }
        await next();
    }

    private static string CamelCase(string path) =>
        string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}

/// <summary>Endpoint nghiệp vụ cần cửa hàng đang chọn; chưa chọn thì 403 STORE_NOT_SELECTED.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireStoreAttribute : Attribute, IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.RequestServices.GetRequiredService<ICurrentStore>().StoreId is null)
            throw new ApiException(403, "STORE_NOT_SELECTED");
        return next();
    }
}

/// <summary>Ghi sản phẩm/danh mục/đơn vị: Admin/SuperAdmin hoặc Staff có cờ can_manage_products bật (cờ đọc từ DB vì token không mang cờ).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireProductPermissionAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        var user = services.GetRequiredService<ICurrentUser>();
        if (user.Role == "Staff")
        {
            var db = services.GetRequiredService<GroceryStore.Api.Data.AppDbContext>();
            var allowed = await db.Users.AsNoTracking().Where(u => u.Id == user.UserId).Select(u => u.CanManageProducts).FirstOrDefaultAsync();
            if (!allowed) throw ApiException.Forbidden();
        }
        await next();
    }
}
