using System.Net;
using System.Text.Json;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Data;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ProductCreateTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> AdminB() => TokenForStoreAsync("admin", "TH02");

    private Task<long> CategoryId(string store, string name) =>
        Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s and c.name = @n", ("s", store), ("n", name));

    private Task<long> UnitId(string store, string name) =>
        Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = @n", ("s", store), ("n", name));

    private async Task<object> Body(string store, string name = "Sản phẩm thử", decimal price = 10000, decimal? cost = null, string? barcode = null, int? qty = null, bool? track = null) => new
    {
        name, categoryId = await CategoryId(store, "Đồ uống"), unitId = await UnitId(store, "Chai"), salePrice = price, costPrice = cost, barcode, stockQty = qty, trackStock = track ?? true,
    };

    private async Task<HttpResponseMessage> Create(string token, string store = "TH01", string name = "Sản phẩm thử", decimal price = 10000, decimal? cost = null,
        string? barcode = null, int? qty = null, bool? track = null, string? cid = null) =>
        await Post("/api/products", await Body(store, name, price, cost, barcode, qty, track), token, correlationId: cid);

    private static JsonElement Product(JsonElement response) => response.GetProperty("product");

    [Fact]
    public async Task Create_issues_the_next_code_writes_one_Initial_movement_and_one_audit_row()
    {
        var cid = NewCorrelationId();
        var created = await Create(await AdminA(), name: "Trà xanh", cost: 6000, qty: 10, cid: cid);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = Product(await Json(created));
        Assert.Equal("SP000021", body.GetProperty("code").GetString()); // seed đã có 20 sản phẩm ở TH01
        Assert.Equal("Đồ uống", body.GetProperty("categoryName").GetString());
        Assert.Equal("Chai", body.GetProperty("unitName").GetString());
        Assert.Equal(6000, body.GetProperty("costPrice").GetDecimal());
        Assert.Equal(10, body.GetProperty("stockQty").GetInt32());
        Assert.Equal(1, body.GetProperty("version").GetInt32());

        var id = body.GetProperty("id").GetInt64();
        var movements = await RowsAsync("select * from stock_movements where product_id = @p", ("p", id));
        var movement = Assert.Single(movements);
        Assert.Equal("Initial", movement["movement_type"]);
        Assert.Equal(10, movement["quantity_delta"]);
        Assert.Equal(0, movement["qty_before"]);
        Assert.Equal(10, movement["qty_after"]);

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("catalog.product_create", row["action"]);
        Assert.Equal("Success", row["result"]);
        Assert.Equal(id.ToString(), row["entity_id"]);
    }

    [Fact]
    public async Task Create_without_trackStock_defaults_to_untracked()
    {
        var response = await Post("/api/products", new { name = "Mặc định", categoryId = await CategoryId("TH01", "Đồ uống"), unitId = await UnitId("TH01", "Chai"), salePrice = 1000, stockQty = 9 }, await AdminA());
        var body = Product(await Json(response));
        Assert.False(body.GetProperty("trackStock").GetBoolean());
        Assert.Equal(0, body.GetProperty("stockQty").GetInt32());
    }

    [Fact]
    public async Task Zero_stock_or_untracked_products_get_no_ledger_row()
    {
        var a = await AdminA();
        var zero = Product(await Json(await Create(a, name: "Không tồn", qty: 0)));
        var untracked = Product(await Json(await Create(a, name: "Không theo dõi", qty: 9, track: false)));
        Assert.Equal(0, untracked.GetProperty("stockQty").GetInt32());
        Assert.False(untracked.GetProperty("trackStock").GetBoolean());
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where product_id in (@a, @b)", ("a", zero.GetProperty("id").GetInt64()), ("b", untracked.GetProperty("id").GetInt64())));
    }

    [Fact]
    public async Task Staff_with_flag_on_creates_without_cost_price_and_never_sees_it()
    {
        var staff = await TokenForStoreAsync("nv2", "TH01");
        var created = await Create(staff, name: "Do nhân viên", cost: 1234, qty: 2);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = Product(await Json(created));
        Assert.False(body.TryGetProperty("costPrice", out _));
        var id = body.GetProperty("id").GetInt64();
        Assert.Equal(0, await Scalar<long>("select count(*) from products where id = @i and cost_price is not null", ("i", id)));

        Assert.False((await Json(await Get($"/api/products/{id}", staff))).TryGetProperty("costPrice", out _));
        var list = await Json(await Get("/api/products?pageSize=100", staff));
        Assert.All(list.GetProperty("items").EnumerateArray(), i => Assert.False(i.TryGetProperty("costPrice", out _)));

        var asAdmin = await Json(await Get("/api/products/1", await AdminA()));
        Assert.True(asAdmin.TryGetProperty("costPrice", out var cost));
        Assert.Equal(3500, cost.GetDecimal());

        Assert.Equal(HttpStatusCode.Forbidden, (await Create(await TokenForStoreAsync("nv1", "TH01"))).StatusCode);
    }

    [Fact]
    public async Task Validation_rejects_bad_input()
    {
        var a = await AdminA();
        var cat = await CategoryId("TH01", "Đồ uống");
        var unit = await UnitId("TH01", "Chai");
        object Req(string? name = "Tên", long? c = null, long? u = null, decimal? price = 1000, decimal? cost = null, string? barcode = null, int? qty = null) =>
            new { name, categoryId = c ?? cat, unitId = u ?? unit, salePrice = price, costPrice = cost, barcode, stockQty = qty };
        foreach (var bad in new[]
                 {
                     Req(name: ""), Req(name: new string('x', 201)), Req(c: 0), Req(u: 0), Req(price: null), Req(price: -1), Req(price: 10.5m),
                     Req(cost: -5), Req(cost: 1.5m), Req(barcode: "abc"), Req(barcode: "AB:1234567"), Req(barcode: "123456789012345"), Req(qty: -1),
                 })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/products", bad, a)).StatusCode);
        Assert.Equal(0, await Scalar<long>("select count(*) from products where name = 'Tên'"));
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/products", Req(price: 0, barcode: "ABC123"), a)).StatusCode);
    }

    [Fact]
    public async Task Cross_store_access_references_and_barcodes()
    {
        var a = await AdminA();
        var bProduct = await Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH02' limit 1");
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/products/{bProduct}", a, cid)).StatusCode);
        Assert.Equal("CROSS_STORE_ACCESS", Assert.Single(await AuditRowsAsync(cid))["error_code"]);
        var list = await Json(await Get("/api/products?pageSize=100", a));
        Assert.Equal(19, list.GetProperty("totalItems").GetInt32()); // SP000006 seed bị từ chối nên không hiện
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetInt64() == bProduct);

        // TC-XS-04: tham chiếu danh mục/đơn vị của B từ token A -> 422, không tạo dòng, không tiêu mã.
        var before = await Scalar<long>("select count(*) from products");
        var counter = await Scalar<long>("select last_value from store_counters where counter_key = 'product_code' and store_id = (select id from stores where store_code = 'TH01')");
        var crossCategory = await Post("/api/products", new { name = "Chéo", categoryId = await CategoryId("TH02", "Đồ uống"), unitId = await UnitId("TH01", "Chai"), salePrice = 1000 }, a);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, crossCategory.StatusCode);
        Assert.Contains("categoryId", (await Problem(crossCategory)).Errors!.Keys);
        var crossUnit = await Post("/api/products", new { name = "Chéo", categoryId = await CategoryId("TH01", "Đồ uống"), unitId = await UnitId("TH02", "Chai"), salePrice = 1000 }, a);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, crossUnit.StatusCode);
        Assert.Equal(before, await Scalar<long>("select count(*) from products"));
        Assert.Equal(counter, await Scalar<long>("select last_value from store_counters where counter_key = 'product_code' and store_id = (select id from stores where store_code = 'TH01')"));

        // UC10-8: barcode trùng giữa hai cửa hàng được; token cửa hàng chưa gán bị chặn.
        Assert.Equal(HttpStatusCode.Created, (await Create(a, barcode: "SHARED001")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Create(await AdminB(), "TH02", barcode: "SHARED001")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/products", await TokenForStoreAsync("admin2", "TH02"))).StatusCode);
    }

    [Fact]
    public async Task Duplicate_barcode_is_rejected_until_the_old_product_is_soft_deleted()
    {
        var a = await AdminA();
        Assert.Equal(HttpStatusCode.Created, (await Create(a, name: "Gốc", barcode: "DUP12345")).StatusCode);
        var cid = NewCorrelationId();
        var dup = await Create(a, name: "Bản sao", barcode: "dup12345".ToUpper(), cid: cid);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        var problem = await Problem(dup);
        Assert.Equal("BARCODE_DUPLICATED", problem.Code);
        Assert.Contains("Gốc", problem.Detail);
        Assert.Equal("Failure", Assert.Single(await AuditRowsAsync(cid))["result"]);

        await Exec("update products set is_deleted = true, deleted_at = now() where barcode = 'DUP12345'");
        Assert.Equal(HttpStatusCode.Created, (await Create(a, name: "Tạo lại", barcode: "DUP12345")).StatusCode);
    }

    [Fact]
    public async Task Two_parallel_creates_with_the_same_barcode_succeed_once()
    {
        var a = await AdminA();
        var before = await Scalar<long>("select last_value from store_counters where counter_key = 'product_code' and store_id = (select id from stores where store_code = 'TH01')");
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(i => Create(a, name: "Song song " + i, barcode: "RACE12345")));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await Scalar<long>("select count(*) from products where barcode = 'RACE12345'"));
        // Request thua rollback nên trả số: không lỗ hổng mã.
        Assert.Equal(before + 1, await Scalar<long>("select last_value from store_counters where counter_key = 'product_code' and store_id = (select id from stores where store_code = 'TH01')"));
    }

    [Fact]
    public async Task Warnings_for_duplicate_name_and_unit_and_price_below_cost()
    {
        var a = await AdminA();
        var first = await Json(await Create(a, name: "Mì Hảo Hảo", price: 4000, cost: 3000));
        Assert.Empty(first.GetProperty("warnings").EnumerateArray());
        var second = await Json(await Create(a, name: "mì hảo hảo", price: 2000, cost: 3000));
        var codes = second.GetProperty("warnings").EnumerateArray().Select(w => w.GetProperty("code").GetString()).ToList();
        Assert.Contains("DUPLICATE_NAME_UNIT", codes);
        Assert.Contains("PRICE_BELOW_COST", codes);
    }

    [Fact]
    public async Task Parallel_creates_in_three_stores_keep_codes_contiguous_without_gaps_even_with_failures_in_between()
    {
        var c = await CreateStoreAsync("TH09");
        await Exec("insert into categories (store_id, name) values (@s, 'Đồ uống'); insert into units (store_id, name) values (@s, 'Chai')", ("s", c.Id));
        await CreateUserAsync("admin09", UserRole.Admin, null, DevSeeder.Password, UserStatus.Active, c.Id);
        var tokens = new Dictionary<string, string>
        {
            ["TH01"] = await AdminA(), ["TH02"] = await AdminB(), ["TH09"] = await TokenForStoreAsync("admin09", "TH09"),
        };
        var foreignCategory = new Dictionary<string, long> { ["TH01"] = await CategoryId("TH02", "Đồ uống"), ["TH02"] = await CategoryId("TH01", "Đồ uống"), ["TH09"] = await CategoryId("TH01", "Đồ uống") };

        var tasks = new List<Task<HttpResponseMessage>>();
        for (var i = 0; i < 20; i++)
        {
            foreach (var (store, token) in tokens)
            {
                tasks.Add(Create(token, store, name: $"Song song {store} {i}", qty: 3));
                if (i % 5 == 0)
                    tasks.Add(Post("/api/products", new { name = "Lỗi FK", categoryId = foreignCategory[store], unitId = await UnitId(store, "Chai"), salePrice = 1 }, token));
            }
        }
        var results = await Task.WhenAll(tasks);
        Assert.Equal(60, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(12, results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));

        foreach (var (store, start) in new[] { ("TH01", 21), ("TH02", 2), ("TH09", 1) })
        {
            var codes = (await RowsAsync("select code from products p join stores s on s.id = p.store_id where s.store_code = @s and p.name like 'Song song%' order by code", ("s", store)))
                .Select(r => (string)r["code"]!).ToList();
            Assert.Equal(Enumerable.Range(start, 20).Select(n => $"SP{n:D6}").ToList(), codes);
            Assert.Equal(start + 19, await Scalar<long>("select last_value from store_counters c join stores s on s.id = c.store_id where s.store_code = @s and c.counter_key = 'product_code'", ("s", store)));
        }
        // Sổ tồn khớp tồn: mỗi sản phẩm tạo ra đúng 1 dòng Initial +3.
        Assert.Equal(60, await Scalar<long>("select count(*) from stock_movements m join products p on p.id = m.product_id where p.name like 'Song song%' and m.movement_type = 'Initial' and m.quantity_delta = 3"));
        Assert.Equal(0, await Scalar<long>("select count(*) from products p where name like 'Song song%' and stock_qty <> (select coalesce(sum(quantity_delta), 0) from stock_movements m where m.product_id = p.id)"));
    }

    [Fact]
    public async Task List_filters_by_stock_category_and_pages()
    {
        var a = await AdminA();
        await Create(a, name: "Hết hàng", qty: 0);
        await Create(a, name: "Sắp hết", qty: 3);
        await Create(a, name: "Không theo dõi", qty: 0, track: false);
        var out0 = await Json(await Get("/api/products?stock=out&pageSize=100", a));
        Assert.Equal(["Hết hàng"], out0.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        var low = await Json(await Get("/api/products?stock=low&pageSize=100", a));
        Assert.Equal(["Hết hàng", "Sắp hết"], low.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).Order());

        var cat = await CategoryId("TH01", "Gia vị");
        var byCat = await Json(await Get($"/api/products?categoryId={cat}&pageSize=100", a));
        Assert.All(byCat.GetProperty("items").EnumerateArray(), i => Assert.Equal(cat, i.GetProperty("categoryId").GetInt64()));
        var page = await Json(await Get("/api/products?pageSize=5&page=2&sort=code", a));
        Assert.Equal(5, page.GetProperty("items").GetArrayLength());
        Assert.Equal("SP000007", page.GetProperty("items")[0].GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/products?stock=zzz", a)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/products?pageSize=101", a)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/products?sort=password", a)).StatusCode);
    }
}
