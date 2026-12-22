using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Heartbeat.Server.Authentication;

/// <summary>
/// Compatibility bridge for the desktop Agent. It is deliberately limited to the
/// existing ingestion endpoints; a spoofed hardware header never grants read access.
/// </summary>
public sealed class LocalAgentAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<LocalAccessOptions> localAccess)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "LocalAgent";
    public const string HardwareIdHeader = "X-Hardware-Id";

    private readonly LocalAccessOptions _localAccess = localAccess.Value;

    public static bool IsIngestionRequest(HttpRequest request)
    {
        if (!HttpMethods.IsPost(request.Method) || !request.Headers.ContainsKey(HardwareIdHeader))
            return false;

        var path = request.Path.Value?.TrimEnd('/') ?? string.Empty;
        return path is "/api/v1/segments"
            or "/api/v1/input-events"
            or "/api/v1/devices/heartbeat"
            or "/api/v1/apps/icon"
            or "/api/v1/collectors/declarations";
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!IsIngestionRequest(Request))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, _localAccess.OwnerId),
            new Claim("sub", _localAccess.OwnerId),
            new Claim(ClaimTypes.Name, _localAccess.Username),
            new Claim("preferred_username", _localAccess.Username),
            new Claim("client", "desktop-agent"),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(principal, SchemeName)));
    }
}
