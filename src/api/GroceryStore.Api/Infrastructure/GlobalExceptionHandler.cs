using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GroceryStore.Api.Infrastructure;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        switch (ex)
        {
            case OperationCanceledException when ctx.RequestAborted.IsCancellationRequested:
                ctx.Response.StatusCode = 499;
                return true;
            case NotFoundException { CrossStore: true }:
                ctx.Items[AuditKeys.ErrorCode] = "CROSS_STORE_ACCESS";
                await ProblemWriter.WriteAsync(ctx, 404, "NOT_FOUND");
                return true;
            case ApiException api:
                await ProblemWriter.WriteAsync(ctx, api.Status, api.Code, api.Message, api.Errors, api.Details);
                return true;
            case BadHttpRequestException:
                await ProblemWriter.WriteAsync(ctx, "BAD_REQUEST");
                return true;
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }:
                await ProblemWriter.WriteAsync(ctx, "CONFLICT");
                return true;
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } }:
                await ProblemWriter.WriteAsync(ctx, "CONFLICT", "Dữ liệu tham chiếu không hợp lệ.");
                return true;
            default:
                logger.LogError(ex, "Lỗi không lường trước tại {Path}", ctx.Request.Path);
                ctx.Items[AuditKeys.Exception] = ex.GetType().Name;
                await ProblemWriter.WriteAsync(ctx, "INTERNAL");
                return true;
        }
    }
}
