using Microsoft.Extensions.Configuration;
using Xunit;

namespace TeamsNotificationBot.Tests.Helpers;

/// <summary>
/// The security settings the deployed app takes from appsettings.json (copied to the test output
/// from the app project). Environment variables can override them, so these pin the defaults only.
/// </summary>
public class ProductionAppSettingsTests
{
    internal static IConfiguration Load() =>
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

    [Fact]
    public void InboundTokenValidation_IsConfigured()
    {
        // AddAgentAspNetAuthentication registers no scheme when the section is missing or disabled,
        // and the bot endpoint then rejects every request.
        var section = Load().GetSection("TokenValidation");

        Assert.True(section.Exists());
        Assert.True(section.GetValue("Enabled", true));
        Assert.NotEmpty(section.GetSection("Audiences").GetChildren());
    }

    [Fact]
    public void OutboundHostValidation_IsEnabled_ForBotFrameworkAndTeamsHostsOnly()
    {
        var section = Load().GetSection("OutboundHostValidator");

        Assert.True(section.GetValue<bool>("Enabled"));
        // The SDK's defaults include attachment hosts (Blob Storage, SharePoint, Graph).
        Assert.False(section.GetValue("IncludeDefaultMicrosoftHosts", true));
        Assert.Equal(
            ["botframework.com", "smba.trafficmanager.net", "teams.microsoft.com", "teams.microsoft.us"],
            section.GetSection("Hosts").Get<string[]>() ?? []);
    }

    [Fact]
    public void InboundTokens_AreAcceptedFromBotConnectorOnly()
    {
        // An empty list makes AspNetExtensions fall back to its defaults, which include this
        // tenant's Entra issuers.
        var issuers = Load().GetSection("TokenValidation:ValidIssuers").Get<string[]>() ?? [];

        Assert.Equal(["https://api.botframework.com"], issuers);
    }
}
