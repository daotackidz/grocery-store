using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Data;

/// <summary>Tự migrate (và nạp dữ liệu dev) khi bật cấu hình Database:Migrate / Seed:Dev. Mặc định tắt.</summary>
public class DatabaseInitializer(IServiceProvider services, IConfiguration config) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!config.GetValue<bool>("Database:Migrate")) return;
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        if (config.GetValue<bool>("Seed:Dev")) await DevSeeder.SeedAsync(db, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
