using SmoochesApp.Auth;

namespace SmoochesApp.Tests.Services;

/// <summary>A fixed caller ("me") with an optional confirmed partner, for service unit tests.</summary>
public class FakeScope : IAccessScope, ICurrentUser
{
    public const string Me = "me";
    public const string Partner = "partner";

    private readonly string? _partner;
    public FakeScope(string? partner = Partner) => _partner = partner;

    public string MyUid => Me;
    public string Uid => Me;
    public string? Email => null;
    public string? Name => null;

    public Task<string?> GetPartnerUidAsync() => Task.FromResult(_partner);

    public Task<IReadOnlySet<string>> GetVisibleUidsAsync()
    {
        var set = new HashSet<string> { Me };
        if (_partner is not null) set.Add(_partner);
        return Task.FromResult<IReadOnlySet<string>>(set);
    }
}
