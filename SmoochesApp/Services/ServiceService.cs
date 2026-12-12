using SmoochesApp.Auth;
using SmoochesApp.Dtos;
using SmoochesApp.Helpers;
using SmoochesApp.Models;
using SmoochesApp.Repositories;

namespace SmoochesApp.Services;

/// <summary>Outcome of a service delete: preset-sourced services can't be deleted.</summary>
public enum DeleteResult
{
    Deleted,
    NotFound,
    Forbidden,
}

public interface IServiceService
{
    Task<List<Service>> GetAllAsync(string? uid, bool? active);
    Task<Service?> GetByKeyAsync(string key);
    Task<Service> CreateAsync(Service input);
    Task<Service?> UpdateAsync(string key, ServiceUpdateDto changes);
    Task<DeleteResult> DeleteAsync(string key);
}

/// <summary>
/// Reads are limited to the caller's and their confirmed partner's services; writes to the
/// caller's own. Anything outside that answers "not found", so ids can't be probed.
/// </summary>
public class ServiceService : IServiceService
{
    private readonly IServiceRepository _repo;
    private readonly IAccessScope _scope;

    public ServiceService(IServiceRepository repo, IAccessScope scope)
    {
        _repo = repo;
        _scope = scope;
    }

    public async Task<List<Service>> GetAllAsync(string? uid, bool? active)
    {
        var visible = await _scope.GetVisibleUidsAsync();
        if (!string.IsNullOrEmpty(uid))
        {
            return visible.Contains(uid) ? await _repo.GetByUidAsync(uid, active) : new List<Service>();
        }

        var all = new List<Service>();
        foreach (var owner in visible) all.AddRange(await _repo.GetByUidAsync(owner, active));
        return all;
    }

    public async Task<Service?> GetByKeyAsync(string key)
    {
        var entity = await _repo.GetByKeyAsync(key);
        if (entity is null) return null;
        return (await _scope.GetVisibleUidsAsync()).Contains(entity.Uid) ? entity : null;
    }

    public Task<Service> CreateAsync(Service input)
    {
        input.ServicesKey = IdKeyHelper.EnsureKey(input.ServicesKey);
        input.Uid = _scope.MyUid; // you can only create your own services
        return _repo.AddAsync(input);
    }

    public async Task<Service?> UpdateAsync(string key, ServiceUpdateDto changes)
    {
        var entity = await GetOwnAsync(key);
        if (entity is null) return null;
        changes.ApplyTo(entity);
        return await _repo.UpdateAsync(entity);
    }

    // Only user-created ('custom') services can be deleted; presets can be deactivated.
    public async Task<DeleteResult> DeleteAsync(string key)
    {
        var entity = await GetOwnAsync(key);
        if (entity is null) return DeleteResult.NotFound;
        if (entity.Source == "preset") return DeleteResult.Forbidden;
        await _repo.DeleteAsync(entity);
        return DeleteResult.Deleted;
    }

    private async Task<Service?> GetOwnAsync(string key)
    {
        var entity = await _repo.GetByKeyAsync(key);
        return entity is not null && entity.Uid == _scope.MyUid ? entity : null;
    }
}
