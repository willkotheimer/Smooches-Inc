using SmoochesApp.Repositories;

namespace SmoochesApp.Auth;

/// <summary>
/// Which users' data the caller may see: themselves plus their CONFIRMED partner.
/// A pending link grants nothing. Phase 2 swaps the source from UserJoins to Partnerships;
/// callers don't change.
/// </summary>
public interface IAccessScope
{
    string MyUid { get; }
    Task<string?> GetPartnerUidAsync();
    Task<IReadOnlySet<string>> GetVisibleUidsAsync();
}

public class AccessScope : IAccessScope
{
    private readonly ICurrentUser _me;
    private readonly IUserJoinRepository _joins;

    // Scoped per request: resolve the partner once.
    private bool _resolved;
    private string? _partnerUid;

    public AccessScope(ICurrentUser me, IUserJoinRepository joins)
    {
        _me = me;
        _joins = joins;
    }

    public string MyUid => _me.Uid;

    public async Task<string?> GetPartnerUidAsync()
    {
        if (_resolved) return _partnerUid;
        var me = _me.Uid;
        var confirmed = (await _joins.GetByUidAsync(me)).FirstOrDefault(j => j.Confirm);
        _partnerUid = confirmed is null
            ? null
            : confirmed.User1FBKey == me ? confirmed.User2FBKey : confirmed.User1FBKey;
        _resolved = true;
        return _partnerUid;
    }

    public async Task<IReadOnlySet<string>> GetVisibleUidsAsync()
    {
        var set = new HashSet<string> { _me.Uid };
        if (await GetPartnerUidAsync() is { Length: > 0 } partner) set.Add(partner);
        return set;
    }
}
