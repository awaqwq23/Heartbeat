using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Heartbeat.Server.Authentication;

public sealed class SingleUserAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemes,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<SingleUserOptions> singleUser)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemes, logger, encoder)
{
    public const string SchemeName = "SingleUser";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var options = singleUser.Value;
        var claims = new[]
        {
            new Claim("sub", options.OwnerId),
            new Claim("preferred_username", options.Username),
            new Claim(ClaimTypes.NameIdentifier, options.OwnerId),
            new Claim(ClaimTypes.Name, options.Username),
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
