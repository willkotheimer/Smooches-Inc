using SmoochesApp.Auth;
using SmoochesApp.Dtos;
using SmoochesApp.Helpers;
using SmoochesApp.Models;
using SmoochesApp.Repositories;

namespace SmoochesApp.Services;

public interface IToDoService
{
    Task<List<ToDo>> GetAllAsync(string? uid);
    Task<ToDo?> GetByKeyAsync(string key);
    Task<ToDo> CreateAsync(ToDo input);
    Task<ToDo?> UpdateAsync(string key, ToDoUpdateDto changes);
    Task<bool> DeleteAsync(string key);
}

/// <summary>
/// A ToDo is an order: <c>RequesterId</c> asked <c>Uid</c> (the assignee) for one of the
/// assignee's services. Only the two participants can see or change it, and you can only
/// order from your confirmed partner's active services.
/// </summary>
public class ToDoService : IToDoService
{
    private readonly IToDoRepository _repo;
    private readonly IServiceRepository _services;
    private readonly IAccessScope _scope;

    public ToDoService(IToDoRepository repo, IServiceRepository services, IAccessScope scope)
    {
        _repo = repo;
        _services = services;
        _scope = scope;
    }

    public async Task<List<ToDo>> GetAllAsync(string? uid)
    {
        var visible = await _scope.GetVisibleUidsAsync();
        if (!string.IsNullOrEmpty(uid))
        {
            return visible.Contains(uid) ? await _repo.GetByUidAsync(uid) : new List<ToDo>();
        }

        var all = new List<ToDo>();
        foreach (var owner in visible) all.AddRange(await _repo.GetByUidAsync(owner));
        return all;
    }

    public async Task<ToDo?> GetByKeyAsync(string key)
    {
        var entity = await _repo.GetByKeyAsync(key);
        return entity is not null && IsParticipant(entity) ? entity : null;
    }

    public async Task<ToDo> CreateAsync(ToDo input)
    {
        var partner = await _scope.GetPartnerUidAsync()
            ?? throw ApiRuleException.BadRequest("Link with your partner before placing an order.");

        var service = string.IsNullOrEmpty(input.TaskId) ? null : await _services.GetByKeyAsync(input.TaskId);
        if (service is null || service.Uid != partner || !service.Active)
        {
            throw ApiRuleException.BadRequest("You can only order one of your partner's offered services.");
        }

        input.TodosKey = IdKeyHelper.EnsureKey(input.TodosKey);
        input.RequesterId = _scope.MyUid; // always the caller
        input.Uid = partner;              // always the partner who offers the service
        return await _repo.AddAsync(input);
    }

    public async Task<ToDo?> UpdateAsync(string key, ToDoUpdateDto changes)
    {
        var entity = await GetByKeyAsync(key);
        if (entity is null) return null;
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

    private bool IsParticipant(ToDo t) => t.Uid == _scope.MyUid || t.RequesterId == _scope.MyUid;
}
