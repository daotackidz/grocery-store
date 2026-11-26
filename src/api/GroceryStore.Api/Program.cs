using System.Text.Json.Serialization;
using FluentValidation;
using GroceryStore.Api.Data;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Infrastructure.Storage;
using GroceryStore.Api.Infrastructure.Audit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(o =>
    {
        o.Filters.Add<ValidationFilter>();
        o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(o =>
    {
        o.SuppressMapClientErrors = true;
        o.InvalidModelStateResponseFactory = _ => new ProblemResult("BAD_REQUEST");
    });
builder.Services.AddOpenApi();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHttpContextAccessor();

// Đọc cấu hình trễ (sau Build) để test ghi đè được connection string/khóa JWT.
builder.Services.AddSingleton(sp => NpgsqlDataSource.Create(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")!));
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>()).UseSnakeCaseNamingConvention());
builder.Services.AddSingleton<IImageStorage>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var azure = config["Storage:Azure:ConnectionString"];
    return string.IsNullOrWhiteSpace(azure)
        ? new DiskImageStorage(config["Storage:RootPath"] ?? "./storage/product-images")
        : new AzureImageStorage(azure, config["Storage:Azure:Container"] ?? "product-images",
            TimeSpan.FromSeconds(config.GetValue("Storage:Azure:SasRoundSeconds", 120)));
});
builder.Services.AddSingleton<GroceryStore.Api.Features.Products.ImageLinks>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<ICurrentStore>(sp => sp.GetRequiredService<CurrentUser>());
builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUser>());

builder.Services.AddOptions<JwtOptions>().BindConfiguration("Jwt");
builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearer>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddAuthorization();

builder.Services.AddScoped<AuditContext>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<GroceryStore.Api.Features.Account.AccountService>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Identity.IPasswordHasher<GroceryStore.Api.Domain.User>, Microsoft.AspNetCore.Identity.PasswordHasher<GroceryStore.Api.Domain.User>>();
builder.Services.AddSingleton<AuditWriter>();
builder.Services.AddSingleton<IAuditWriter>(sp => sp.GetRequiredService<AuditWriter>());

// Thứ tự đăng ký = thứ tự khởi động: migrate trước, rồi mới ghi audit/tạo partition.
builder.Services.AddHostedService<DatabaseInitializer>();
builder.Services.AddHostedService<AuditBackgroundService>();
builder.Services.AddSingleton<AuditPartitionService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<AuditPartitionService>());

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseRouting();
app.UseMiddleware<AuditMiddleware>();
app.UseExceptionHandler(_ => { });
app.UseStatusCodePages(ctx => ProblemWriter.WriteAsync(ctx.HttpContext,
    ctx.HttpContext.Response.StatusCode, ErrorCatalog.FromStatus(ctx.HttpContext.Response.StatusCode)));
app.UseMiddleware<ClientHeaderMiddleware>();
app.MapOpenApi();
app.MapScalarApiReference();
app.UseAuthentication();
app.UseMiddleware<SessionValidationMiddleware>();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
