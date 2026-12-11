using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Tokens;

namespace TeamsNotificationBot.Tests.Helpers;

/// <summary>
/// A stand-in for Azure Bot Service's token issuer: an RSA signing key, the OpenID metadata and
/// key set that publish it, and tokens signed with it. Hand <see cref="Retriever"/> to
/// <c>TokenValidationOptions.DocumentRetriever</c> and point both metadata URLs at
/// <see cref="MetadataUrl"/>, and the app's real JwtBearer validation runs against these keys
/// without network access.
/// </summary>
public sealed class TestBotFrameworkTokens : IDisposable
{
    public const string BotFrameworkIssuer = "https://api.botframework.com";
    public const string TeamsServiceUrl = "https://smba.trafficmanager.net/emea/";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly string _keyId = Guid.NewGuid().ToString("N");

    public TestBotFrameworkTokens()
    {
        // Unique per instance: AspNetExtensions caches configuration managers by metadata URL for
        // the life of the process, so a reused URL would serve another instance's key.
        var id = Guid.NewGuid().ToString("N");
        MetadataUrl = $"https://login.test.invalid/{id}/.well-known/openidconfiguration";
        KeysUrl = $"https://login.test.invalid/{id}/keys";
        SigningKey = new RsaSecurityKey(_rsa) { KeyId = _keyId };
        Retriever = new InMemoryRetriever(this);
    }

    public string MetadataUrl { get; }
    public string KeysUrl { get; }
    public RsaSecurityKey SigningKey { get; }
    public IDocumentRetriever Retriever { get; }

    /// <summary>A token as Azure Bot Service sends it to a bot, signed with the published key.</summary>
    public string Create(
        string audience,
        string issuer = BotFrameworkIssuer,
        string? serviceUrl = TeamsServiceUrl,
        DateTime? expires = null,
        SecurityKey? signingKey = null)
    {
        var now = DateTime.UtcNow;
        var expiry = expires ?? now.AddMinutes(30);
        var claims = new List<Claim>();
        if (serviceUrl != null)
            claims.Add(new Claim("serviceurl", serviceUrl));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = expiry.AddMinutes(-60),
            NotBefore = expiry.AddMinutes(-60),
            Expires = expiry,
            SigningCredentials = new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.RsaSha256),
        });
    }

    /// <summary>A token with the right claims and no signature at all (<c>alg: none</c>).</summary>
    public static string Unsigned(string audience, string serviceUrl = TeamsServiceUrl)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var payload = Base64UrlEncoder.Encode(JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["iss"] = BotFrameworkIssuer,
            ["aud"] = audience,
            ["serviceurl"] = serviceUrl,
            ["nbf"] = now - 60,
            ["exp"] = now + 3600,
        }));
        return $"{header}.{payload}.";
    }

    public void Dispose() => _rsa.Dispose();

    private sealed class InMemoryRetriever(TestBotFrameworkTokens owner) : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
        {
            if (address == owner.MetadataUrl)
            {
                return Task.FromResult(JsonSerializer.Serialize(new Dictionary<string, object>
                {
                    ["issuer"] = BotFrameworkIssuer,
                    ["jwks_uri"] = owner.KeysUrl,
                    ["id_token_signing_alg_values_supported"] = new[] { "RS256" },
                }));
            }

            if (address == owner.KeysUrl)
            {
                var parameters = owner._rsa.ExportParameters(includePrivateParameters: false);
                return Task.FromResult(JsonSerializer.Serialize(new
                {
                    keys = new[]
                    {
                        new
                        {
                            kty = "RSA",
                            use = "sig",
                            kid = owner._keyId,
                            n = Base64UrlEncoder.Encode(parameters.Modulus),
                            e = Base64UrlEncoder.Encode(parameters.Exponent),
                        },
                    },
                }));
            }

            throw new InvalidOperationException($"Unexpected metadata request: {address}");
        }
    }
}
