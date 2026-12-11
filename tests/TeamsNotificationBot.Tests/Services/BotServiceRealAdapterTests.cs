using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Microsoft.Agents.Authentication;
using Microsoft.Agents.Builder;
using Microsoft.Agents.Core.Models;
using Microsoft.Agents.Hosting.AspNetCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using TeamsNotificationBot.Models;
using TeamsNotificationBot.Helpers;
using TeamsNotificationBot.Services;
using TeamsNotificationBot.Tests.Helpers;
using Xunit;

namespace TeamsNotificationBot.Tests.Services;

/// <summary>
/// Proactive sends through the M365 Agents SDK's real CloudAdapter and connector client, down to
/// the HTTP request Teams would receive. Only the token provider and the network are stubbed.
/// <para>
/// <see cref="BotServiceSendTests"/> mock the adapter and imitate it (<see cref="ProactiveTurns"/>);
/// these check that the imitation still matches the SDK: that a send Teams refuses reaches the
/// caller instead of being posted into the conversation by the adapter's turn-error handler, that
/// a 429 surfaces in a shape <c>ThrottleRetry</c> recognizes, and that sends to Teams still go out
/// with outbound host validation on. Run them after every Microsoft.Agents bump.
/// </para>
/// </summary>
// Joins the "Azurite" collection only to serialize with the classes that set
// TEAMS_INTEGRATION_DISABLED and BotAppId, which BotService's constructor captures.
[Collection("Azurite")]
public sealed class BotServiceRealAdapterTests : IAsyncLifetime
{
    private const string BotAppId = "11111111-2222-3333-4444-555555555555";
    private const string Channel = "19:channel@thread.tacv2";
    private const string Token = "test-bot-token";

    private readonly StubTeams _teams = new();
    private readonly Mock<TableClient> _tableClient = new();
    private readonly Mock<TableClient> _teamLookup = new();
    private readonly Mock<IConnections> _connections = new();
    private ServiceProvider _provider = null!;
    private List<IHostedService> _hosted = [];
    private string? _previousBotAppId;

    public async ValueTask InitializeAsync()
    {
        _previousBotAppId = Environment.GetEnvironmentVariable("BotAppId");
        Environment.SetEnvironmentVariable("BotAppId", BotAppId);
        Environment.SetEnvironmentVariable("TEAMS_INTEGRATION_DISABLED", null);

        var tokenProvider = new Mock<IAccessTokenProvider>();
        tokenProvider
            .Setup(p => p.GetAccessTokenAsync(It.IsAny<string>(), It.IsAny<IList<string>>(), It.IsAny<bool>()))
            .ReturnsAsync(Token);
        _connections.Setup(c => c.GetTokenProvider(It.IsAny<ClaimsIdentity>(), It.IsAny<string>())).Returns(tokenProvider.Object);
        _connections.Setup(c => c.GetTokenProvider(It.IsAny<ClaimsIdentity>(), It.IsAny<IActivity>())).Returns(tokenProvider.Object);
        _connections.Setup(c => c.GetDefaultConnection()).Returns(tokenProvider.Object);
        _connections.Setup(c => c.GetConnection(It.IsAny<string>())).Returns(tokenProvider.Object);

        var config = ProductionAppSettingsTests.Load();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddSingleton<IOutboundHostValidator>(ServiceUrlValidator.FromConfiguration(config));
        services.AddSingleton<IHttpClientFactory>(_teams);
        services.AddSingleton(_connections.Object);
        services.AddSingleton<IChannelServiceClientFactory, RestChannelServiceClientFactory>();
        services.AddCloudAdapter();
        _provider = services.BuildServiceProvider();
        _hosted = _provider.GetServices<IHostedService>().ToList();
        foreach (var service in _hosted)
            await service.StartAsync(CancellationToken.None);

        StoreReference("team-1", "channel-1", TestBotFrameworkTokens.TeamsServiceUrl);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var service in _hosted)
            await service.StopAsync(CancellationToken.None);
        await _provider.DisposeAsync();
        Environment.SetEnvironmentVariable("BotAppId", _previousBotAppId);
    }

    private BotService NewService() => new(
        _provider.GetRequiredService<CloudAdapter>(), _tableClient.Object, new ListLogger<BotService>(),
        _connections.Object, _teams, _teamLookup.Object, _provider.GetRequiredService<IOutboundHostValidator>());

    private void StoreReference(string pk, string rk, string serviceUrl)
    {
        var entity = new ConversationReferenceEntity
        {
            PartitionKey = pk,
            RowKey = rk,
            ConversationReference = JsonSerializer.Serialize(new ConversationReference
            {
                ServiceUrl = serviceUrl,
                ChannelId = "msteams",
                Agent = new ChannelAccount { Id = "28:" + BotAppId },
                Conversation = new ConversationAccount { Id = Channel, ConversationType = "channel", IsGroup = true },
            }),
        };
        _tableClient
            .Setup(t => t.GetEntityAsync<ConversationReferenceEntity>(pk, rk, null, default))
            .ReturnsAsync(Response.FromValue(entity, Mock.Of<Response>()));
    }

    [Fact]
    public async Task Send_PostsTheActivityToTeams_WithTheBotsToken()
    {
        _teams.Respond(HttpStatusCode.Created, """{"id":"activity-123"}""");

        var sent = await NewService().SendAsync("team-1", "channel-1", "text", "Hello");

        Assert.Equal("activity-123", sent.ActivityId);
        var request = Assert.Single(_teams.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        // A proactive turn's send is a reply to the turn's (generated) activity ID.
        Assert.StartsWith(
            $"https://smba.trafficmanager.net/emea/v3/conversations/{Uri.EscapeDataString(Channel)}/activities",
            request.Uri.GetLeftPart(UriPartial.Path), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Bearer " + Token, request.Authorization);
        var body = JsonDocument.Parse(request.Body).RootElement;
        Assert.Equal("Hello", body.GetProperty("text").GetString());
        // The stored channel reference has no user, so the post names no recipient: Teams has
        // accepted exactly this since the first release.
        Assert.False(body.TryGetProperty("recipient", out var recipient) && recipient.ValueKind != JsonValueKind.Null,
            $"Unexpected recipient: {recipient}");
    }

    [Fact]
    public async Task Send_TeamsRefuses_ReachesTheCaller_AndNothingIsPostedIntoTheConversation()
    {
        _teams.Respond(HttpStatusCode.Forbidden, """{"error":{"code":"BotNotInConversationRoster","message":"no"}}""");

        await Assert.ThrowsAnyAsync<Exception>(() => NewService().SendAsync("team-1", "channel-1", "text", "Hello"));

        // The adapter's default turn-error handler would post the exception's message as a second
        // activity; BotService.ContinueAsync keeps the failure away from it.
        Assert.Single(_teams.Requests);
    }

    [Fact]
    public async Task Send_Throttled_IsRetried()
    {
        _teams.Respond(HttpStatusCode.TooManyRequests, """{"error":{"code":"Throttled","message":"slow down"}}""");
        _teams.Respond(HttpStatusCode.Created, """{"id":"activity-123"}""");

        var sent = await NewService().SendAsync("team-1", "channel-1", "text", "Hello");

        Assert.Equal("activity-123", sent.ActivityId);
        Assert.Equal(2, _teams.Requests.Count);
    }

    [Fact]
    public async Task Update_PutsTheActivity_InTheConversationItWasPostedTo()
    {
        _teams.Respond(HttpStatusCode.OK, """{"id":"activity-root"}""");

        await NewService().UpdateAsync("team-1", "channel-1", Channel, "activity-root", "text", "Edited");

        var request = Assert.Single(_teams.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.EndsWith($"/v3/conversations/{Uri.EscapeDataString(Channel)}/activities/activity-root",
            request.Uri.GetLeftPart(UriPartial.Path), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Send_ToAStoredReferenceOutsideMicrosoft_SendsNothingThere()
    {
        // A reference stored from an activity that should never have been accepted must not make
        // the bot hand its token to another host.
        StoreReference("team-1", "channel-x", "https://attacker.example.com/");
        _teams.Respond(HttpStatusCode.Created, """{"id":"activity-123"}""");

        await Assert.ThrowsAnyAsync<Exception>(() => NewService().SendAsync("team-1", "channel-x", "text", "Hello"));

        Assert.DoesNotContain(_teams.Requests, r => r.Uri.Host == "attacker.example.com");
    }

    [Theory]
    [InlineData("http://smba.trafficmanager.net/emea/")] // the bot's token in clear text
    [InlineData("https://account.blob.core.windows.net/")] // a host the SDK's 1.8 defaults allow
    [InlineData("https://tenant.sharepoint.com/")]
    public async Task StoredReference_WithAServiceUrlThatIsNotHttpsOnTeams_IsRefused_AndNothingIsSent(string serviceUrl)
    {
        StoreReference("team-1", "channel-x", serviceUrl);
        _teams.Respond(HttpStatusCode.Created, """{"id":"activity-123"}""");

        await Assert.ThrowsAnyAsync<Exception>(() => NewService().SendAsync("team-1", "channel-x", "text", "Hello"));

        Assert.Empty(_teams.Requests);
    }

    [Fact]
    public async Task EnumerateChannels_ListsTheTeamsChannels_AndStoresTheOnesItDidNotInstallIn()
    {
        const string team = "19:team@thread.tacv2";
        const string other = "19:other@thread.tacv2";
        _teams.Respond(HttpStatusCode.OK, $$"""
            {"conversations":[{"id":"{{Channel}}","name":"alerts"},{"id":"{{other}}","name":"ops"}]}
            """);
        _tableClient
            .Setup(t => t.GetEntityAsync<ConversationReferenceEntity>("team-guid", It.IsAny<string>(), null, default))
            .ThrowsAsync(new RequestFailedException(404, "not found"));
        var stored = new List<ConversationReferenceEntity>();
        _tableClient
            .Setup(t => t.AddEntityAsync(It.IsAny<ConversationReferenceEntity>(), default))
            .Callback<ConversationReferenceEntity, CancellationToken>((e, _) => stored.Add(e))
            .ReturnsAsync(Mock.Of<Response>());
        var reference = JsonSerializer.Serialize(new ConversationReference
        {
            ServiceUrl = TestBotFrameworkTokens.TeamsServiceUrl,
            ChannelId = "msteams",
            Agent = new ChannelAccount { Id = "28:" + BotAppId },
            Conversation = new ConversationAccount { Id = Channel, ConversationType = "channel", IsGroup = true },
        });

        await NewService().EnumerateAndStoreTeamChannelsAsync(reference, "team-guid", "Team", team);

        var request = Assert.Single(_teams.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            $"https://smba.trafficmanager.net/emea/v3/teams/{Uri.EscapeDataString(team)}/conversations",
            request.Uri.ToString(), ignoreCase: true);
        Assert.Equal("Bearer " + Token, request.Authorization);
        var row = Assert.Single(stored);
        Assert.Equal(other, row.RowKey);
        Assert.Equal("ops", row.ChannelName);
    }

    /// <summary>The network: answers queued responses in order and records each request.</summary>
    private sealed class StubTeams : HttpMessageHandler, IHttpClientFactory
    {
        private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

        public List<RecordedRequest> Requests { get; } = [];

        public void Respond(HttpStatusCode status, string body) => _responses.Enqueue((status, body));

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), body));

            var (status, json) = _responses.Count > 0
                ? _responses.Dequeue()
                : (HttpStatusCode.InternalServerError, """{"error":{"code":"Unexpected","message":"no response queued"}}""");
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    private sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Authorization, string Body);
}
