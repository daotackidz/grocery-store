using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Data;

public partial class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentStore currentStore) : DbContext(options)
{
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserStore> UserStores => Set<UserStore>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<StaffTransfer> StaffTransfers => Set<StaffTransfer>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<StoreCounter> StoreCounters => Set<StoreCounter>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <summary>Bỏ qua kiểm tra cửa hàng khi ghi: chỉ cho seeder/tác vụ hệ thống không có token.</summary>
    public bool AllowAnyStore { get; set; }

    // Không có cửa hàng thì dùng -1: không khớp dòng nào (id bắt đầu từ 1).
    private long CurrentStoreId => currentStore.StoreId ?? -1;

    protected override void OnModelCreating(ModelBuilder mb)
    {
        ConfigureModel(mb);

        Tenant<Category>(mb);
        Tenant<Unit>(mb);
        Tenant<Product>(mb);
        Tenant<StockMovement>(mb);
        Tenant<Invoice>(mb);
        Tenant<InvoiceItem>(mb);
        Tenant<StoreCounter>(mb);
        SoftDelete<Category>(mb);
        SoftDelete<Unit>(mb);
        SoftDelete<Product>(mb);
    }

    private void Tenant<T>(ModelBuilder mb) where T : class, IStoreOwned =>
        mb.Entity<T>().HasQueryFilter("tenant", e => e.StoreId == CurrentStoreId);

    private static void SoftDelete<T>(ModelBuilder mb) where T : class, ISoftDelete =>
        mb.Entity<T>().HasQueryFilter("soft_delete", e => !e.IsDeleted);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BeforeSave();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BeforeSave();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void BeforeSave()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Modified && entry.Entity is BaseEntity b) b.UpdatedAt = now;
            if (AllowAnyStore || entry.Entity is not IStoreOwned owned || entry.State is EntityState.Unchanged or EntityState.Detached)
                continue;

            var store = currentStore.StoreId ?? throw new ApiException(403, "STORE_NOT_SELECTED");
            if (entry.State == EntityState.Added && owned.StoreId == 0) owned.StoreId = store;
            var original = entry.State == EntityState.Added ? owned.StoreId : (long)entry.OriginalValues[nameof(IStoreOwned.StoreId)]!;
            if (owned.StoreId != store || original != store) throw new ApiException(403, "CROSS_STORE_ACCESS");
        }
    }
}
