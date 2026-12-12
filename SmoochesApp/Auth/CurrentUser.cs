using System.Security.Claims;

namespace SmoochesApp.Auth;

/// <summary>
/// Who is calling, taken from the VERIFIED access token, never from a client-supplied id.
/// This is the only place the API learns the caller's identity.
/// <c>Uid</c> is the Entra object id (<c>oid</c>), which is what <c>Users.Uid</c> holds
/// once a user has signed in through Entra (see <see cref="Services.UserProvisioningService"/>).
/// </summary>
public interface ICurrentUser
{
    /// <summary>The caller's Entra object id. Throws if the request is not authenticated.</summary>
    string Uid { get; }

    /// <summary>The <c>email</c> claim from the access token, when the tenant issues it.</summary>
    string? Email { get; }

    /// <summary>The <c>name</c> claim, when present.</summary>
    string? Name { get; }
}

public static class EntraClaims
{
    public const string Oid = "oid";
    public const string OidUri = "http://schemas.microsoft.com/identity/claims/objectidentifier";
    public const string Email = "email";
    public const string Name = "name";

    public static string? ExtractOid(ClaimsPrincipal? p) =>
        p?.FindFirst(Oid)?.Value ?? p?.FindFirst(OidUri)?.Value;
}

public class HttpCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _http;
    public HttpCurrentUser(IHttpContextAccessor http) => _http = http;

    private ClaimsPrincipal? Principal => _http.HttpContext?.User;

    public string Uid =>
        EntraClaims.ExtractOid(Principal) is { Length: > 0 } oid
            ? oid
            : throw new UnauthorizedAccessException("The request has no authenticated user.");

    public string? Email =>
        Principal?.FindFirst(EntraClaims.Email)?.Value
        ?? Principal?.FindFirst(ClaimTypes.Email)?.Value;

    public string? Name =>
        Principal?.FindFirst(EntraClaims.Name)?.Value;
}
