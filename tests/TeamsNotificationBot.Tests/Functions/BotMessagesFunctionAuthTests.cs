using System.Security.Claims;
using System.Text;
using Microsoft.Agents.Authentication;
using Microsoft.Agents.Builder;
using Microsoft.Agents.Hosting.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Moq;
using TeamsNotificationBot.Functions;
using TeamsNotificationBot.Helpers;
using TeamsNotificationBot.Tests.Helpers;
using Xunit;

namespace TeamsNotificationBot.Tests.Functions;

/// <summary>
/// The bot endpoint with the real pieces Program.cs wires: the app's JwtBearer scheme
/// (AspNetExtensions), the M365 Agents SDK's CloudAdapter with its background turn queue, and the
/// OutboundHostValidator read from configuration. Only the signing keys are the test's own
/// (<see cref="TestBotFrameworkTokens"/>), and the agent records the turns that reach it.
/// <para>
/// These guard the SDK boundary across upgrades: whether a turn runs is decided by the app before
/// the adapter is called, and the identity the adapter hands the turn must be the validated one.
/// The 1.8 adapter decoded an unvalidated bearer token when nothing had authenticated the request;
/// 1.10 trusts only the identity the host established.
/// </para>
/// </summary>
public sealed class BotMessagesFunctionAuthTests : IAsyncLifetime
{
    private const string BotAppId = "11111111-2222-3333-4444-555555555555";
    private const string TenantId = "66666666-7777-8888-9999-000000000000";

    private readonly TestBotFrameworkTokens _tokens = new();
    // A second issuer with its own metadata and keys, standing in for Entra ID.
    private readonly TestBotFrameworkTokens _entra = new();
    private readonly RecordingAgent _agent = new();
    private readonly RecordingLoggerProvider _logs = new();
    private ServiceProvider _provider = null!;
    private List<IHostedService> _hosted = [];

    public ValueTask InitializeAsync() => StartAsync(authConfigured: true);

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _tokens.Dispose();
        _entra.Dispose();
    }

    private async ValueTask StartAsync(bool authConfigured)
    {
        var config = ProductionAppSettingsTests.Load();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        // As Program.cs filters them, and with the appsettings.json levels in case the host applies them.
        services.AddLogging(logging => logging
            .SetMinimumLevel(LogLevel.Trace)
            .AddConfiguration(config.GetSection("Logging"))
            .AddProvider(_logs));
        services.Configure<LoggerFilterOptions>(LogFilters.Apply);
        // As Program.cs registers it: the adapter checks activity service URLs against the
        // configured hosts, HTTPS only, and against the token's serviceurl claim.
        services.AddSingleton<IOutboundHostValidator>(ServiceUrlValidator.FromConfiguration(config));
        services.AddHttpClient();
        services.AddSingleton(Mock.Of<IConnections>());
        services.AddSingleton<IChannelServiceClientFactory, RestChannelServiceClientFactory>();
        services.AddCloudAdapter();
        services.AddSingleton<IAgent>(_agent);

        if (authConfigured)
        {
            services.AddAgentAspNetAuthentication(new AspNetExtensions.TokenValidationOptions
            {
                Audiences = [BotAppId],
                TenantId = TenantId,
                // The issuers the deployed app accepts, from its appsettings.json.
                ValidIssuers = ProductionAppSettingsTests.Load()
                    .GetSection("TokenValidation:ValidIssuers").Get<List<string>>(),
                AzureBotServiceOpenIdMetadataUrl = _tokens.MetadataUrl,
                OpenIdMetadataUrl = _entra.MetadataUrl,
                DocumentRetriever = new EitherRetriever(_tokens, _entra),
            });
        }

        _provider = services.BuildServiceProvider();
        _hosted = _provider.GetServices<IHostedService>().ToList();
        foreach (var service in _hosted)
            await service.StartAsync(CancellationToken.None);
    }

    private async ValueTask StopAsync()
    {
        foreach (var service in _hosted)
            await service.StopAsync(CancellationToken.None);
        await _provider.DisposeAsync();
    }

    private async Task<(IActionResult Result, HttpContext Context)> PostAsync(
        string? authorization, string serviceUrl = TestBotFrameworkTokens.TeamsServiceUrl,
        IAgentHttpAdapter? adapter = null)
    {
        var context = new DefaultHttpContext { RequestServices = _provider.CreateScope().ServiceProvider };
        context.Response.Body = new MemoryStream();
        var request = context.Request;
        request.Method = "POST";
        request.Path = "/api/messages";
        request.ContentType = "application/json";
        if (authorization != null)
            request.Headers.Authorization = authorization;

        var body = Encoding.UTF8.GetBytes($$"""
            {
              "type": "message",
              "id": "activity-1",
              "text": "help",
              "channelId": "msteams",
              "serviceUrl": "{{serviceUrl}}",
              "from": { "id": "29:user", "aadObjectId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee" },
              "recipient": { "id": "28:{{BotAppId}}" },
              "conversation": { "id": "a:conversation", "conversationType": "personal", "tenantId": "{{TenantId}}" },
              "channelData": { "tenant": { "id": "{{TenantId}}" } }
            }
            """);
        request.Body = new MemoryStream(body);
        request.ContentLength = body.Length;

        var function = new BotMessagesFunction(
            adapter ?? _provider.GetRequiredService<IAgentHttpAdapter>(), _agent, NullLogger<BotMessagesFunction>.Instance);
        var result = await function.Run(request);
        return (result, context);
    }

    private async Task AssertRejectedAsync(string? authorization)
    {
        var (result, _) = await PostAsync(authorization);

        Assert.IsType<UnauthorizedResult>(result);
        await _agent.AssertNoTurnAsync();
    }

    [Fact]
    public async Task ValidBotFrameworkToken_RunsTheTurn_WithTheValidatedIdentity()
    {
        var (result, context) = await PostAsync("Bearer " + _tokens.Create(BotAppId));

        Assert.IsType<EmptyResult>(result);
        Assert.Equal(StatusCodes.Status202Accepted, context.Response.StatusCode);

        var turn = await _agent.WaitForTurnAsync();
        Assert.True(turn.Identity.IsAuthenticated);
        Assert.Equal(BotAppId, turn.Identity.FindFirst("aud")?.Value);
        Assert.Equal(TestBotFrameworkTokens.BotFrameworkIssuer, turn.Identity.FindFirst("iss")?.Value);
        Assert.Equal("help", turn.Text);
    }

    [Fact]
    public async Task AdapterFailure_IsLeftToTheHost_NotReturnedToTheCaller()
    {
        // The endpoint is anonymous: a 500 built here once carried the exception's message back to
        // whoever called. The Functions host logs an escaped exception and answers a bare 500.
        var adapter = new Mock<IAgentHttpAdapter>();
        adapter.Setup(a => a.ProcessAsync(It.IsAny<HttpRequest>(), It.IsAny<HttpResponse>(), It.IsAny<IAgent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("internal detail"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => PostAsync("Bearer " + _tokens.Create(BotAppId), adapter: adapter.Object));

        Assert.Equal("internal detail", ex.Message);
    }

    [Theory]
    [InlineData("forged")]
    [InlineData("malformed")]
    public async Task RejectedToken_IsNotLoggedWithAnException(string kind)
    {
        // Application Insights turns every log entry that carries an exception into an exception
        // record, and JwtBearerHandler logs each token it rejects with one. A forged request must
        // cost a warning (BotMessagesFunction's), not an exception.
        var token = kind == "forged"
            ? _entra.Create(BotAppId, issuer: "https://login.microsoftonline.com/" + TenantId + "/v2.0")
            : "abc.def.ghi";

        var (result, _) = await PostAsync("Bearer " + token);

        Assert.IsType<UnauthorizedResult>(result);
        Assert.DoesNotContain(_logs.Entries, e => e.Exception != null);
    }

    [Fact]
    public async Task AcceptedToken_IsLogged_WithItsIssuer()
    {
        // The positive control for the test above: the scheme's own log lines are captured.
        await PostAsync("Bearer " + _tokens.Create(BotAppId));
        await _agent.WaitForTurnAsync();

        Assert.Contains(_logs.Entries, e => e.Message.StartsWith(
            "JWT validated: issuer=" + TestBotFrameworkTokens.BotFrameworkIssuer, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConcurrentTokensFromAnotherIssuer_DoNotMakeGenuineTokensFail()
    {
        // The sample's OnMessageReceived picked the signing keys per request by writing the
        // unvalidated token's issuer into the scheme's shared options, so a concurrent token from
        // another issuer could make a genuine one be checked against the wrong keys.
        const int pairs = 200;
        var genuine = _tokens.Create(BotAppId);
        var other = _entra.Create(BotAppId, issuer: "https://login.microsoftonline.com/" + TenantId + "/v2.0");

        var requests = Enumerable.Range(0, pairs * 2)
            .Select(i => Task.Run(async () =>
            {
                var isGenuine = i % 2 == 0;
                var (result, _) = await PostAsync("Bearer " + (isGenuine ? genuine : other));
                return (isGenuine, rejected: result is UnauthorizedResult);
            }))
            .ToList();
        var results = await Task.WhenAll(requests);

        Assert.DoesNotContain(results, r => r.isGenuine && r.rejected);
        Assert.All(results.Where(r => !r.isGenuine), r => Assert.True(r.rejected));
    }

    [Fact]
    public Task NoAuthorizationHeader_IsRejected() => AssertRejectedAsync(null);

    [Fact]
    public Task EmptyAuthorizationHeader_IsRejected() => AssertRejectedAsync("");

    [Fact]
    public Task UnsignedToken_IsRejected() =>
        AssertRejectedAsync("Bearer " + TestBotFrameworkTokens.Unsigned(BotAppId));

    [Fact]
    public Task TokenSignedWithAnotherKey_IsRejected()
    {
        using var otherKey = System.Security.Cryptography.RSA.Create(2048);
        return AssertRejectedAsync("Bearer " + _tokens.Create(
            BotAppId, signingKey: new RsaSecurityKey(otherKey) { KeyId = _tokens.SigningKey.KeyId }));
    }

    [Fact]
    public Task ExpiredToken_IsRejected() =>
        AssertRejectedAsync("Bearer " + _tokens.Create(BotAppId, expires: DateTime.UtcNow.AddMinutes(-10)));

    [Fact]
    public Task TokenForAnotherBot_IsRejected() =>
        AssertRejectedAsync("Bearer " + _tokens.Create("99999999-9999-9999-9999-999999999999"));

    [Fact]
    public Task TokenFromAnUntrustedIssuer_IsRejected() =>
        AssertRejectedAsync("Bearer " + _tokens.Create(BotAppId, issuer: "https://issuer.example.com"));

    // Entra issues an app-only token for the bot's app ID to any app or managed identity in the
    // tenant. Teams only ever sends Bot Connector tokens, so the tenant's issuers must not pass.
    [Theory]
    [InlineData("https://login.microsoftonline.com/" + TenantId + "/v2.0")]
    [InlineData("https://sts.windows.net/" + TenantId + "/")]
    public Task TokenIssuedByTheTenant_IsRejected(string issuer) =>
        AssertRejectedAsync("Bearer " + _tokens.Create(BotAppId, issuer: issuer));

    [Theory]
    [InlineData("https://login.microsoftonline.com/d6d49420-f39b-4df7-a1dc-d59a935871db/v2.0")]
    [InlineData("https://sts.windows.net/f8cdef31-a31e-4b4a-93e4-5f571e91255a/")]
    public Task TokenIssuedByAnotherMicrosoftTenant_IsRejected(string issuer) =>
        AssertRejectedAsync("Bearer " + _tokens.Create(BotAppId, issuer: issuer));

    [Theory]
    [InlineData("Bearer abc.def.ghi")]
    [InlineData("Bearer not-a-jwt")]
    [InlineData("Bearer abc.def")]
    public Task MalformedToken_IsRejected_NotAServerError(string authorization) =>
        AssertRejectedAsync(authorization);

    [Fact]
    public Task NonBearerScheme_IsRejected() =>
        AssertRejectedAsync("Basic dXNlcjpwYXNz");

    [Fact]
    public async Task ValidToken_ForAServiceUrlOnAnotherHost_DoesNotRunTheTurn()
    {
        // The token's serviceurl claim is Teams; the activity asks the bot to answer elsewhere.
        var (_, context) = await PostAsync(
            "Bearer " + _tokens.Create(BotAppId), serviceUrl: "https://attacker.example.com/");

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        await _agent.AssertNoTurnAsync();
    }

    [Fact]
    public async Task ValidToken_WhoseServiceUrlIsNotAMicrosoftHost_DoesNotRunTheTurn()
    {
        const string elsewhere = "https://attacker.example.com/";
        var (_, context) = await PostAsync(
            "Bearer " + _tokens.Create(BotAppId, serviceUrl: elsewhere), serviceUrl: elsewhere);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        await _agent.AssertNoTurnAsync();
    }

    [Theory]
    [InlineData("http://smba.trafficmanager.net/emea/")] // the bot would answer with its token in clear text
    [InlineData("https://account.blob.core.windows.net/")] // a host the SDK's 1.8 defaults allow
    public async Task ValidToken_ForAServiceUrlThatIsNotHttpsOnTeams_DoesNotRunTheTurn(string serviceUrl)
    {
        var (_, context) = await PostAsync(
            "Bearer " + _tokens.Create(BotAppId, serviceUrl: serviceUrl), serviceUrl: serviceUrl);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        await _agent.AssertNoTurnAsync();
    }

    [Fact]
    public async Task TokenValidationNotConfigured_RejectsEveryRequest()
    {
        await StopAsync();
        await StartAsync(authConfigured: false);

        await AssertRejectedAsync("Bearer " + _tokens.Create(BotAppId));
    }

    /// <summary>Serves both issuers' metadata, as the network would.</summary>
    private sealed class EitherRetriever(TestBotFrameworkTokens first, TestBotFrameworkTokens second)
        : Microsoft.IdentityModel.Protocols.IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel) =>
            address.Contains(new Uri(first.MetadataUrl).Segments[1], StringComparison.Ordinal)
                ? first.Retriever.GetDocumentAsync(address, cancel)
                : second.Retriever.GetDocumentAsync(address, cancel);
    }

    /// <summary>Records the turns the adapter runs.</summary>
    private sealed class RecordingAgent : IAgent
    {
        private readonly TaskCompletionSource<Turn> _turn = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task OnTurnAsync(ITurnContext turnContext, CancellationToken cancellationToken = default)
        {
            _turn.TrySetResult(new Turn(turnContext.Identity, turnContext.Activity.Text));
            return Task.CompletedTask;
        }

        public async Task<Turn> WaitForTurnAsync() =>
            await _turn.Task.WaitAsync(TimeSpan.FromSeconds(10));

        public async Task AssertNoTurnAsync()
        {
            // Message turns run on the adapter's background queue: give one that was queued time to start.
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            Assert.False(_turn.Task.IsCompleted, "The agent ran a turn for a request that should have been rejected.");
        }
    }

    private sealed record Turn(ClaimsIdentity Identity, string? Text);

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public System.Collections.Concurrent.ConcurrentQueue<(string Category, LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

        public void Dispose() { }

        private sealed class Logger(RecordingLoggerProvider owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                owner.Entries.Enqueue((category, logLevel, formatter(state, exception), exception));
        }
    }
}
