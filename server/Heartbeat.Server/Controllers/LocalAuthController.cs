using System.Security.Claims;
using Heartbeat.Server.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Heartbeat.Server.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class LocalAuthController(IOptions<LocalAccessOptions> options) : ControllerBase
{
    private readonly LocalAccessOptions _options = options.Value;

    [AllowAnonymous]
    [HttpGet("status")]
    public IActionResult Status() => Ok(new
    {
        enabled = _options.Enabled,
        authenticated = User.Identity?.IsAuthenticated == true,
        username = User.Identity?.IsAuthenticated == true ? _options.Username : null,
    });

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LocalLoginRequest request)
    {
        if (!_options.Enabled) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Password)
            || !LocalPasswordVerifier.Verify(request.Password, _options.PasswordHash))
        {
            await Task.Delay(350, HttpContext.RequestAborted);
            return Unauthorized(new { message = "访问密码不正确" });
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, _options.OwnerId),
            new Claim("sub", _options.OwnerId),
            new Claim(ClaimTypes.Name, _options.Username),
            new Claim("preferred_username", _options.Username),
        };
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30),
            });
        return Ok(new { username = _options.Username });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}

public sealed record LocalLoginRequest(string Password);
