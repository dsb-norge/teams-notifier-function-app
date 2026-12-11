using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace TeamsNotificationBot.Helpers;

/// <summary>
/// Validates the bearer token on an inbound bot request before the adapter sees it.
/// <para>
/// <c>AddAgentAspNetAuthentication</c> registers a JwtBearer scheme, but the isolated worker runs no
/// ASP.NET Core authentication middleware, so nothing invokes it. The M365 Agents SDK does not
/// validate the token either: <c>CloudAdapter</c> takes the identity from <c>HttpContext.User</c>,
/// and 1.8 decodes an unvalidated bearer token when that is empty. Without this step a caller who
/// is not Azure Bot Service could post activities, and the bot would answer to a <c>serviceUrl</c>
/// of the caller's choosing.
/// </para>
/// </summary>
public static class BotRequestAuthentication
{
    /// <summary>
    /// Authenticates <paramref name="context"/> with the JwtBearer scheme and, on success, sets
    /// <c>HttpContext.User</c> to the validated principal. Fails closed: a request without a valid
    /// token fails, and so does every request when no scheme is registered (token validation off).
    /// </summary>
    public static async Task<BotAuthenticationResult> AuthenticateAsync(HttpContext context)
    {
        var schemes = context.RequestServices.GetService<IAuthenticationSchemeProvider>();
        if (schemes is null || await schemes.GetSchemeAsync(JwtBearerDefaults.AuthenticationScheme) is null)
            return BotAuthenticationResult.Fail("Inbound token validation is not configured (TokenValidation is missing or disabled).", configured: false);

        if (string.IsNullOrEmpty(context.Request.Headers.Authorization.ToString()))
            return BotAuthenticationResult.Fail("No Authorization header.");

        AuthenticateResult result;
        try
        {
            result = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or System.Text.Json.JsonException)
        {
            // The JwtBearer handler reports a token that is not a JWT as a failure; this keeps a
            // parse error thrown from the scheme's events a 401 rather than a 500.
            return BotAuthenticationResult.Fail($"Malformed bearer token ({ex.GetType().Name}).");
        }

        if (!result.Succeeded || result.Principal?.Identity is not { IsAuthenticated: true })
            return BotAuthenticationResult.Fail(result.Failure?.Message ?? "Token was not accepted.");

        context.User = result.Principal;
        return BotAuthenticationResult.Success;
    }
}

public sealed record BotAuthenticationResult(bool Succeeded, string? FailureReason, bool Configured)
{
    public static readonly BotAuthenticationResult Success = new(true, null, true);

    public static BotAuthenticationResult Fail(string reason, bool configured = true) => new(false, reason, configured);
}
