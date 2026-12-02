using System.Net;

namespace GroceryStore.Api.Domain;

public enum UserRole { SuperAdmin, Admin, Staff }
public enum UserStatus { Active, Locked }
public enum ApprovalStatus { Approved, Pending, Rejected } // Approved đứng đầu để khớp default của cột
public enum MovementType { Initial, Sale, SaleCancel, Adjust }
public enum PaymentMethod { Cash, Transfer }
public enum InvoiceStatus { Completed, Cancelled }
public enum AuditSource { Web, App }
public enum AuditResult { Success, Failure }
public enum AuditLevel { Info, Warning, Error }
public enum AuditGroup { Auth, Account, Staff, Store, Catalog, Invoice, Stock, Security, System }

/// <summary>Bảng nghiệp vụ có store_id not null; bị lọc theo cửa hàng của token.</summary>
public interface IStoreOwned { long StoreId { get; set; } }

public interface ISoftDelete
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAt { get; set; }
    long? DeletedBy { get; set; }
}

public abstract class BaseEntity
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Store : BaseEntity
{
    public string StoreCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public string Color { get; set; } = "#D97757";
    public bool ScaleEnabled { get; set; }
    public string ScalePrefix { get; set; } = "20";
    public short ScalePriceUnit { get; set; } = 1;
    public long? CreatedByUserId { get; set; }
}

public class User : BaseEntity
{
    public string Username { get; set; } = "";
    public string? Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public string FullName { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsAdmin { get; private set; }
    public long? StoreId { get; set; }
    public bool CanManageProducts { get; set; }
    public UserStatus Status { get; set; } = UserStatus.Active;
    public bool MustChangePassword { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntil { get; set; }
    public int TokenVersion { get; set; } = 1;
    public long? LastStoreId { get; set; }
    public long? CreatedByUserId { get; set; }
}

public class UserStore : BaseEntity
{
    public long UserId { get; set; }
    public bool IsAdmin { get; set; } = true;
    public long StoreId { get; set; }
    public long? AssignedByUserId { get; set; }
}

public class RefreshToken : BaseEntity
{
    public long UserId { get; set; }
    public long? StoreId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public long? ReplacedById { get; set; }
}

public class PasswordResetToken : BaseEntity
{
    public long UserId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}

public class StaffTransfer : BaseEntity
{
    public long UserId { get; set; }
    public long FromStoreId { get; set; }
    public long ToStoreId { get; set; }
    public long TransferredByUserId { get; set; }
}

public class Category : BaseEntity, IStoreOwned, ISoftDelete
{
    public long StoreId { get; set; }
    public string Name { get; set; } = "";
    public string? Note { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public long? DeletedBy { get; set; }
}

public class Unit : BaseEntity, IStoreOwned, ISoftDelete
{
    public long StoreId { get; set; }
    public string Name { get; set; } = "";
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public long? DeletedBy { get; set; }
}

public class Product : BaseEntity, IStoreOwned, ISoftDelete
{
    public long StoreId { get; set; }
    public string Code { get; set; } = "";
    public string? Barcode { get; set; }
    public string Name { get; set; } = "";
    public long CategoryId { get; set; }
    public long UnitId { get; set; }
    public decimal SalePrice { get; set; }
    public decimal? CostPrice { get; set; }
    public int StockQty { get; set; }
    public bool TrackStock { get; set; } = true;
    public int Version { get; set; } = 1;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public long? DeletedBy { get; set; }
    public long? CreatedBy { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Approved;
    public long? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectReason { get; set; }
    public string? ScaleCode { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string? ImagePath { get; set; }
    public string? ImageThumbPath { get; set; }
    public string? ImageStorage { get; set; }
    public Guid? ClientRequestId { get; set; }
    public DateTime CatalogUpdatedAt { get; private set; }
    public bool IsLive { get; private set; }
}

public class StockMovement : BaseEntity, IStoreOwned
{
    public long StoreId { get; set; }
    public long ProductId { get; set; }
    public MovementType MovementType { get; set; }
    public int QuantityDelta { get; set; }
    public int QtyBefore { get; set; }
    public int QtyAfter { get; set; }
    public string? RefType { get; set; }
    public long? RefId { get; set; }
    public string? Reason { get; set; }
    public long CreatedBy { get; set; }
}

public class Invoice : BaseEntity, IStoreOwned
{
    public long StoreId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public DateOnly BusinessDate { get; set; }
    public long SellerId { get; set; }
    public string SellerName { get; set; } = "";
    public PaymentMethod PaymentMethod { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal CashReceived { get; set; }
    public decimal ChangeAmount { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Completed;
    public string? Note { get; set; }
    public Guid ClientRequestId { get; set; }
    public DateTime? CancelledAt { get; set; }
    public long? CancelledBy { get; set; }
    public string? CancelReason { get; set; }
}

public class InvoiceItem : BaseEntity, IStoreOwned
{
    public long StoreId { get; set; }
    public long InvoiceId { get; set; }
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string UnitName { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public bool IsScaleItem { get; set; }
}

public class StoreCounter : BaseEntity, IStoreOwned
{
    public long StoreId { get; set; }
    public string CounterKey { get; set; } = "";
    public int LastValue { get; set; }
}

/// <summary>Bảng partition tạo bằng SQL thô trong migration; EF chỉ dùng để đọc.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? UserId { get; set; }
    public string? Username { get; set; }
    public string? UserRole { get; set; }
    public long? StoreId { get; set; }
    public AuditSource Source { get; set; }
    public IPAddress? Ip { get; set; }
    public string? UserAgent { get; set; }
    public string Action { get; set; } = "";
    public AuditGroup ActionGroup { get; set; }
    public string ActionText { get; set; } = "";
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public AuditResult Result { get; set; }
    public AuditLevel Level { get; set; }
    public short? HttpStatus { get; set; }
    public string? ErrorCode { get; set; }
    public string? Message { get; set; }
    public string? Changes { get; set; }
    public string CorrelationId { get; set; } = "";
    public string? HttpMethod { get; set; }
    public string? Path { get; set; }
    public int? DurationMs { get; set; }
}
