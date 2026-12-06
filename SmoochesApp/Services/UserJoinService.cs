using SmoochesApp.Auth;
using SmoochesApp.Dtos;
using SmoochesApp.Helpers;
using SmoochesApp.Models;
using SmoochesApp.Repositories;

namespace SmoochesApp.Services;

public interface IUserJoinService
{
    Task<List<UserJoin>> GetMineAsync();
    Task<UserJoin?> GetByKeyAsync(string key);
    Task<UserJoin> CreateAsync(UserJoin input);
    Task<UserJoin?> UpdateAsync(string key, UserJoinUpdateDto changes);
    Task<bool> DeleteAsync(string key);
}

/// <summary>
/// The legacy partner link, now caller-scoped: you only ever see links you're part of,
/// you can only send a request as yourself, and only the invited person can confirm it.
/// Replaced by invite-code Partnerships in phase 2.
/// </summary>
public class UserJoinService : IUserJoinService
{
    private readonly IUserJoinRepository _repo;
    private readonly IUserRepository _users;
    private readonly ICurrentUser _me;

    public UserJoinService(IUserJoinRepository repo, IUserRepository users, ICurrentUser me)
    {
        _repo = repo;
        _users = users;
        _me = me;
    }

    public Task<List<UserJoin>> GetMineAsync() => _repo.GetByUidAsync(_me.Uid);

    public async Task<UserJoin?> GetByKeyAsync(string key)
    {
        var entity = await _repo.GetByKeyAsync(key);
        return entity is not null && IsParticipant(entity) ? entity : null;
    }

    public async Task<UserJoin> CreateAsync(UserJoin input)
    {
        var me = _me.Uid;
        var other = input.User2FBKey;

        if (string.IsNullOrWhiteSpace(other) || other == me)
            throw ApiRuleException.BadRequest("Pick someone else to link with.");
        if ((await _users.GetByUidAsync(other)).Count == 0)
            throw ApiRuleException.BadRequest("That user doesn't exist.");
        if ((await _repo.GetByUidAsync(me)).Count > 0)
            throw ApiRuleException.Conflict("You already have a partner link (or a pending request).");
        if ((await _repo.GetByUidAsync(other)).Count > 0)
            throw ApiRuleException.Conflict("That person already has a partner link.");

        var join = new UserJoin
        {
            UserJoinsKey = IdKeyHelper.NewKey(),
            User1FBKey = me,     // the requester is always the caller
            User2FBKey = other,
            Confirm = false,     // only the invitee can confirm
        };
        return await _repo.AddAsync(join);
    }

    public async Task<UserJoin?> UpdateAsync(string key, UserJoinUpdateDto changes)
    {
        var entity = await GetByKeyAsync(key);
        if (entity is null) return null;

        if (changes.Confirm is true && entity.User2FBKey != _me.Uid)
            throw ApiRuleException.Forbidden("Only the invited person can confirm the link.");

        changes.ApplyTo(entity);
        return await _repo.UpdateAsync(entity);
    }

    public async Task<bool> DeleteAsync(string key)
    {
        var entity = await GetByKeyAsync(key);
        if (entity is null) return false;
        await _repo.DeleteAsync(entity);
        return true;
    }

    private bool IsParticipant(UserJoin j) =>
        UserJoinHelper.FilterByUid(new[] { j }, _me.Uid).Any();
}
