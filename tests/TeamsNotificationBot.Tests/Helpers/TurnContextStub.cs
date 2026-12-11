using System.Net;
using System.Net.Http.Headers;
using Microsoft.Agents.Builder;
using Microsoft.Agents.Connector;
using Microsoft.Agents.Core.Models;
using Moq;
using Xunit;

namespace TeamsNotificationBot.Tests.Helpers;

/// <summary>
/// Shared turn-context mock factory and invoke-response assertions for handler tests.
/// AgentApplication's turn pipeline writes to Services and StackState on every turn, so every
/// mocked ITurnContext needs real TurnContextStateCollections or the pipeline NREs deep inside
/// OnTurnAsync — this is the one place to stub the next required member, instead of once per
/// fixture factory.
/// </summary>
internal static class TurnContextStub
{
    /// <param name="teamsApi">
    /// Answers the Teams REST calls the turn makes through the SDK's Teams client (the
    /// TeamsAgentExtension builds it on the connector's transport). Defaults to a local 500 for
    /// any call, never the network.
    /// </param>
    internal static Mock<ITurnContext<T>> Wrap<T>(Activity activity, HttpMessageHandler? teamsApi = null)
        where T : class, IActivity
    {
        var turnContext = new Mock<ITurnContext<T>>();
        turnContext.Setup(t => t.Activity).Returns((T)(object)activity);
        turnContext.As<ITurnContext>().Setup(t => t.Activity).Returns(activity);
        var services = new TurnContextStateCollection();
        services.Set(ConnectorClient(activity.ServiceUrl, teamsApi).Object);
        services.Set(UserTokenClient(teamsApi).Object);
        turnContext.Setup(t => t.Services).Returns(services);
        turnContext.Setup(t => t.StackState).Returns(new TurnContextStateCollection());
        turnContext.Setup(t => t.SendActivityAsync(It.IsAny<IActivity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResourceResponse());
        return turnContext;
    }

    /// <summary>
    /// The connector client the adapter puts in an inbound turn. From Microsoft.Agents 1.10 the
    /// TeamsAgentExtension's before-turn hook builds the Teams client on its REST transport and
    /// throws for a turn whose connector is not an <see cref="IRestTransport"/>. Like the SDK's
    /// RestConnectorClient, the transport's HttpClient carries the bot's bearer token.
    /// Tests that stub roster reads set up <c>Conversations</c> on the returned mock.
    /// </summary>
    internal static Mock<IConnectorClient> ConnectorClient(string? serviceUrl = null, HttpMessageHandler? http = null)
    {
        var connector = new Mock<IConnectorClient>();
        var transport = connector.As<IRestTransport>();
        transport.Setup(t => t.Endpoint).Returns(new Uri(serviceUrl ?? "https://smba.trafficmanager.net/emea/"));
        transport.Setup(t => t.GetHttpClientAsync()).ReturnsAsync(() => AuthorizedClient(http));
        return connector;
    }

    private static Mock<IUserTokenClient> UserTokenClient(HttpMessageHandler? http)
    {
        var client = new Mock<IUserTokenClient>();
        var transport = client.As<IRestTransport>();
        transport.Setup(t => t.Endpoint).Returns(new Uri("https://token.botframework.com/"));
        transport.Setup(t => t.GetHttpClientAsync()).ReturnsAsync(() => AuthorizedClient(http));
        return client;
    }

    private static HttpClient AuthorizedClient(HttpMessageHandler? http)
    {
        var client = new HttpClient(http ?? NoNetwork, disposeHandler: false);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        return client;
    }

    private static readonly HttpMessageHandler NoNetwork = new LocalErrorHandler();

    private sealed class LocalErrorHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("TurnContextStub: unexpected HTTP call in test")
            });
    }

    /// <summary>The invokeResponse activities sent through the mocked context.</summary>
    internal static List<IActivity> SentInvokeResponses<T>(Mock<ITurnContext<T>> turnContext)
        where T : class, IActivity
        => turnContext.Invocations
            .Where(i => i.Method.Name == nameof(ITurnContext.SendActivityAsync))
            .Select(i => i.Arguments[0])
            .OfType<IActivity>()
            .Where(a => a.Type == ActivityTypes.InvokeResponse)
            .ToList();

    /// <summary>
    /// Asserts exactly one invokeResponse was sent and returns its AdaptiveCardInvokeResponse body.
    /// </summary>
    internal static AdaptiveCardInvokeResponse GetInvokeResponseBody<T>(Mock<ITurnContext<T>> turnContext)
        where T : class, IActivity
    {
        var sent = SentInvokeResponses(turnContext);
        var invokeResponse = Assert.IsType<InvokeResponse>(((Activity)Assert.Single(sent)).Value);
        return Assert.IsType<AdaptiveCardInvokeResponse>(invokeResponse.Body);
    }
}
