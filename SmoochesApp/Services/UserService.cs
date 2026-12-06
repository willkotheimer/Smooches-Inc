using SmoochesApp.Auth;
using SmoochesApp.Models;
using SmoochesApp.Repositories;

namespace SmoochesApp.Services;

/// <summary>What other users may know about someone: never their email.</summary>
public record UserSummary(string Uid, string? Name);

/// <summary>The caller's partner link (pending or confirmed) with the other person resolved.</summary>
public record LinkView(UserJoin? Join, UserSummary? Partner);

public interface IUserService
{
    Task<User?> GetMeAsync();

    /// <summary>
    /// TRANSITIONAL (phase 1 only): everyone except the caller, name + uid only, for the
    /// legacy "pick a user to link" form. Phase 2 replaces it with invite codes and removes it.
    /// </summary>
    Task<List<UserSummary>> GetDirectoryAsync();

    Task<LinkView> GetLinkAsync();
}

public class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly IUserJoinRepository _joins;
    private readonly ICurrentUser _me;

    public UserService(IUserRepository users, IUserJoinRepository joins, ICurrentUser me)
    {
        _users = users;
        _joins = joins;
        _me = me;
    }

    public async Task<User?> GetMeAsync() =>
        (await _users.GetByUidAsync(_me.Uid)).FirstOrDefault();

    public async Task<List<UserSummary>> GetDirectoryAsync()
    {
        var me = _me.Uid;
        return (await _users.GetAllAsync())
            .Where(u => u.Uid != me)
            .Select(u => new UserSummary(u.Uid, u.Name))
            .ToList();
    }

    public async Task<LinkView> GetLinkAsync()
    {
        var me = _me.Uid;
        var joins = await _joins.GetByUidAsync(me);
        // Prefer a confirmed link; otherwise the (single) pending one.
        var join = joins.FirstOrDefault(j => j.Confirm) ?? joins.FirstOrDefault();
        if (join is null) return new LinkView(null, null);

        var partnerUid = join.User1FBKey == me ? join.User2FBKey : join.User1FBKey;
        var partner = partnerUid is null ? null : (await _users.GetByUidAsync(partnerUid)).FirstOrDefault();
        return new LinkView(join, partner is null ? null : new UserSummary(partner.Uid, partner.Name));
    }
}
