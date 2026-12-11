using Microsoft.Agents.Builder;
using Microsoft.Extensions.Configuration;

namespace TeamsNotificationBot.Helpers;

/// <summary>
/// The service URLs the bot will talk to: an activity's <c>serviceUrl</c> is where the bot sends its
/// own Bot Framework token, inbound (<c>CloudAdapter</c>) and in proactive turns
/// (<c>BotService.EnsureAllowedServiceUrl</c>). Wraps the SDK's <see cref="OutboundHostValidator"/>
/// with the hosts from <c>appsettings.json</c> and adds what it lacks in Microsoft.Agents 1.8: the URL
/// must be HTTPS, so a stored reference on an allowed host can't take the token over plain HTTP.
/// </summary>
public sealed class ServiceUrlValidator : IOutboundHostValidator
{
    public const string SectionName = "OutboundHostValidator";

    private readonly OutboundHostValidator _hosts;

    public ServiceUrlValidator(OutboundHostValidatorOptions? options)
    {
        _hosts = new OutboundHostValidator(options ?? new OutboundHostValidatorOptions());
    }

    public static ServiceUrlValidator FromConfiguration(IConfiguration configuration) =>
        new(configuration.GetSection(SectionName).Get<OutboundHostValidatorOptions>());

    public bool Enabled => _hosts.Enabled;

    public bool IsAllowed(string url) =>
        !Enabled || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && IsAllowed(uri));

    public bool IsAllowed(Uri uri) =>
        !Enabled || (uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && _hosts.IsAllowed(uri));
}
