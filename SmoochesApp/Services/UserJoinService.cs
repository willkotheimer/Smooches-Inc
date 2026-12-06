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
    Task<UserJoin?> UpdateAsync(string key, UserJoinUpdateDto changes);
    Task<bool> DeleteAsync(string key);
}

/// <summary>
/// The legacy partner link, now caller-scoped: you only ever see links you're part of, and
/// only the invited person can confirm one. There is deliberately no create: until phase 2's
/// invite codes, links are inserted by hand (sql/manual-link-partners.sql).
/// </summary>
public class UserJoinService : IUserJoinService
{
    private readonly IUserJoinRepository _repo;
    private readonly ICurrentUser _me;

    public UserJoinService(IUserJoinRepository repo, ICurrentUser me)
    {
        _repo = repo;
        _me = me;
    }

    public Task<List<UserJoin>> GetMineAsync() => _repo.GetByUidAsync(_me.Uid);

    public async Task<UserJoin?> GetByKeyAsync(string key)
    {
        var entity = await _repo.GetByKeyAsync(key);
        return entity is not null && IsParticipant(entity) ? entity : null;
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
