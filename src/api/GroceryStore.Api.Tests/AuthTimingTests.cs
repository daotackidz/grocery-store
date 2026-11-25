using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit.Abstractions;

namespace GroceryStore.Api.Tests;

public class CountingHasher : IPasswordHasher<User>
{
    private readonly PasswordHasher<User> _inner = new();
    public int Verifications;
    public string HashPassword(User user, string password) => _inner.HashPassword(user, password);
    public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
    {
        Interlocked.Increment(ref Verifications);
        return _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}

[Collection("pg")]
public class AuthTimingTests(PostgresFixture pg, ITestOutputHelper output) : ApiTestBase(pg)
{
    private (HttpClient, CountingHasher) Spy()
    {
        var spy = new CountingHasher();
        var factory = App.WithWebHostBuilder(b => b.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<IPasswordHasher<User>>(spy))));
        return (factory.CreateClient(), spy);
    }

    private static async Task<HttpResponseMessage> Login(HttpClient c, string user)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new { username = user, password = "Sai@12345" }) };
        request.Headers.Add("X-Client", "App");
        return await c.SendAsync(request);
    }

    [Fact]
    public async Task Login_with_unknown_username_still_verifies_a_dummy_hash()
    {
        var (client, spy) = Spy();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, "khongco")).StatusCode);
        Assert.Equal(1, spy.Verifications);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, "nv1")).StatusCode);
        Assert.Equal(2, spy.Verifications);
    }

    [Fact]
    public async Task Unknown_and_known_username_take_similar_time()
    {
        await Login(Client, "nv1");
        await Login(Client, "khongco"); // khởi động nguội
        double known = 0, unknown = 0;
        for (var i = 0; i < 10; i++)
        {
            await Exec("update users set failed_login_count = 0, lockout_until = null"); // tránh khóa tạm sau 5 lần sai
            var sw = Stopwatch.StartNew();
            await Login(Client, "nv1");
            known += sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            await Login(Client, "khongco");
            unknown += sw.Elapsed.TotalMilliseconds;
        }
        output.WriteLine($"nv1 avg {known / 10:F1} ms, khongco avg {unknown / 10:F1} ms, diff {Math.Abs(known - unknown) / 10:F1} ms");
        Assert.True(Math.Abs(known - unknown) / 10 < 15);
    }
}
