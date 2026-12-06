using Microsoft.EntityFrameworkCore;
using SmoochesApp.Auth;
using SmoochesApp.Data;
using SmoochesApp.Helpers;
using SmoochesApp.Models;

namespace SmoochesApp.Services;

public interface IUserProvisioningService
{
    /// <summary>
    /// Find-or-create the caller's Users row. Safe to call on every sign-in.
    /// <paramref name="displayName"/> is display-only (from the client's ID token) and is used
    /// only when the access token carries no <c>name</c> claim.
    /// </summary>
    Task<User> ProvisionAsync(string? displayName);
}

/// <summary>
/// First-sign-in provisioning, including the one-time RELINK of pre-Entra data.
///
/// Before Entra, every row was keyed by a Firebase uid. When such a user signs in with Entra
/// for the first time we find their old Users row by VERIFIED email and rewrite every
/// reference from the old uid to their Entra oid, inside one transaction.
///
/// The email comes only from the signed access token, never from the request body: a relink
/// hands over someone's data, so the address has to be one Entra verified at sign-up.
/// </summary>
public class UserProvisioningService : IUserProvisioningService
{
    private readonly SmoochesDbContext _db;
    private readonly ICurrentUser _me;
    private readonly ILogger<UserProvisioningService> _log;

    public UserProvisioningService(SmoochesDbContext db, ICurrentUser me, ILogger<UserProvisioningService> log)
    {
        _db = db;
        _me = me;
        _log = log;
    }

    public async Task<User> ProvisionAsync(string? displayName)
    {
        var oid = _me.Uid;
        var now = DateTime.UtcNow.ToString("o");
        var name = FirstNonBlank(_me.Name, displayName);

        // 1. Already provisioned: refresh the sign-in time (and fill a missing name).
        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Uid == oid);
        if (existing is not null)
        {
            existing.LastSignInTime = now;
            if (string.IsNullOrWhiteSpace(existing.Name) && name is not null) existing.Name = name;
            await _db.SaveChangesAsync();
            return existing;
        }

        var email = _me.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            throw ApiRuleException.BadRequest(
                "The access token has no email claim. Add the optional 'email' claim to the access token " +
                "in the Entra app registration (Token configuration). See AzureDeploy/6-Auth-Entra.md.");
        }

        // 2. A legacy (Firebase-keyed) account with this verified email: relink it.
        var lowered = email.ToLowerInvariant();
        var candidates = (await _db.Users
                .Where(u => u.Email != null && u.Email.ToLower() == lowered && u.LegacyFirebaseUid == null)
                .ToListAsync())
            .Where(u => IsLegacyUid(u.Uid))
            .ToList();

        if (candidates.Count == 1)
        {
            return await RelinkAsync(candidates[0], oid, name, now);
        }

        if (candidates.Count > 1)
        {
            // Ambiguous: never guess whose data to hand over.
            _log.LogWarning("[provision] {Count} legacy users share one email; not relinking. Resolve manually.",
                candidates.Count);
        }

        // 3. Brand-new user.
        var user = new User
        {
            UsersKey = IdKeyHelper.NewKey(),
            Uid = oid,
            Email = email,
            Name = name ?? email.Split('@')[0],
            Image = "",
            LastSignInTime = now,
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    private async Task<User> RelinkAsync(User legacy, string oid, string? name, string now)
    {
        var old = legacy.Uid;

        // Two steps, one transaction. Services.Uid has a foreign key to Users.Uid
        // (ON UPDATE CASCADE, sql/02), so the Users row must change FIRST: SQL Server then
        // moves the services with it. Changing both in one SaveChanges would let EF order
        // the UPDATEs arbitrarily and trip the FK. (The EF in-memory test provider has no
        // transactions or FKs, so it skips the transaction and step 2 updates services.)
        await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync() : null;

        legacy.Uid = oid;
        legacy.LegacyFirebaseUid = old;
        legacy.RelinkedAt = DateTime.UtcNow;
        legacy.LastSignInTime = now;
        if (string.IsNullOrWhiteSpace(legacy.Name) && name is not null) legacy.Name = name;
        await _db.SaveChangesAsync();

        foreach (var s in await _db.Services.Where(x => x.Uid == old).ToListAsync()) s.Uid = oid;
        foreach (var r in await _db.Reviews.Where(x => x.Uid == old).ToListAsync()) r.Uid = oid;
        foreach (var t in await _db.Todos.Where(x => x.Uid == old || x.RequesterId == old).ToListAsync())
        {
            if (t.Uid == old) t.Uid = oid;
            if (t.RequesterId == old) t.RequesterId = oid;
        }
        foreach (var j in await _db.UserJoins.Where(x => x.User1FBKey == old || x.User2FBKey == old).ToListAsync())
        {
            if (j.User1FBKey == old) j.User1FBKey = oid;
            if (j.User2FBKey == old) j.User2FBKey = oid;
        }

        await _db.SaveChangesAsync();
        if (tx is not null) await tx.CommitAsync();

        _log.LogInformation("[provision] relinked legacy user {UsersKey} to its Entra account", legacy.UsersKey);
        return legacy;
    }

    /// <summary>Entra oids are GUIDs; Firebase uids are 28-char strings. Only the latter relink.</summary>
    public static bool IsLegacyUid(string uid) => !Guid.TryParse(uid, out _);

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
