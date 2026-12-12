using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SmoochesApp.Tests.Integration;

/// <summary>
/// Test-only authentication: the caller is whoever the <c>X-Test-Oid</c> header names
/// (plus optional <c>X-Test-Email</c> / <c>X-Test-Name</c> claims). No header means
/// unauthenticated, so the real authorization policy answers 401. Registered only by
/// <see cref="SmoochesWebAppFactory"/>; the real app uses Entra JWT bearer.
/// </summary>
public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Scheme = "Test";
    public const string OidHeader = "X-Test-Oid";
    public const string EmailHeader = "X-Test-Email";
    public const string NameHeader = "X-Test-Name";

    public TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder) { }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(OidHeader, out var oid) || string.IsNullOrWhiteSpace(oid))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("oid", oid.ToString()) };
        if (Request.Headers.TryGetValue(EmailHeader, out var email)) claims.Add(new("email", email.ToString()));
        if (Request.Headers.TryGetValue(NameHeader, out var name)) claims.Add(new("name", name.ToString()));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme)));
    }
}
