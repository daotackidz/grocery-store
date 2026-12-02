using GroceryStore.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace GroceryStore.Api.Data;

// Cấu hình model theo docs/02-thiet-ke-db.md. Chỉ mục dạng hàm (lower(...), trigram), trigger, partition nằm trong SQL thô của migration.
public partial class AppDbContext
{
    private const string Money = "numeric(18,2)";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention)); // chỉ giữ chỉ mục đã thiết kế ở docs/02

    private static void ConfigureModel(ModelBuilder mb)
    {
        mb.Entity<Store>(e =>
        {
            e.Property(x => x.StoreCode).HasMaxLength(10);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);
            e.Property(x => x.Color).HasMaxLength(7).HasDefaultValue("#D97757");
            e.Property(x => x.ScaleEnabled).HasDefaultValue(false);
            e.Property(x => x.ScalePrefix).HasColumnType("char(2)").HasDefaultValue("20");
            e.Property(x => x.ScalePriceUnit).HasDefaultValue((short)1).HasSentinel((short)0);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_stores_store_code", "store_code ~ '^[A-Z0-9]{2,10}$'");
                t.HasCheckConstraint("ck_stores_color", "color ~ '^#[0-9A-Fa-f]{6}$'");
                t.HasCheckConstraint("ck_stores_scale_prefix", "scale_prefix ~ '^2[0-9]$'");
                t.HasCheckConstraint("ck_stores_scale_price_unit", "scale_price_unit in (1,10,100)");
            });
        });

        mb.Entity<User>(e =>
        {
            e.Property(x => x.Username).HasMaxLength(50);
            e.Property(x => x.Email).HasMaxLength(255);
            e.Property(x => x.PasswordHash).HasMaxLength(255);
            e.Property(x => x.FullName).HasMaxLength(100);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.IsAdmin).HasComputedColumnSql("role <> 'Staff'", stored: true).ValueGeneratedOnAdd();
            e.Property(x => x.CanManageProducts).HasDefaultValue(false);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10).HasDefaultValue(UserStatus.Active);
            e.Property(x => x.MustChangePassword).HasDefaultValue(true).HasSentinel(true);
            e.Property(x => x.FailedLoginCount).HasDefaultValue(0);
            e.Property(x => x.TokenVersion).HasDefaultValue(1);
            e.HasAlternateKey(x => new { x.Id, x.IsAdmin }).HasName("uq_users_id_is_admin");
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.LastStoreId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId);
            e.HasIndex(x => x.StoreId).HasDatabaseName("ix_users_store").HasFilter("store_id is not null");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_users_role", "role in ('SuperAdmin','Admin','Staff')");
                t.HasCheckConstraint("ck_users_status", "status in ('Active','Locked')");
                t.HasCheckConstraint("ck_users_staff_store", "(role = 'Staff' and store_id is not null) or (role <> 'Staff' and store_id is null)");
                t.HasCheckConstraint("ck_users_admin_email", "role = 'Staff' or email is not null");
                t.HasCheckConstraint("ck_users_flag_staff", "role = 'Staff' or can_manage_products = false");
            });
        });

        mb.Entity<UserStore>(e =>
        {
            e.Property(x => x.IsAdmin).HasDefaultValue(true).HasSentinel(true);
            e.HasOne<User>().WithMany().HasForeignKey(x => new { x.UserId, x.IsAdmin }).HasPrincipalKey(u => new { u.Id, u.IsAdmin });
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedByUserId);
            e.HasIndex(x => new { x.UserId, x.StoreId }).HasDatabaseName("uq_user_stores_user_store").IsUnique();
            e.HasIndex(x => x.StoreId).HasDatabaseName("ix_user_stores_store");
            e.ToTable(t => t.HasCheckConstraint("ck_user_stores_is_admin", "is_admin"));
        });

        mb.Entity<RefreshToken>(e =>
        {
            e.Property(x => x.TokenHash).HasColumnType("char(64)");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<RefreshToken>().WithMany().HasForeignKey(x => x.ReplacedById);
            e.HasIndex(x => x.TokenHash).HasDatabaseName("uq_refresh_tokens_hash").IsUnique();
            e.HasIndex(x => x.UserId).HasDatabaseName("ix_refresh_tokens_user").HasFilter("revoked_at is null");
        });

        mb.Entity<PasswordResetToken>(e =>
        {
            e.Property(x => x.TokenHash).HasColumnType("char(64)");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasIndex(x => x.TokenHash).HasDatabaseName("uq_password_reset_tokens_hash").IsUnique();
            e.HasIndex(x => x.UserId).HasDatabaseName("ix_password_reset_tokens_user");
        });

        mb.Entity<StaffTransfer>(e =>
        {
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.FromStoreId);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.ToStoreId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.TransferredByUserId);
            e.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("ix_staff_transfers_user_time").IsDescending(false, true);
            e.ToTable(t => t.HasCheckConstraint("ck_staff_transfers_stores", "from_store_id <> to_store_id"));
        });

        mb.Entity<Category>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.DeletedBy);
            e.HasAlternateKey(x => new { x.StoreId, x.Id }).HasName("uq_categories_store_id_id");
            e.ToTable(t => t.HasCheckConstraint("ck_categories_deleted", "is_deleted = (deleted_at is not null)"));
        });

        mb.Entity<Unit>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(30);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.DeletedBy);
            e.HasAlternateKey(x => new { x.StoreId, x.Id }).HasName("uq_units_store_id_id");
            e.ToTable(t => t.HasCheckConstraint("ck_units_deleted", "is_deleted = (deleted_at is not null)"));
        });

        mb.Entity<Product>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(8);
            e.Property(x => x.Barcode).HasMaxLength(14);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.SalePrice).HasColumnType(Money);
            e.Property(x => x.CostPrice).HasColumnType(Money);
            e.Property(x => x.StockQty).HasDefaultValue(0);
            e.Property(x => x.TrackStock).HasDefaultValue(true).HasSentinel(true);
            e.Property(x => x.Version).HasDefaultValue(1).IsConcurrencyToken();
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<Category>().WithMany().HasForeignKey(x => new { x.StoreId, x.CategoryId }).HasPrincipalKey(c => new { c.StoreId, c.Id });
            e.HasOne<Unit>().WithMany().HasForeignKey(x => new { x.StoreId, x.UnitId }).HasPrincipalKey(u => new { u.StoreId, u.Id });
            e.HasOne<User>().WithMany().HasForeignKey(x => x.DeletedBy);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedBy);
            e.Property(x => x.ApprovalStatus).HasConversion<string>().HasMaxLength(10).HasDefaultValue(ApprovalStatus.Approved);
            e.Property(x => x.RejectReason).HasMaxLength(300);
            e.Property(x => x.ScaleCode).HasMaxLength(5);
            e.Property(x => x.ImagePath).HasMaxLength(300);
            e.Property(x => x.ImageThumbPath).HasMaxLength(300);
            e.Property(x => x.ImageStorage).HasMaxLength(10);
            e.Property(x => x.CatalogUpdatedAt).HasDefaultValueSql("clock_timestamp()").ValueGeneratedOnAddOrUpdate();
            e.Property(x => x.IsLive).HasComputedColumnSql("not is_deleted and approval_status <> 'Rejected'", stored: true).ValueGeneratedOnAddOrUpdate();
            e.HasAlternateKey(x => new { x.StoreId, x.Id }).HasName("uq_products_store_id_id");
            e.HasIndex(x => new { x.StoreId, x.ScaleCode }).HasDatabaseName("uq_products_store_scale").IsUnique().HasFilter("scale_code is not null and is_live");
            e.HasIndex(x => new { x.StoreId, x.ClientRequestId }).HasDatabaseName("uq_products_store_request").IsUnique().HasFilter("client_request_id is not null");
            e.HasIndex(x => new { x.StoreId, x.CatalogUpdatedAt, x.Id }).HasDatabaseName("ix_products_sync");
            e.HasIndex(x => new { x.StoreId, x.CreatedAt }).HasDatabaseName("ix_products_pending").HasFilter("approval_status = 'Pending' and not is_deleted");
            e.HasIndex(x => new { x.StoreId, x.CreatedBy, x.CreatedAt }).HasDatabaseName("ix_products_creator").IsDescending(false, false, true).HasFilter("created_by is not null");
            e.HasIndex(x => new { x.StoreId, x.Code }).HasDatabaseName("uq_products_store_code").IsUnique().HasFilter("is_live");
            e.HasIndex(x => new { x.StoreId, x.Barcode }).HasDatabaseName("uq_products_store_barcode").IsUnique().HasFilter("barcode is not null and is_live");
            e.HasIndex(x => new { x.StoreId, x.CategoryId, x.Name }).HasDatabaseName("ix_products_list").HasFilter("is_live");
            e.HasIndex(x => new { x.StoreId, x.StockQty }).HasDatabaseName("ix_products_low_stock").HasFilter("is_live and track_stock");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_products_code", "code ~ '^SP[0-9]{6}$'");
                t.HasCheckConstraint("ck_products_barcode", "barcode ~ '^[A-Za-z0-9]{6,14}$'");
                t.HasCheckConstraint("ck_products_sale_price", "sale_price >= 0 and sale_price = trunc(sale_price)");
                t.HasCheckConstraint("ck_products_cost_price", "cost_price >= 0 and cost_price = trunc(cost_price)");
                t.HasCheckConstraint("ck_products_deleted", "is_deleted = (deleted_at is not null)");
                t.HasCheckConstraint("ck_products_approval_status", "approval_status in ('Pending','Approved','Rejected')");
                t.HasCheckConstraint("ck_products_scale_code", "scale_code ~ '^[0-9]{5}$'");
                t.HasCheckConstraint("ck_products_approval",
                    "(approval_status = 'Pending' and reviewed_by is null and reviewed_at is null and reject_reason is null)" +
                    " or (approval_status = 'Approved' and reject_reason is null and (reviewed_by is null) = (reviewed_at is null))" +
                    " or (approval_status = 'Rejected' and reviewed_by is not null and reviewed_at is not null and btrim(reject_reason) <> '')");
                t.HasCheckConstraint("ck_products_scale_nostock", "scale_code is null or not track_stock");
                t.HasCheckConstraint("ck_products_image", "(image_path is null) = (image_thumb_path is null)");
                t.HasCheckConstraint("ck_products_expiry_range", "expiry_date is null or expiry_date between date '2000-01-01' and date '2099-12-31'");
                t.HasCheckConstraint("ck_products_image_storage", "(image_storage in ('Disk','Azure') and image_path is not null) or (image_storage is null and image_path is null)");
            });
        });

        mb.Entity<StockMovement>(e =>
        {
            e.Property(x => x.MovementType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.RefType).HasMaxLength(20);
            e.Property(x => x.Reason).HasMaxLength(300);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.StoreId, x.ProductId }).HasPrincipalKey(p => new { p.StoreId, p.Id });
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy);
            e.HasIndex(x => new { x.StoreId, x.RefId, x.ProductId, x.MovementType }).HasDatabaseName("uq_sm_sale_once").IsUnique().HasFilter("ref_type = 'Invoice'");
            e.HasIndex(x => new { x.StoreId, x.ProductId, x.CreatedAt, x.Id }).HasDatabaseName("ix_sm_product").IsDescending(false, false, true, true);
            e.HasIndex(x => new { x.StoreId, x.CreatedAt, x.Id }).HasDatabaseName("ix_sm_time").IsDescending(false, true, true);
            e.HasIndex(x => new { x.StoreId, x.MovementType, x.CreatedAt }).HasDatabaseName("ix_sm_type").IsDescending(false, false, true);
            e.HasIndex(x => new { x.StoreId, x.CreatedBy, x.CreatedAt }).HasDatabaseName("ix_sm_user").IsDescending(false, false, true);
            e.HasIndex(x => new { x.StoreId, x.RefType, x.RefId }).HasDatabaseName("ix_sm_ref");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_sm_type", "movement_type in ('Initial','Sale','SaleCancel','Adjust')");
                t.HasCheckConstraint("ck_sm_delta", "quantity_delta <> 0");
                t.HasCheckConstraint("ck_sm_after", "qty_after = qty_before + quantity_delta");
                t.HasCheckConstraint("ck_sm_ref", "(ref_type is null) = (ref_id is null)");
                t.HasCheckConstraint("ck_sm_reason", "movement_type <> 'Adjust' or btrim(reason) <> ''");
            });
        });

        mb.Entity<Invoice>(e =>
        {
            e.Property(x => x.InvoiceNo).HasMaxLength(20);
            e.Property(x => x.SellerName).HasMaxLength(100);
            e.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.TotalAmount).HasColumnType(Money);
            e.Property(x => x.CashReceived).HasColumnType(Money);
            e.Property(x => x.ChangeAmount).HasColumnType(Money);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10).HasDefaultValue(InvoiceStatus.Completed);
            e.Property(x => x.Note).HasMaxLength(300);
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.SellerId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CancelledBy);
            e.HasAlternateKey(x => new { x.StoreId, x.Id }).HasName("uq_invoices_store_id_id");
            e.HasIndex(x => new { x.StoreId, x.InvoiceNo }).HasDatabaseName("uq_invoices_store_no").IsUnique();
            e.HasIndex(x => new { x.StoreId, x.ClientRequestId }).HasDatabaseName("uq_invoices_store_request").IsUnique();
            e.HasIndex(x => new { x.StoreId, x.BusinessDate }).HasDatabaseName("ix_invoices_revenue").IncludeProperties(x => x.TotalAmount).HasFilter("status = 'Completed'");
            e.HasIndex(x => new { x.StoreId, x.BusinessDate, x.Id }).HasDatabaseName("ix_invoices_list").IsDescending(false, true, true);
            e.HasIndex(x => new { x.StoreId, x.SellerId, x.CreatedAt }).HasDatabaseName("ix_invoices_seller").IsDescending(false, false, true);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_invoices_no", "invoice_no ~ '^HD[0-9]{8}-[0-9]{4,}$'");
                t.HasCheckConstraint("ck_invoices_method", "payment_method in ('Cash','Transfer')");
                t.HasCheckConstraint("ck_invoices_status", "status in ('Completed','Cancelled')");
                t.HasCheckConstraint("ck_invoices_total", "total_amount >= 0 and total_amount = trunc(total_amount)");
                t.HasCheckConstraint("ck_invoices_payment",
                    "(payment_method = 'Cash' and cash_received >= total_amount and change_amount = cash_received - total_amount) or (payment_method = 'Transfer' and cash_received = total_amount and change_amount = 0)");
                t.HasCheckConstraint("ck_invoices_cancel",
                    "(status = 'Cancelled') = (cancelled_at is not null and cancelled_by is not null and btrim(cancel_reason) <> '')");
            });
        });

        mb.Entity<InvoiceItem>(e =>
        {
            e.Property(x => x.ProductCode).HasMaxLength(8);
            e.Property(x => x.ProductName).HasMaxLength(200);
            e.Property(x => x.UnitName).HasMaxLength(30);
            e.Property(x => x.UnitPrice).HasColumnType(Money);
            e.Property(x => x.LineTotal).HasColumnType(Money);
            e.Property(x => x.IsScaleItem).HasDefaultValue(false);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasOne<Invoice>().WithMany().HasForeignKey(x => new { x.StoreId, x.InvoiceId }).HasPrincipalKey(i => new { i.StoreId, i.Id });
            e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.StoreId, x.ProductId }).HasPrincipalKey(p => new { p.StoreId, p.Id });
            e.HasIndex(x => new { x.StoreId, x.InvoiceId }).HasDatabaseName("ix_invoice_items_invoice");
            e.HasIndex(x => new { x.StoreId, x.ProductId }).HasDatabaseName("ix_invoice_items_product");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_invoice_items_price", "unit_price >= 0 and unit_price = trunc(unit_price)");
                t.HasCheckConstraint("ck_invoice_items_qty", "quantity between 1 and 9999");
                t.HasCheckConstraint("ck_invoice_items_total", "line_total = quantity * unit_price");
                t.HasCheckConstraint("ck_ii_scale_qty", "not is_scale_item or quantity = 1");
            });
        });

        mb.Entity<StoreCounter>(e =>
        {
            e.Property(x => x.CounterKey).HasMaxLength(30);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId);
            e.HasIndex(x => new { x.StoreId, x.CounterKey }).HasDatabaseName("uq_store_counters_key").IsUnique();
            e.ToTable(t => t.HasCheckConstraint("ck_store_counters_value", "last_value >= 0"));
        });

        mb.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs", t => t.ExcludeFromMigrations());
            e.HasKey(x => new { x.Id, x.CreatedAt });
            e.Property(x => x.Source).HasConversion<string>();
            e.Property(x => x.ActionGroup).HasConversion<string>();
            e.Property(x => x.Result).HasConversion<string>();
            e.Property(x => x.Level).HasConversion<string>();
            e.Property(x => x.Ip).HasColumnType("inet");
            e.Property(x => x.Changes).HasColumnType("jsonb");
        });

        foreach (var type in mb.Model.GetEntityTypes().Where(t => typeof(BaseEntity).IsAssignableFrom(t.ClrType)))
        {
            var entity = mb.Entity(type.ClrType);
            entity.Property(nameof(BaseEntity.Id)).UseIdentityAlwaysColumn();
            entity.Property(nameof(BaseEntity.CreatedAt)).HasDefaultValueSql("now()");
            entity.Property(nameof(BaseEntity.UpdatedAt)).HasDefaultValueSql("now()");
            if (typeof(ISoftDelete).IsAssignableFrom(type.ClrType)) entity.Property(nameof(ISoftDelete.IsDeleted)).HasDefaultValue(false);
        }


        foreach (var fk in mb.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

