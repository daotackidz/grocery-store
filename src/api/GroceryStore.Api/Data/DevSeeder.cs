using GroceryStore.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Data;

/// <summary>Dữ liệu dev theo docs/02 mục 7 (mật khẩu Pass@1234). Chỉ chạy khi chưa có tài khoản nào.</summary>
public static class DevSeeder
{
    public const string Password = "Pass@1234";

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        db.AllowAnyStore = true;
        if (await db.Users.AnyAsync(ct)) return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var a = new Store { StoreCode = "TH01", Name = "Tạp hóa A", Color = "#D97757" };
        var b = new Store { StoreCode = "TH02", Name = "Tạp hóa B", Color = "#6A9BCC" };
        db.Stores.AddRange(a, b);
        await db.SaveChangesAsync(ct);

        var hasher = new PasswordHasher<User>();
        User NewUser(string username, string? email, string fullName, UserRole role, long? storeId = null, bool canManage = false)
        {
            var u = new User
            {
                Username = username, Email = email, FullName = fullName, Role = role, StoreId = storeId,
                CanManageProducts = canManage, MustChangePassword = false,
            };
            u.PasswordHash = hasher.HashPassword(u, Password);
            return u;
        }
        var root = NewUser("root", "root@example.test", "Super Admin", UserRole.SuperAdmin);
        var admin = NewUser("admin", "admin@example.test", "Admin Chung", UserRole.Admin);
        var admin2 = NewUser("admin2", "admin2@example.test", "Admin A", UserRole.Admin);
        var nv2 = NewUser("nv2", null, "Nhân viên 2", UserRole.Staff, a.Id, true);
        db.Users.AddRange(root, admin, admin2,
            NewUser("nv1", null, "Nhân viên 1", UserRole.Staff, a.Id), nv2,
            NewUser("nvb1", null, "Nhân viên B", UserRole.Staff, b.Id));
        await db.SaveChangesAsync(ct);

        db.UserStores.AddRange(
            new UserStore { UserId = root.Id, StoreId = a.Id }, new UserStore { UserId = root.Id, StoreId = b.Id },
            new UserStore { UserId = admin.Id, StoreId = a.Id }, new UserStore { UserId = admin.Id, StoreId = b.Id },
            new UserStore { UserId = admin2.Id, StoreId = a.Id });

        var catA = new[] { "Đồ uống", "Bánh kẹo", "Gia vị" }.Select(n => new Category { StoreId = a.Id, Name = n }).ToList();
        var catB = new Category { StoreId = b.Id, Name = "Đồ uống" };
        db.Categories.AddRange(catA);
        db.Categories.Add(catB);
        var units = new[] { a, b }.SelectMany(s => new[] { "Chai", "Gói", "Lon", "Kg" }.Select(n => new Unit { StoreId = s.Id, Name = n })).ToList();
        db.Units.AddRange(units);
        await db.SaveChangesAsync(ct);

        long UnitId(Store s, string name) => units.First(u => u.StoreId == s.Id && u.Name == name).Id;
        var products = new List<Product>
        {
            Prod(a, "SP000001", "Nước suối 500ml", catA[0].Id, UnitId(a, "Chai"), 5000, 3500, 100, null),
            Prod(a, "SP000002", "Mì gói", catA[1].Id, UnitId(a, "Gói"), 4500, 3500, 200, "8934563138164"),
            Prod(a, "SP000003", "Nước ngọt lon", catA[0].Id, UnitId(a, "Lon"), 12000, 9000, 50, null),
        };
        for (var g = 4; g <= 20; g++)
            products.Add(Prod(a, $"SP{g:D6}", $"Sản phẩm mẫu {g}", catA[g % 3].Id, UnitId(a, "Gói"), 1000 * g, 700 * g, 10 * g, null));
        products.Add(Prod(b, "SP000001", "Mì gói", catB.Id, UnitId(b, "Gói"), 5000, null, 50, "8934563138164"));

        // Vòng 8 (01 mục 7): A bật mã cân; SP000004 hàng cân, SP000005 chờ duyệt, SP000006 bị từ chối.
        a.ScaleEnabled = true;
        var heo = products.First(p => p.StoreId == a.Id && p.Code == "SP000004");
        heo.Name = "Thịt heo"; heo.UnitId = UnitId(a, "Kg"); heo.CategoryId = catA[2].Id;
        heo.SalePrice = 130000; heo.CostPrice = 100000; heo.StockQty = 0; heo.TrackStock = false; heo.ScaleCode = "00123";
        var banhQuy = products.First(p => p.StoreId == a.Id && p.Code == "SP000005");
        banhQuy.Name = "Bánh quy"; banhQuy.CreatedBy = nv2.Id; banhQuy.ApprovalStatus = ApprovalStatus.Pending;
        var rejected = products.First(p => p.StoreId == a.Id && p.Code == "SP000006");
        rejected.CreatedBy = nv2.Id; rejected.ApprovalStatus = ApprovalStatus.Rejected;
        rejected.ReviewedBy = admin.Id; rejected.ReviewedAt = DateTime.UtcNow; rejected.RejectReason = "Sai giá";
        db.Products.AddRange(products);
        await db.SaveChangesAsync(ct);

        db.StockMovements.AddRange(products.Where(p => p.StockQty != 0).Select(p => new StockMovement
        {
            StoreId = p.StoreId, ProductId = p.Id, MovementType = MovementType.Initial,
            QuantityDelta = p.StockQty, QtyBefore = 0, QtyAfter = p.StockQty, CreatedBy = root.Id,
        }));
        db.StoreCounters.AddRange(new[] { a, b }.Select(s => new StoreCounter
        {
            StoreId = s.Id, CounterKey = "product_code", LastValue = products.Count(p => p.StoreId == s.Id),
        }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static Product Prod(Store s, string code, string name, long categoryId, long unitId, decimal price, decimal? cost, int stock, string? barcode) => new()
    {
        StoreId = s.Id, Code = code, Name = name, CategoryId = categoryId, UnitId = unitId,
        SalePrice = price, CostPrice = cost, StockQty = stock, Barcode = barcode,
    };
}
