using System.Diagnostics;
using System.Text.RegularExpressions;

namespace GroceryStore.Api.Infrastructure;

public partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string Header = "X-Correlation-Id";
    public const string StartKey = "request.started";
    private const string ItemKey = "correlation.id";

    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$")]
    private static partial Regex Valid();

    public static string Get(HttpContext ctx) => ctx.Items.TryGetValue(ItemKey, out var v) ? (string)v! : ctx.TraceIdentifier;

    public async Task InvokeAsync(HttpContext ctx)
    {
        var id = ctx.Request.Headers[Header].FirstOrDefault();
        if (id is null || !Valid().IsMatch(id)) id = Guid.NewGuid().ToString();
        ctx.Items[ItemKey] = id;
        ctx.Items[StartKey] = Stopwatch.GetTimestamp();
        ctx.Response.OnStarting(() =>
        {
            ctx.Response.Headers[Header] = id;
            return Task.CompletedTask;
        });
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
            await next(ctx);
    }
}
