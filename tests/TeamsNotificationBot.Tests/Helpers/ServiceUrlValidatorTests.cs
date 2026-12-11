using Microsoft.Agents.Builder;
using TeamsNotificationBot.Helpers;
using Xunit;

namespace TeamsNotificationBot.Tests.Helpers;

/// <summary>The service URLs the deployed app accepts, with the hosts from its appsettings.json.</summary>
public class ServiceUrlValidatorTests
{
    private static readonly ServiceUrlValidator Production =
        ServiceUrlValidator.FromConfiguration(ProductionAppSettingsTests.Load());

    [Theory]
    [InlineData("https://smba.trafficmanager.net/emea/")]
    [InlineData("https://smba.trafficmanager.net/amer/")]
    [InlineData("https://europe.webchat.botframework.com/")]
    public void BotFrameworkAndTeamsServiceUrls_AreAllowed(string url)
    {
        Assert.True(Production.IsAllowed(url));
        Assert.True(Production.IsAllowed(new Uri(url)));
    }

    [Theory]
    [InlineData("http://smba.trafficmanager.net/emea/")] // the bot's token in clear text
    [InlineData("https://attacker.example.com/")]
    [InlineData("https://smba.trafficmanager.net.example.com/")]
    [InlineData("https://other.trafficmanager.net/")] // a namespace anyone can register in
    [InlineData("https://account.blob.core.windows.net/")] // in the SDK's 1.8 defaults, for attachments
    [InlineData("https://tenant.sharepoint.com/")]
    [InlineData("https://graph.microsoft.com/")]
    [InlineData("/v3/conversations")]
    [InlineData("")]
    public void EverythingElse_IsRefused(string url)
    {
        Assert.False(Production.IsAllowed(url));
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            Assert.False(Production.IsAllowed(uri));
    }

    [Fact]
    public void Disabled_AllowsEverything()
    {
        var validator = new ServiceUrlValidator(new OutboundHostValidatorOptions { Enabled = false });

        Assert.False(validator.Enabled);
        Assert.True(validator.IsAllowed("http://attacker.example.com/"));
    }
}
