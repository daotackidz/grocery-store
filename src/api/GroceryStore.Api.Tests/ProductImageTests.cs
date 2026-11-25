using System.Net;
using System.Net.Http.Headers;
using GroceryStore.Api.Tests.Support;
using SkiaSharp;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ProductImageTests(PostgresFixture pg) : ApiTestBase(pg), IDisposable
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<long> FirstProductId() => Scalar<long>("select min(p.id) from products p join stores s on s.id = p.store_id where s.store_code = 'TH01' and p.is_live");

    public void Dispose()
    {
        if (Directory.Exists(App.StorageRoot)) Directory.Delete(App.StorageRoot, true);
    }

    private static byte[] Encoded(int w, int h, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(w, h);
        bitmap.Erase(new SKColor(200, 30, 30));
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, 90).ToArray();
    }

    private static byte[] Png(int w, int h) => Encoded(w, h, SKEncodedImageFormat.Png);

    private async Task<HttpResponseMessage> Put(long id, byte[] bytes, string fileName, string? token)
    {
        var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(part, "file", fileName);
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/products/{id}/image") { Content = form };
        request.Headers.Add("X-Client", "Web");
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        return await Client.SendAsync(request);
    }

    private static (int W, int H) Size(byte[] bytes)
    {
        using var codec = SKCodec.Create(new MemoryStream(bytes))!;
        return (codec.Info.Width, codec.Info.Height);
    }

    [Fact]
    public async Task Upload_normalizes_to_jpeg_1024_and_thumb_200_without_bumping_version()
    {
        var id = await FirstProductId();
        var versionBefore = await Scalar<int>("select version from products where id = @i", ("i", id));
        var catalogBefore = await Scalar<DateTime>("select catalog_updated_at from products where id = @i", ("i", id));

        var response = await Put(id, Png(4000, 3000), "a.png", await AdminA());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var row = Assert.Single(await RowsAsync("select image_path, image_thumb_path, version, catalog_updated_at from products where id = @i", ("i", id)));
        Assert.Equal(versionBefore, (int)row["version"]!);
        Assert.True((DateTime)row["catalog_updated_at"]! > catalogBefore);
        var full = await File.ReadAllBytesAsync(Path.Combine(App.StorageRoot, (string)row["image_path"]!));
        var thumb = await File.ReadAllBytesAsync(Path.Combine(App.StorageRoot, (string)row["image_thumb_path"]!));
        Assert.Equal((1024, 768), Size(full));
        Assert.Equal((200, 150), Size(thumb));
        Assert.Equal(SKEncodedImageFormat.Jpeg, SKCodec.Create(new MemoryStream(full))!.EncodedFormat);

        var detail = await Json(await Get($"/api/products/{id}", await AdminA()));
        Assert.Contains("size=full", detail.GetProperty("imageUrl").GetString());
        Assert.Contains("size=thumb", detail.GetProperty("thumbUrl").GetString());

        var download = await Get(detail.GetProperty("thumbUrl").GetString()!, await AdminA());
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("image/jpeg", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get($"/api/products/{id}/image?size=big", await AdminA())).StatusCode);
    }

    [Fact]
    public async Task Invalid_files_are_422_and_product_is_unchanged()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put(id, new byte[6 * 1024 * 1024], "big.jpg", token)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put(id, "%PDF-1.4 hello"u8.ToArray(), "a.pdf", token)).StatusCode);
        var rejected = await Put(id, "GIF89a0001000000010000"u8.ToArray(), "a.gif", token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Equal("Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP.", (await Problem(rejected)).Errors!["file"][0]);
        Assert.Null(await Scalar<string?>("select image_path from products where id = @i", ("i", id)));
    }

    [Fact]
    public async Task Replace_deletes_old_files_and_delete_clears_columns()
    {
        var id = await FirstProductId();
        var token = await AdminA();
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Encoded(100, 80, SKEncodedImageFormat.Webp), "w.webp", token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Encoded(100, 80, SKEncodedImageFormat.Jpeg), "j.jpg", token)).StatusCode);
        await Put(id, Png(300, 300), "a.png", token);
        var first = await Scalar<string>("select image_path from products where id = @i", ("i", id));
        var firstThumb = await Scalar<string>("select image_thumb_path from products where id = @i", ("i", id));
        await Put(id, Png(400, 200), "b.png", token);
        var second = await Scalar<string>("select image_path from products where id = @i", ("i", id));
        Assert.NotEqual(first, second);
        Assert.False(File.Exists(Path.Combine(App.StorageRoot, first)));
        Assert.False(File.Exists(Path.Combine(App.StorageRoot, firstThumb)));
        Assert.True(File.Exists(Path.Combine(App.StorageRoot, second)));

        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/products/{id}/image", null, token, correlationId: cid)).StatusCode);
        Assert.False(File.Exists(Path.Combine(App.StorageRoot, second)));
        var row = Assert.Single(await RowsAsync("select image_path, image_thumb_path from products where id = @i", ("i", id)));
        Assert.Null(row["image_path"]);
        Assert.Null(row["image_thumb_path"]);
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/products/{id}/image", token)).StatusCode);
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("product.image.delete", audit["action"]?.ToString());
        var detail = await Json(await Get($"/api/products/{id}", token));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, detail.GetProperty("imageUrl").ValueKind);
    }

    [Fact]
    public async Task Permissions_and_store_isolation()
    {
        var id = await FirstProductId();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Put(id, Png(50, 50), "a.png", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Put(id, Png(50, 50), "a.png", await TokenForStoreAsync("nv1", "TH01"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(id, Png(50, 50), "a.png", await TokenForStoreAsync("nv2", "TH01"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get($"/api/products/{id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get($"/api/products/{id}/image", await TokenForStoreAsync("nv1", "TH01"))).StatusCode);

        var b = await TokenForStoreAsync("admin", "TH02");
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/products/{id}/image", b)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Put(id, Png(50, 50), "a.png", b)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/api/products/{id}/image", null, b)).StatusCode);
    }
}
