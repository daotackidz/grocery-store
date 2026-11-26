using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using GroceryStore.Api.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;
using GroceryStore.Api.Tests.Support;
using Testcontainers.Azurite;

namespace GroceryStore.Api.Tests;

public class AzuriteFixture : IAsyncLifetime
{
    private readonly AzuriteContainer _container = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:latest").WithCommand("--skipApiVersionCheck").Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

public abstract class ImageStorageContract
{
    protected abstract IImageStorage Storage { get; }

    private static string NewKey() => $"1/2/{Guid.NewGuid():N}.jpg";

    [Fact]
    public async Task Save_then_read_returns_same_bytes()
    {
        var key = NewKey();
        var bytes = new byte[] { 1, 2, 3, 250, 0, 9 };
        await Storage.SaveAsync(key, bytes, "image/jpeg", default);

        await using var stream = await Storage.OpenReadAsync(key, default);
        Assert.NotNull(stream);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        Assert.Equal(bytes, ms.ToArray());
    }

    [Fact]
    public async Task Read_missing_key_returns_null()
        => Assert.Null(await Storage.OpenReadAsync(NewKey(), default));

    [Fact]
    public async Task Delete_then_read_returns_null()
    {
        var key = NewKey();
        await Storage.SaveAsync(key, [1, 2, 3], "image/jpeg", default);
        await Storage.DeleteAsync(key, default);
        Assert.Null(await Storage.OpenReadAsync(key, default));
    }

    [Fact]
    public async Task Delete_missing_key_does_not_throw()
        => await Storage.DeleteAsync(NewKey(), default);

    [Fact]
    public async Task Deleting_one_key_keeps_other_keys()
    {
        var (a, b) = (NewKey(), NewKey());
        await Storage.SaveAsync(a, [1], "image/jpeg", default);
        await Storage.SaveAsync(b, [2], "image/jpeg", default);
        await Storage.DeleteAsync(a, default);
        await using var stream = await Storage.OpenReadAsync(b, default);
        Assert.NotNull(stream);
    }
}

public class DiskImageStorageTests : ImageStorageContract, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "grocery-img-" + Guid.NewGuid().ToString("N"));
    private IImageStorage? storage;

    protected override IImageStorage Storage => storage ??= new DiskImageStorage(root);

    [Fact]
    public async Task Key_escaping_root_is_rejected()
        => await Assert.ThrowsAsync<GroceryStore.Api.Infrastructure.ApiException>(() => Storage.OpenReadAsync("../outside.jpg", default));

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

public class AzureImageStorageTests(AzuriteFixture azurite) : ImageStorageContract, IClassFixture<AzuriteFixture>
{
    private const string ContainerName = "product-images";
    private IImageStorage? storage;

    protected override IImageStorage Storage => storage ??= new AzureImageStorage(azurite.ConnectionString, ContainerName);

    [Fact]
    public async Task Container_is_created_private()
    {
        _ = Storage;
        var container = new BlobContainerClient(azurite.ConnectionString, ContainerName);
        var props = await container.GetPropertiesAsync();
        Assert.Equal(PublicAccessType.None, props.Value.PublicAccess ?? PublicAccessType.None);
    }

    [Fact]
    public async Task Read_url_is_time_limited_sas()
    {
        var key = $"1/2/{Guid.NewGuid():N}.jpg";
        await Storage.SaveAsync(key, [7, 7], "image/jpeg", default);
        var url = Storage.GetReadLink(key, TimeSpan.FromMinutes(5))?.Url;
        Assert.NotNull(url);
        Assert.Contains("sig=", url.Query);
        using var http = new HttpClient();
        Assert.Equal([7, 7], await http.GetByteArrayAsync(url));
    }
}

[Collection("pg")]
public class ImageStorageSelectionTests(PostgresFixture pg) : ApiTestBase(pg, seed: false)
{
    [Fact]
    public void Without_azure_connection_string_uses_disk_storage()
        => Assert.IsType<DiskImageStorage>(App.Services.GetRequiredService<IImageStorage>());
}
