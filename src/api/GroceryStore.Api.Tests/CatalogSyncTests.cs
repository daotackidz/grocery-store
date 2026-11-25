using System.Diagnostics;
using System.Net;
using System.Text.Json;
using GroceryStore.Api.Tests.Support;
using Npgsql;
using Xunit.Abstractions;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class CatalogSyncTests(PostgresFixture pg, ITestOutputHelper output) : ApiTestBase(pg)
{
    private const string StoreA = "(select id from stores where store_code = 'TH01')";

    private Task<string> Staff() => TokenForStoreAsync("nv1", "TH01");

    private async Task<JsonElement> Sync(string token, string? since = null, string? cursor = null, int limit = 1000)
    {
        var url = $"/api/catalog/sync?limit={limit}" + (since is null ? "" : "&since=" + Uri.EscapeDataString(since)) + (cursor is null ? "" : "&cursor=" + cursor);
        var r = await Get(url, token);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await Json(r);
    }

    private static List<long> Ids(JsonElement e, string name) =>
        e.GetProperty(name).EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Object ? x.GetProperty("id").GetInt64() : x.GetInt64()).ToList();

    private static List<string?> Codes(JsonElement e) =>
        e.GetProperty("upserts").EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToList();

    private static string Ago(int minutes) => DateTime.UtcNow.AddMinutes(-minutes).ToString("O");

    private Task<long> LiveCount(string store) => Scalar<long>(
        "select count(*) from products p join stores s on s.id = p.store_id where s.store_code = @c and p.is_live", ("c", store));

    private Task BulkInsert(int count) => Exec("""
        insert into products (store_id, code, name, category_id, unit_id, sale_price)
        select s.id, 'SP' || lpad((100000 + g)::text, 6, '0'), 'Hàng ' || g,
               (select id from categories where store_id = s.id limit 1), (select id from units where store_id = s.id limit 1), 1000
        from stores s, generate_series(1, @n) g where s.store_code = 'TH01'
        """, ("n", count));

    [Fact]
    public async Task Full_sync_has_no_cost_or_stock_and_includes_scale_config_for_staff()
    {
        var json = await Sync(await Staff());
        var text = json.GetRawText();
        Assert.DoesNotContain("costPrice", text);
        Assert.DoesNotContain("stockQty", text);
        Assert.Equal(await LiveCount("TH01"), json.GetProperty("upserts").GetArrayLength());
        Assert.Empty(Ids(json, "removedIds"));
        Assert.True(json.GetProperty("scale").GetProperty("scaleEnabled").GetBoolean());
        Assert.Equal(1, json.GetProperty("scale").GetProperty("scalePriceUnit").GetInt32());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task Selling_does_not_reappear_but_price_unit_name_and_delete_do()
    {
        var token = await Staff();
        await Exec($"update products set catalog_updated_at = now() - interval '1 hour' where store_id = {StoreA}");
        await Exec($"update products set stock_qty = stock_qty - 1 where code = 'SP000001' and store_id = {StoreA}");
        Assert.Empty(Codes(await Sync(token, Ago(5))));

        await Exec($"update products set sale_price = 1234 where code = 'SP000001' and store_id = {StoreA}");
        await Exec($"update units set name = 'Đổi tên' where id = (select unit_id from products where code = 'SP000002' and store_id = {StoreA})");
        await Exec($"update products set is_deleted = true, deleted_at = now() where code = 'SP000003' and store_id = {StoreA}");
        var json = await Sync(token, Ago(5));
        var up = Codes(json);
        Assert.Contains("SP000001", up);
        Assert.Contains("SP000002", up);
        Assert.DoesNotContain("SP000003", up);
        var deleted = await Scalar<long>($"select id from products where code = 'SP000003' and store_id = {StoreA}");
        Assert.Contains(deleted, Ids(json, "removedIds"));
    }

    [Fact]
    public async Task Rejected_goes_to_removed_ids()
    {
        var id = await Scalar<long>($"select id from products where approval_status = 'Rejected' and store_id = {StoreA} limit 1");
        await Exec("update products set catalog_updated_at = now() where id = @i", ("i", id));
        Assert.Contains(id, Ids(await Sync(await Staff(), Ago(5)), "removedIds"));
    }

    [Fact]
    public async Task Uncommitted_insert_is_picked_up_next_sync_thanks_to_margin()
    {
        var token = await Staff();
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        await using (var cmd = new NpgsqlCommand("""
            insert into products (store_id, code, name, category_id, unit_id, sale_price)
            select s.id, 'SP900001', 'Ghi dở', (select id from categories where store_id = s.id limit 1), (select id from units where store_id = s.id limit 1), 1
            from stores s where s.store_code = 'TH01'
            """, conn, tx)) await cmd.ExecuteNonQueryAsync();
        var first = await Sync(token);
        Assert.DoesNotContain("SP900001", first.GetRawText());
        await tx.CommitAsync();
        var second = await Sync(token, first.GetProperty("nextSince").GetString());
        Assert.Contains("SP900001", Codes(second));
    }

    [Fact]
    public async Task Pagination_returns_every_product_once()
    {
        await BulkInsert(2500);
        var token = await Staff();
        var seen = new List<long>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var json = await Sync(token, null, cursor, 1000);
            seen.AddRange(Ids(json, "upserts"));
            cursor = json.GetProperty("nextCursor").GetString();
            pages++;
        } while (cursor is not null);
        Assert.Equal(await LiveCount("TH01"), seen.Count);
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.Equal(3, pages);
    }

    [Fact]
    public async Task Other_store_products_are_not_visible()
    {
        var json = await Sync(await TokenForStoreAsync("admin", "TH02"));
        Assert.Equal(await LiveCount("TH02"), json.GetProperty("upserts").GetArrayLength());
        Assert.DoesNotContain("Thịt heo", json.GetRawText());
    }

    [Fact]
    public async Task Invalid_parameters_return_422_and_anonymous_401()
    {
        var token = await Staff();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/catalog/sync?limit=0", token)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/catalog/sync?since=abc", token)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/catalog/sync?cursor=abc", token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/catalog/sync")).StatusCode);
    }

    [Fact]
    public async Task Full_sync_of_20000_products_is_fast()
    {
        await BulkInsert(20000);
        var token = await Staff();
        var sw = Stopwatch.StartNew();
        var total = 0;
        string? cursor = null;
        do
        {
            var json = await Sync(token, null, cursor, 1000);
            total += json.GetProperty("upserts").GetArrayLength();
            cursor = json.GetProperty("nextCursor").GetString();
        } while (cursor is not null);
        sw.Stop();
        output.WriteLine($"Sync toàn bộ {total} SP: {sw.ElapsedMilliseconds} ms");
        Assert.True(total >= 20000);
        Assert.True(sw.ElapsedMilliseconds < 5000, $"{sw.ElapsedMilliseconds} ms");
    }
}
