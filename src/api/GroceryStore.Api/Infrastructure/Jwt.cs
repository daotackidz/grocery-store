using System.Security.Cryptography;
using System.Text;
using GroceryStore.Api.Domain;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GroceryStore.Api.Infrastructure;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "GroceryStore";
    public string Audience { get; set; } = "GroceryStore.Clients";
    public int AccessMinutes { get; set; } = 15;
    public int RefreshDays { get; set; } = 30;
}

public class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _o = options.Value;

    public (string Token, int ExpiresInSeconds) CreateAccessToken(User user, long? storeId)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["role"] = user.Role.ToString(),
            ["username"] = user.Username,
            ["ver"] = user.TokenVersion,
            ["jti"] = Guid.NewGuid().ToString(),
        };
        if (storeId is not null) claims["store_id"] = storeId.Value.ToString();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _o.Issuer,
            Audience = _o.Audience,
            Claims = claims,
            Expires = DateTime.UtcNow.AddMinutes(_o.AccessMinutes),
            SigningCredentials = new SigningCredentials(SigningKey(_o), SecurityAlgorithms.HmacSha256),
        });
        return (token, _o.AccessMinutes * 60);
    }

    public static SymmetricSecurityKey SigningKey(JwtOptions o) => new(Encoding.UTF8.GetBytes(o.Key));

    public static string NewRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
        .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

public class ConfigureJwtBearer(IOptions<JwtOptions> options) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(JwtBearerOptions o) => Configure(JwtBearerDefaults.AuthenticationScheme, o);

    public void Configure(string? name, JwtBearerOptions o)
    {
        var jwt = options.Value;
        if (jwt.Key.Length < 32) throw new InvalidOperationException("Jwt:Key phải có ít nhất 32 ký tự.");
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = TokenService.SigningKey(jwt),
            ClockSkew = TimeSpan.FromSeconds(10),
            RoleClaimType = "role",
            NameClaimType = "sub",
        };
        o.Events = new JwtBearerEvents
        {
            OnChallenge = ctx =>
            {
                ctx.HandleResponse();
                return ProblemWriter.WriteAsync(ctx.HttpContext, "UNAUTHENTICATED");
            },
            OnForbidden = ctx => ProblemWriter.WriteAsync(ctx.HttpContext, "FORBIDDEN"),
        };
    }
}
