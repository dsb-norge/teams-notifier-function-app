using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace TeamsNotificationBot.Helpers;

/// <summary>
/// Lists a team's channels via the Bot Framework REST endpoint
/// (GET {serviceUrl}/v3/teams/{teamThreadId}/conversations), for proactive turns.
/// <para>
/// A proactive turn from ContinueConversationAsync bypasses the AgentApplication pipeline, so the
/// Teams ApiClient the TeamsAgentExtension puts in turnContext.Services is absent, and since
/// Microsoft.Teams.Apps 2.x that client has no public constructor (the SDK builds it by
/// reflection). Calling the documented endpoint with the bot's token keeps this path off the Teams
/// client library entirely. Inbound turns use the SDK's client (TeamClient.GetConversationsAsync),
/// which reads the {"conversations":[...]} wrapper correctly since 2.1; in Microsoft.Teams.Api
/// 2.0.9 it expected a bare array and threw on every real call.
/// </para>
/// </summary>
internal static class TeamsChannelList
{
    internal static async Task<IReadOnlyList<TeamChannel>> GetTeamChannelsAsync(
        HttpClient httpClient,
        string serviceUrl,
        string? bearerToken,
        string teamThreadId,
        CancellationToken cancellationToken = default)
    {
        var url = $"{serviceUrl.TrimEnd('/')}/v3/teams/{Uri.EscapeDataString(teamThreadId)}/conversations";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (bearerToken != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ConversationList>(cancellationToken);
        return body?.Conversations ?? [];
    }

    private sealed class ConversationList
    {
        [JsonPropertyName("conversations")]
        public List<TeamChannel>? Conversations { get; set; }
    }
}

/// <summary>A channel as the channel-list endpoint returns it. The General channel has no name.</summary>
internal sealed record TeamChannel(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string? Name);
