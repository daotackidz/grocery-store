using System.Net.Http.Json;
using System.Text.Json;
using FluentValidation;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GroceryStore.Api.Tests.Support;

public sealed class TestApp(string connectionString, bool seed, IDictionary<string, string?>? extra = null) : WebApplicationFactory<Program>
{
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "grocery-test-" + Guid.NewGuid().ToString("N"));
    public const string JwtKey = "test-signing-key-0123456789-abcdefghijklmnop";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = connectionString,
                ["Database:Migrate"] = "true",
                ["Seed:Dev"] = seed ? "true" : "false",
                ["Jwt:Key"] = JwtKey,
                ["Storage:RootPath"] = StorageRoot,
            });
            if (extra is not null) config.AddInMemoryCollection(extra);
        });
        builder.ConfigureServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(TestController).Assembly);
            services.AddValidatorsFromAssemblyContaining<TestController>();
        });
    }
}

/// <summary>Nền cho test API: mỗi lớp test có database riêng (migrate + seed dev) trên container dùng chung.</summary>
public abstract class ApiTestBase(PostgresFixture pg, bool seed = true) : IAsyncLifetime
{
    protected TestApp App = null!;
    protected string ConnectionString = null!;
    protected HttpClient Client = null!;
    protected virtual IDictionary<string, string?>? ExtraConfig => null;

    public async Task InitializeAsync()
    {
        ConnectionString = await pg.CreateDatabaseAsync();
        App = new TestApp(ConnectionString, seed, ExtraConfig);
        Client = App.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await App.DisposeAsync();
    }

    protected async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? token = null,
        string client = "Web", string? correlationId = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (client.Length > 0) request.Headers.Add("X-Client", client);
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        if (correlationId is not null) request.Headers.Add("X-Correlation-Id", correlationId);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await Client.SendAsync(request);
    }

    protected Task<HttpResponseMessage> Get(string path, string? token = null, string? correlationId = null) =>
        Send(HttpMethod.Get, path, null, token, correlationId: correlationId);

    protected Task<HttpResponseMessage> Post(string path, object? body, string? token = null, string client = "Web", string? correlationId = null) =>
        Send(HttpMethod.Post, path, body ?? new { }, token, client, correlationId);

    protected async Task<AuthResponse> LoginAsync(string username, string password = DevSeeder.Password, string client = "Web")
    {
        var response = await Post("/api/auth/login", new { username, password }, client: client);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    protected static async Task<ApiProblem> Problem(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<ApiProblem>())!;
    }

    protected async Task<AppDbContext> NewDbAsync(Action<AppDbContext>? configure = null)
    {
        var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AllowAnyStore = true;
        configure?.Invoke(db);
        await Task.CompletedTask;
        return db;
    }

    protected async Task<long> StoreIdAsync(string code)
    {
        await using var db = await NewDbAsync();
        return await db.Stores.Where(s => s.StoreCode == code).Select(s => s.Id).SingleAsync();
    }

    protected async Task<Store> CreateStoreAsync(string code, bool active = true)
    {
        await using var db = await NewDbAsync();
        var store = new Store { StoreCode = code, Name = "Cửa hàng " + code, IsActive = active };
        db.Stores.Add(store);
        await db.SaveChangesAsync();
        return store;
    }

    protected async Task<User> CreateUserAsync(string username, UserRole role, long? storeId = null, string password = DevSeeder.Password,
        UserStatus status = UserStatus.Active, params long[] assignedStores)
    {
        await using var db = await NewDbAsync();
        var user = new User
        {
            Username = username, Email = role == UserRole.Staff ? null : username + "@example.test", FullName = "Test " + username,
            Role = role, StoreId = storeId, Status = status, MustChangePassword = false,
        };
        user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        foreach (var s in assignedStores) db.UserStores.Add(new UserStore { UserId = user.Id, StoreId = s });
        await db.SaveChangesAsync();
        return user;
    }

    /// <summary>Tạo access token hợp lệ (ký bằng khóa của app test) cho user, kể cả với cửa hàng tùy ý.</summary>
    protected async Task<string> TokenAsync(string username, long? storeId)
    {
        await using var db = await NewDbAsync();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Username == username);
        return App.Services.GetRequiredService<TokenService>().CreateAccessToken(user, storeId).Token;
    }

    protected async Task<string> TokenForStoreAsync(string username, string storeCode) =>
        await TokenAsync(username, await StoreIdAsync(storeCode));

    protected async Task<T> Scalar<T>(string sql, params (string, object?)[] args)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        var result = await cmd.ExecuteScalarAsync();
        return result is null or DBNull ? default! : (T)Convert.ChangeType(result, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
    }

    protected async Task Exec(string sql, params (string, object?)[] args) => await Scalar<object>(sql, args);

    protected async Task FlushAuditAsync() => await App.Services.GetRequiredService<AuditWriter>().FlushAsync();

    /// <summary>Đọc các dòng audit của một request theo X-Correlation-Id (sau khi đã ghi xong).</summary>
    protected async Task<List<Dictionary<string, object?>>> AuditRowsAsync(string correlationId)
    {
        await FlushAuditAsync();
        return await RowsAsync("select * from audit_logs where correlation_id = @c order by id", ("c", correlationId));
    }

    protected async Task<List<Dictionary<string, object?>>> RowsAsync(string sql, params (string, object?)[] args)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<Dictionary<string, object?>>();
        while (await reader.ReadAsync())
            rows.Add(Enumerable.Range(0, reader.FieldCount).ToDictionary(i => reader.GetName(i), i => reader.IsDBNull(i) ? null : reader.GetValue(i)));
        return rows;
    }

    protected static string NewCorrelationId() => Guid.NewGuid().ToString();

    protected static async Task<JsonElement> Json(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>());
}
