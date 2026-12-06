using SmoochesApp.Auth;
using SmoochesApp.Dtos;
using SmoochesApp.Helpers;
using SmoochesApp.Models;
using SmoochesApp.Repositories;

namespace SmoochesApp.Services;

public interface IReviewService
{
    Task<List<Review>> GetAllAsync(string? uid);
    Task<Review?> GetByKeyAsync(string key);
    Task<Review> CreateAsync(Review input);
    Task<Review?> UpdateAsync(string key, ReviewUpdateDto changes);
    Task<bool> DeleteAsync(string key);
}

/// <summary>Reads: the caller's and their partner's reviews. Writes: the caller's own.</summary>
public class ReviewService : IReviewService
{
    private readonly IReviewRepository _repo;
    private readonly IAccessScope _scope;

    public ReviewService(IReviewRepository repo, IAccessScope scope)
    {
        _repo = repo;
        _scope = scope;
    }

    public async Task<List<Review>> GetAllAsync(string? uid)
    {
        var visible = await _scope.GetVisibleUidsAsync();
        if (!string.IsNullOrEmpty(uid))
        {
            return visible.Contains(uid) ? await _repo.GetByUidAsync(uid) : new List<Review>();
        }

        var all = new List<Review>();
        foreach (var author in visible) all.AddRange(await _repo.GetByUidAsync(author));
        return all;
    }

    public async Task<Review?> GetByKeyAsync(string key)
    {
        var entity = await _repo.GetByKeyAsync(key);
        if (entity is null) return null;
        return (await _scope.GetVisibleUidsAsync()).Contains(entity.Uid) ? entity : null;
    }

    public Task<Review> CreateAsync(Review input)
    {
        input.ReviewsKey = IdKeyHelper.EnsureKey(input.ReviewsKey);
        input.Uid = _scope.MyUid; // reviews are always written as the caller
        return _repo.AddAsync(input);
    }

    public async Task<Review?> UpdateAsync(string key, ReviewUpdateDto changes)
    {
        var entity = await GetOwnAsync(key);
        if (entity is null) return null;
        changes.ApplyTo(entity);
        return await _repo.UpdateAsync(entity);
    }

    public async Task<bool> DeleteAsync(string key)
    {
        var entity = await GetOwnAsync(key);
        if (entity is null) return false;
        await _repo.DeleteAsync(entity);
        return true;
    }

    private async Task<Review?> GetOwnAsync(string key)
    {
        var entity = await _repo.GetByKeyAsync(key);
        return entity is not null && entity.Uid == _scope.MyUid ? entity : null;
    }
}
