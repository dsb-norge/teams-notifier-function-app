using Microsoft.Agents.Builder.App;
using Microsoft.Agents.Storage;
using TeamsNotificationBot.Services;

namespace TeamsNotificationBot.Tests.Helpers;

/// <summary>
/// AgentApplicationOptions for tests. Behavior flags come from the same
/// TeamsBotHandler.ApplyHandlerOptionInvariants the production registration in Program.cs uses,
/// so test and production configuration cannot drift. The TeamsAgentExtension before-turn hook
/// builds its Teams client on the turn's connector transport, which <see cref="TurnContextStub"/>
/// provides (with a stubbed HTTP handler for tests that call the Teams API).
/// </summary>
internal static class TestAgentOptions
{
    internal static AgentApplicationOptions Create() =>
        TeamsBotHandler.ApplyHandlerOptionInvariants(new AgentApplicationOptions(new MemoryStorage()));
}
