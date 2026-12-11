using Microsoft.Extensions.Logging;

namespace TeamsNotificationBot.Helpers;

/// <summary>The app's log filter rules, applied by Program.cs.</summary>
public static class LogFilters
{
    public const string ApplicationInsightsProvider =
        "Microsoft.Extensions.Logging.ApplicationInsights.ApplicationInsightsLoggerProvider";

    public const string JwtBearerCategory = "Microsoft.AspNetCore.Authentication.JwtBearer";

    public static void Apply(LoggerFilterOptions options)
    {
        // Application Insights adds a Warning floor for itself; remove it so Information reaches it.
        var applicationInsightsFloor = options.Rules.FirstOrDefault(rule => rule.ProviderName == ApplicationInsightsProvider);
        if (applicationInsightsFloor is not null)
            options.Rules.Remove(applicationInsightsFloor);

        // JwtBearerHandler logs every rejected token at Information with the exception attached, so
        // each forged or malformed request to /api/messages became an App Insights exception.
        // BotMessagesFunction already logs the rejection, with the same reason, as a warning.
        options.AddFilter(JwtBearerCategory, LogLevel.Warning);
    }
}
