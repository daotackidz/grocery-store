namespace GroceryStore.Api.Infrastructure;

/// <summary>Bắt buộc X-Client: Web|App cho mọi đường dẫn /api (docs/04 mục 1).</summary>
public class ClientHeaderMiddleware(RequestDelegate next)
{
    public const string ItemKey = "client.source";

    public async Task InvokeAsync(HttpContext ctx)
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            var v = ctx.Request.Headers["X-Client"].FirstOrDefault();
            if (v is not ("Web" or "App"))
            {
                await ProblemWriter.WriteAsync(ctx, "INVALID_CLIENT");
                return;
            }
            ctx.Items[ItemKey] = v;
        }
        await next(ctx);
    }
}
