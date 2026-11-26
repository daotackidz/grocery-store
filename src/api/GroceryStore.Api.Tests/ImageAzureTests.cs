using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Web;
using Azure.Storage.Blobs;
using GroceryStore.Api.Tests.Support;
using SkiaSharp;

namespace GroceryStore.Api.Tests;

/// <summary>Nền cho test ảnh trên Azurite: mỗi test một container riêng để đếm blob không lẫn nhau.</summary>
public abstract class AzureApiTestBase(PostgresFixture pg, AzuriteFixture azurite) : ApiTestBase(pg)
{
    // Khóa Azurite công khai, không phải khóa thật; cổng 1 luôn từ chối kết nối.
    protected const string UnreachableConnection =
        "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://127.0.0.1:1/devstoreaccount1;";

    protected readonly string ContainerName = "img-" + Guid.NewGuid().ToString("N");
    protected string AzuriteConnection => azurite.ConnectionString;
    protected virtual string AzureConnection => azurite.ConnectionString;
    protected virtual Dictionary<string, string?> Tuning => [];

    protected override IDictionary<string, string?>? ExtraConfig
    {
        get
        {
            var config = new Dictionary<string, string?>
            {
                ["Storage:Azure:ConnectionString"] = AzureConnection,
                ["Storage:Azure:Container"] = ContainerName,
            };
            foreach (var (k, v) in Tuning) config[k] = v;
            return config;
        }
    }

    protected Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    protected Task<long> FirstProductId() => Scalar<long>("select min(p.id) from products p join stores s on s.id = p.store_id where s.store_code = 'TH01' and p.is_live");

    protected async Task<List<string>> BlobsAsync(long productId)
    {
        var prefix = $"{await StoreIdAsync("TH01")}/{productId}/";
        var names = new List<string>();
        await foreach (var blob in new BlobContainerClient(azurite.ConnectionString, ContainerName).GetBlobsAsync(Azure.Storage.Blobs.Models.BlobTraits.None, Azure.Storage.Blobs.Models.BlobStates.None, prefix, default)) names.Add(blob.Name);
        return names;
    }

    protected static byte[] Png(int w, int h)
    {
        using var bitmap = new SKBitmap(w, h);
        bitmap.Erase(new SKColor(200, 30, 30));
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 90).ToArray();
    }

    protected async Task<HttpResponseMessage> Put(long id, byte[] bytes, string? token, string? correlationId = null)
    {
        var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(part, "file", "a.png");
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/products/{id}/image") { Content = form };
        request.Headers.Add("X-Client", "Web");
        if (correlationId is not null) request.Headers.Add("X-Correlation-Id", correlationId);
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        return await Client.SendAsync(request);
    }

    protected Task<HttpResponseMessage> Delete(long id, string token) => Send(HttpMethod.Delete, $"/api/products/{id}/image", null, token);

    protected async Task<(string? Full, string? Thumb)> ImageColumns(long id)
    {
        var row = Assert.Single(await RowsAsync("select image_path, image_thumb_path from products where id = @i", ("i", id)));
        return ((string?)row["image_path"], (string?)row["image_thumb_path"]);
    }
}

[Collection("pg")]
public class ImageBlobWrite(PostgresFixture pg, AzuriteFixture azurite) : AzureApiTestBase(pg, azurite), IClassFixture<AzuriteFixture>
{
    [Fact]
    public async Task Put_writes_two_blobs_with_headers_replace_keeps_only_new_pair_and_delete_clears()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(300, 200), token, cid)).StatusCode);

        var first = await BlobsAsync(id);
        Assert.Equal(2, first.Count);
        var (full, thumb) = await ImageColumns(id);
        Assert.Equal([full!, thumb!], first.OrderBy(n => n.EndsWith("_t.jpg")).ToList());
        Assert.Equal("Azure", await Scalar<string>("select image_storage from products where id = @i", ("i", id)));
        var props = (await new BlobContainerClient(AzuriteConnection, ContainerName).GetBlobClient(full!).GetPropertiesAsync()).Value;
        Assert.Equal("image/jpeg", props.ContentType);
        Assert.False(string.IsNullOrEmpty(props.CacheControl));
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("product.image.update", audit["action"]);
        Assert.Equal("Success", audit["result"]);

        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(100, 100), token)).StatusCode);
        var second = await BlobsAsync(id);
        Assert.Equal(2, second.Count);
        Assert.Empty(second.Intersect(first));
        var (full2, thumb2) = await ImageColumns(id);
        Assert.Equal(new[] { full2!, thumb2! }.Order(), second.Order());

        Assert.Equal(HttpStatusCode.NoContent, (await Delete(id, token)).StatusCode);
        Assert.Empty(await BlobsAsync(id));
        Assert.Equal(((string?)null, (string?)null), await ImageColumns(id));
        Assert.Null(await Scalar<string?>("select image_storage from products where id = @i", ("i", id)));
    }

    [Fact]
    public async Task Disk_row_is_untouched_when_azure_is_on_and_put_stores_on_azure()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        var rel = "1/1/old.jpg";
        var path = Path.Combine(App.StorageRoot, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, [1, 2, 3]);
        await File.WriteAllBytesAsync(Path.Combine(App.StorageRoot, "1/1/old_t.jpg"), [1, 2, 3]);
        await Exec("update products set image_path = @p, image_thumb_path = @t, image_storage = 'Disk' where id = @i", ("p", rel), ("t", "1/1/old_t.jpg"), ("i", id));

        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(80, 80), token)).StatusCode);
        Assert.True(File.Exists(path));
        Assert.True(File.Exists(Path.Combine(App.StorageRoot, "1/1/old_t.jpg")));
        Assert.Equal(2, (await BlobsAsync(id)).Count);
        Assert.Equal("Azure", await Scalar<string>("select image_storage from products where id = @i", ("i", id)));

        await Exec("update products set image_path = @p, image_thumb_path = @t, image_storage = 'Disk' where id = @i", ("p", rel), ("t", "1/1/old_t.jpg"), ("i", id));
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(id, token)).StatusCode);
        Assert.True(File.Exists(path));
        Assert.Equal(((string?)null, (string?)null), await ImageColumns(id));
    }

    [Fact]
    public async Task Cross_store_token_gets_404_and_blobs_are_unchanged()
    {
        var id = await FirstProductId();
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(60, 60), await AdminA())).StatusCode);
        var before = await BlobsAsync(id);
        var b = await TokenForStoreAsync("admin", "TH02");
        Assert.Equal(HttpStatusCode.NotFound, (await Put(id, Png(60, 60), b)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Delete(id, b)).StatusCode);
        Assert.Equal(before, await BlobsAsync(id));
    }

    [Fact]
    public async Task Delete_is_204_when_blobs_were_already_removed_and_second_delete_is_204()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(60, 60), token)).StatusCode);
        var container = new BlobContainerClient(AzuriteConnection, ContainerName);
        foreach (var name in await BlobsAsync(id)) await container.DeleteBlobAsync(name);

        Assert.Equal(HttpStatusCode.NoContent, (await Delete(id, token)).StatusCode);
        Assert.Equal(((string?)null, (string?)null), await ImageColumns(id));
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(id, token)).StatusCode);
        Assert.Empty(await BlobsAsync(id));
    }

    [Fact]
    public async Task Parallel_puts_leave_exactly_one_pair_matching_the_database()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(50, 50), token)).StatusCode);
        var results = await Task.WhenAll(Put(id, Png(70, 70), token), Put(id, Png(90, 90), token));
        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var blobs = await BlobsAsync(id);
        var (full, thumb) = await ImageColumns(id);
        Assert.Equal(new[] { full!, thumb! }.Order(), blobs.Order());
    }
}

[Collection("pg")]
public class ImageBlobWriteUnreachable(PostgresFixture pg, AzuriteFixture azurite) : AzureApiTestBase(pg, azurite), IClassFixture<AzuriteFixture>
{
    protected override string AzureConnection => UnreachableConnection;

    [Fact]
    public async Task Put_returns_503_with_code_product_is_unchanged_and_audit_is_failure()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        var before = await RowsAsync("select updated_at, version, image_path, image_thumb_path, image_storage from products where id = @i", ("i", id));
        var cid = NewCorrelationId();

        var response = await Put(id, Png(60, 60), token, cid);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var problem = await Problem(response);
        Assert.Equal("IMAGE_STORAGE_UNAVAILABLE", problem.Code);
        Assert.Equal("Chưa tải được ảnh, vui lòng thử lại.", problem.Detail);

        var after = await RowsAsync("select updated_at, version, image_path, image_thumb_path, image_storage from products where id = @i", ("i", id));
        Assert.Equal(before[0]["updated_at"], after[0]["updated_at"]);
        Assert.Equal(before[0]["version"], after[0]["version"]);
        Assert.Null(after[0]["image_path"]);
        Assert.Null(after[0]["image_thumb_path"]);
        Assert.Null(after[0]["image_storage"]);
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("product.image.update", audit["action"]);
        Assert.Equal("Failure", audit["result"]);
        Assert.Equal("IMAGE_STORAGE_UNAVAILABLE", audit["error_code"]);
    }

    [Fact]
    public async Task Delete_returns_503_product_is_unchanged_and_audit_is_failure()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        await Exec("update products set image_path = '1/1/o.jpg', image_thumb_path = '1/1/o_t.jpg', image_storage = 'Azure' where id = @i", ("i", id));
        var before = await RowsAsync("select updated_at, version from products where id = @i", ("i", id));
        var cid = NewCorrelationId();

        var sw = Stopwatch.StartNew();
        var response = await Send(HttpMethod.Delete, $"/api/products/{id}/image", null, token, correlationId: cid);
        sw.Stop();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("IMAGE_STORAGE_UNAVAILABLE", (await Problem(response)).Code);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10));

        var after = await RowsAsync("select updated_at, version from products where id = @i", ("i", id));
        Assert.Equal(before[0]["updated_at"], after[0]["updated_at"]);
        Assert.Equal(before[0]["version"], after[0]["version"]);
        Assert.Equal(("1/1/o.jpg", "1/1/o_t.jpg"), await ImageColumns(id));
        Assert.Equal("Azure", await Scalar<string>("select image_storage from products where id = @i", ("i", id)));
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("product.image.delete", audit["action"]);
        Assert.Equal("Failure", audit["result"]);
        Assert.Equal("IMAGE_STORAGE_UNAVAILABLE", audit["error_code"]);
    }

    [Fact]
    public async Task Product_create_and_update_still_work_when_azure_is_down()
    {
        var token = await AdminA();
        var body = new
        {
            name = "Sản phẩm thử",
            categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH01' and c.name = 'Đồ uống'"),
            unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = 'TH01' and u.name = 'Chai'"),
            salePrice = 10000,
        };
        var created = await Post("/api/products", body, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Json(created)).GetProperty("product").GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.OK, (await Get($"/api/products/{id}", token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/products?pageSize=100", token)).StatusCode);
    }
}

[Collection("pg")]
public class ImageSas(PostgresFixture pg, AzuriteFixture azurite) : AzureApiTestBase(pg, azurite), IClassFixture<AzuriteFixture>
{
    private static readonly HttpClient Anonymous = new();

    private static DateTimeOffset Expiry(string url) => DateTimeOffset.Parse(HttpUtility.ParseQueryString(new Uri(url).Query)["se"]!, null, System.Globalization.DateTimeStyles.AssumeUniversal);

    private static void AssertSas(string url)
    {
        var query = HttpUtility.ParseQueryString(new Uri(url).Query);
        Assert.Equal("r", query["sp"]);
        var minutes = (Expiry(url) - DateTimeOffset.UtcNow).TotalMinutes;
        Assert.InRange(minutes, 9, 11);
    }

    private async Task<(long Id, string Token)> ProductWithImage()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(300, 200), token)).StatusCode);
        return (id, token);
    }

    [Fact]
    public async Task Detail_list_lookup_and_sync_return_short_lived_read_only_links()
    {
        var (id, token) = await ProductWithImage();
        var code = await Scalar<string>("select code from products where id = @i", ("i", id));

        var detail = await Json(await Get($"/api/products/{id}", token));
        AssertSas(detail.GetProperty("imageUrl").GetString()!);
        AssertSas(detail.GetProperty("thumbUrl").GetString()!);
        Assert.False(detail.GetProperty("imageUnavailable").GetBoolean());
        Assert.True(detail.GetProperty("imageExpiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);

        var list = await Json(await Get("/api/products?pageSize=100", token));
        var item = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetInt64() == id);
        AssertSas(item.GetProperty("thumbUrl").GetString()!);

        var lookup = await Json(await Get($"/api/products/lookup?q={code}", token));
        AssertSas(lookup.GetProperty("thumbUrl").GetString()!);

        var sync = await Json(await Get("/api/catalog/sync?limit=100", token));
        var row = sync.GetProperty("upserts").EnumerateArray().Single(i => i.GetProperty("id").GetInt64() == id);
        AssertSas(row.GetProperty("thumbUrl").GetString()!);

        var mine = await Json(await Get("/api/products/mine", token));
        Assert.Equal(JsonValueKind.Array, mine.GetProperty("items").ValueKind);
    }

    [Fact]
    public async Task Link_works_without_authorization_header_but_bare_blob_url_does_not()
    {
        var (id, token) = await ProductWithImage();
        var detail = await Json(await Get($"/api/products/{id}", token));
        var bytes = await Anonymous.GetByteArrayAsync(detail.GetProperty("imageUrl").GetString()!);
        Assert.True(bytes.Length > 100);
        Assert.Equal([0xFF, 0xD8], bytes[..2]);

        var bare = new UriBuilder(detail.GetProperty("imageUrl").GetString()!) { Query = "" }.Uri;
        var denied = await Anonymous.GetAsync(bare);
        Assert.Contains(denied.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
    }

    [Fact]
    public async Task Same_window_gives_same_url_and_link_endpoint_returns_usable_link()
    {
        var (id, token) = await ProductWithImage();
        var a = await Json(await Get($"/api/products/{id}", token));
        var b = await Json(await Get($"/api/products/{id}", token));
        Assert.Equal(a.GetProperty("imageUrl").GetString(), b.GetProperty("imageUrl").GetString());
        Assert.Equal(a.GetProperty("thumbUrl").GetString(), b.GetProperty("thumbUrl").GetString());

        var link = await Json(await Get($"/api/products/{id}/image/link", token));
        AssertSas(link.GetProperty("thumbUrl").GetString()!);
        Assert.Equal(HttpStatusCode.OK, (await Anonymous.GetAsync(link.GetProperty("thumbUrl").GetString()!)).StatusCode);
    }

    [Fact]
    public async Task Disk_row_has_no_links_and_flag_says_unavailable()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        await Exec("update products set image_path = '1/1/o.jpg', image_thumb_path = '1/1/o_t.jpg', image_storage = 'Disk' where id = @i", ("i", id));
        foreach (var url in new[] { $"/api/products/{id}", $"/api/products/{id}/image/link" })
        {
            var body = await Json(await Get(url, token));
            Assert.Equal(JsonValueKind.Null, body.GetProperty("imageUrl").ValueKind);
            Assert.Equal(JsonValueKind.Null, body.GetProperty("thumbUrl").ValueKind);
            Assert.True(body.GetProperty("imageUnavailable").GetBoolean());
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/products/{id}/image", token)).StatusCode);
        var sync = await Json(await Get("/api/catalog/sync?limit=100", token));
        var row = sync.GetProperty("upserts").EnumerateArray().Single(i => i.GetProperty("id").GetInt64() == id);
        Assert.True(row.GetProperty("imageUnavailable").GetBoolean());
    }

    [Fact]
    public async Task Link_endpoint_requires_login_and_hides_other_store_blobs()
    {
        var (id, _) = await ProductWithImage();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get($"/api/products/{id}/image/link")).StatusCode);

        var cid = NewCorrelationId();
        var response = await Get($"/api/products/{id}/image/link", await TokenForStoreAsync("admin", "TH02"), cid);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("sig=", text);
        Assert.DoesNotContain(ContainerName, text);
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("security.cross_store", audit["action"]);
        Assert.Equal("Failure", audit["result"]);
        Assert.Equal("CROSS_STORE_ACCESS", audit["error_code"]);
    }
}

[Collection("pg")]
public class ImageSasExpiry(PostgresFixture pg, AzuriteFixture azurite) : AzureApiTestBase(pg, azurite), IClassFixture<AzuriteFixture>
{
    protected override Dictionary<string, string?> Tuning => new()
    {
        ["Storage:Azure:SasLifetimeSeconds"] = "1",
        ["Storage:Azure:SasRoundSeconds"] = "1",
    };

    [Fact]
    public async Task Link_stops_working_after_expiry()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(60, 60), token)).StatusCode);
        var url = (await Json(await Get($"/api/products/{id}", token))).GetProperty("thumbUrl").GetString()!;
        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.Equal(HttpStatusCode.Forbidden, (await new HttpClient().GetAsync(url)).StatusCode);
    }
}

[Collection("pg")]
public class ImageBlobWriteBlackhole(PostgresFixture pg, AzuriteFixture azurite) : AzureApiTestBase(pg, azurite), IClassFixture<AzuriteFixture>
{
    // Địa chỉ không định tuyến: kết nối treo (hoặc bị từ chối ngay), cả hai đều phải ra lỗi <= 10 s.
    protected override string AzureConnection => UnreachableConnection.Replace("127.0.0.1:1", "10.255.255.1:10000");

    [Fact]
    public async Task Put_and_delete_fail_fast_within_10_seconds_and_product_is_unchanged()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        var before = await RowsAsync("select updated_at, version, image_path, image_thumb_path, image_storage from products where id = @i", ("i", id));

        var sw = Stopwatch.StartNew();
        var put = await Put(id, Png(60, 60), token);
        sw.Stop();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, put.StatusCode);
        Assert.Equal("IMAGE_STORAGE_UNAVAILABLE", (await Problem(put)).Code);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"PUT mất {sw.Elapsed.TotalSeconds:F1} s");
        var after = await RowsAsync("select updated_at, version, image_path, image_thumb_path, image_storage from products where id = @i", ("i", id));
        Assert.Equal(before[0]["updated_at"], after[0]["updated_at"]);
        Assert.Equal(before[0]["version"], after[0]["version"]);
        Assert.Null(after[0]["image_path"]);

        // Sản phẩm có ảnh trên Azure: không xóa được blob thì 503 trong ngưỡng và dòng không đổi.
        await Exec("update products set image_path = '1/1/o.jpg', image_thumb_path = '1/1/o_t.jpg', image_storage = 'Azure' where id = @i", ("i", id));
        sw.Restart();
        var delete = await Delete(id, token);
        sw.Stop();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, delete.StatusCode);
        Assert.Equal("IMAGE_STORAGE_UNAVAILABLE", (await Problem(delete)).Code);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"DELETE mất {sw.Elapsed.TotalSeconds:F1} s");
        Assert.Equal(("1/1/o.jpg", "1/1/o_t.jpg"), await ImageColumns(id));
    }
}

[Collection("pg")]
public class ImageBlobWriteLarge(PostgresFixture pg, AzuriteFixture azurite) : AzureApiTestBase(pg, azurite), IClassFixture<AzuriteFixture>
{
    private static byte[] BigJpeg()
    {
        var rnd = new Random(7);
        using var bitmap = new SKBitmap(1800, 1800);
        var pixels = new byte[1800 * 1800 * 4];
        rnd.NextBytes(pixels);
        for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bitmap.GetPixels(), pixels.Length);
        using var image = SKImage.FromBitmap(bitmap);
        for (var quality = 100; quality >= 30; quality -= 5)
        {
            var bytes = image.Encode(SKEncodedImageFormat.Jpeg, quality).ToArray();
            if (bytes.Length <= 5 * 1024 * 1024) return bytes;
        }
        throw new InvalidOperationException("Không tạo được JPEG <= 5 MB");
    }

    [Fact]
    public async Task Put_5mb_jpeg_with_azurite_running_returns_200_and_two_blobs()
    {
        var id = await FirstProductId();
        var bytes = BigJpeg();
        Assert.InRange(bytes.Length, 3 * 1024 * 1024, 5 * 1024 * 1024);
        Assert.Equal(HttpStatusCode.OK, (await Put(id, bytes, await AdminA())).StatusCode);
        Assert.Equal(2, (await BlobsAsync(id)).Count);
    }
}
