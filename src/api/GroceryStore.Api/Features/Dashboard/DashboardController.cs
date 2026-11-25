using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Dashboard;

public record DashboardDto(DateOnly BusinessDate, int InvoiceCount, decimal Revenue, int LowStockCount, int PendingCount);

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[RequireStore]
[Route("api/dashboard")]
public class DashboardController(AppDbContext db) : ControllerBase
{
    private const int LowStockThreshold = 5; // CH-16

    [HttpGet]
    [Audit("dashboard.view", AuditGroup.Invoice, "Xem tổng quan", OnSuccess = false)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var today = (await db.Database.SqlQuery<DateOnly>($"select (now() at time zone 'Asia/Ho_Chi_Minh')::date as \"Value\"").ToListAsync(ct)).Single();
        var todays = db.Invoices.AsNoTracking().Where(i => i.BusinessDate == today);
        var invoiceCount = await todays.CountAsync(ct);
        var revenue = await todays.Where(i => i.Status == InvoiceStatus.Completed).SumAsync(i => (decimal?)i.TotalAmount, ct) ?? 0;
        var low = await db.Products.AsNoTracking().CountAsync(p => p.IsLive && p.TrackStock && p.StockQty <= LowStockThreshold, ct);
        var pending = await db.Products.AsNoTracking().CountAsync(p => p.ApprovalStatus == ApprovalStatus.Pending, ct);
        return Ok(new DashboardDto(today, invoiceCount, revenue, low, pending));
    }
}
