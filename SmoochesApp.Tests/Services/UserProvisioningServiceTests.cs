using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmoochesApp.Auth;
using SmoochesApp.Data;
using SmoochesApp.Models;
using SmoochesApp.Services;
using Xunit;

namespace SmoochesApp.Tests.Services;

/// <summary>
/// First-sign-in provisioning and the one-time relink of pre-Entra (Firebase-keyed) data.
/// Runs against a real EF context (in-memory) because the relink touches every table.
/// </summary>
public class UserProvisioningServiceTests
{
    private const string LegacyUid = "FbUid0000000000000000000abc"; // Firebase-shaped
    private const string PartnerLegacyUid = "FbUid0000000000000000000xyz";
    private static readonly string Oid = Guid.NewGuid().ToString();

    private readonly SmoochesDbContext _db = new(new DbContextOptionsBuilder<SmoochesDbContext>()
        .UseInMemoryDatabase("provision-" + Guid.NewGuid().ToString("N")).Options);

    private record Caller(string Uid, string? Email, string? Name = null) : ICurrentUser;

    private UserProvisioningService Sut(string? email = "will@example.com", string? name = null, string? oid = null) =>
        new(_db, new Caller(oid ?? Oid, email, name), NullLogger<UserProvisioningService>.Instance);

    private void SeedLegacyCouple()
    {
        _db.Users.AddRange(
            new User { UsersKey = "u1", Uid = LegacyUid, Email = "Will@Example.com", Name = "Will" },
            new User { UsersKey = "u2", Uid = PartnerLegacyUid, Email = "rach@example.com", Name = "Rach" });
        _db.Services.Add(new Service { ServicesKey = "s1", Uid = LegacyUid, Name = "Coffee" });
        _db.Todos.AddRange(
            new ToDo { TodosKey = "t-assigned", Uid = LegacyUid, RequesterId = PartnerLegacyUid },
            new ToDo { TodosKey = "t-requested", Uid = PartnerLegacyUid, RequesterId = LegacyUid });
        _db.Reviews.Add(new Review { ReviewsKey = "r1", Uid = LegacyUid });
        _db.UserJoins.Add(new UserJoin { UserJoinsKey = "j1", User1FBKey = LegacyUid, User2FBKey = PartnerLegacyUid, Confirm = true });
        _db.SaveChanges();
    }

    [Fact]
    public async Task Relinks_every_reference_from_the_legacy_uid_to_the_oid()
    {
        SeedLegacyCouple();

        var me = await Sut().ProvisionAsync(null);

        Assert.Equal("u1", me.UsersKey);
        Assert.Equal(Oid, me.Uid);
        Assert.Equal(LegacyUid, me.LegacyFirebaseUid);
        Assert.NotNull(me.RelinkedAt);

        Assert.Equal(Oid, _db.Services.Single(s => s.ServicesKey == "s1").Uid);
        Assert.Equal(Oid, _db.Todos.Single(t => t.TodosKey == "t-assigned").Uid);
        Assert.Equal(Oid, _db.Todos.Single(t => t.TodosKey == "t-requested").RequesterId);
        Assert.Equal(Oid, _db.Reviews.Single().Uid);
        Assert.Equal(Oid, _db.UserJoins.Single().User1FBKey);

        // The partner, who hasn't signed in yet, is untouched; their own first sign-in relinks them.
        Assert.Equal(PartnerLegacyUid, _db.UserJoins.Single().User2FBKey);
        Assert.Equal(PartnerLegacyUid, _db.Todos.Single(t => t.TodosKey == "t-assigned").RequesterId);
        Assert.False(_db.Users.Any(u => u.Uid == LegacyUid));
    }

    [Fact]
    public async Task Both_partners_relinking_in_either_order_keeps_them_linked()
    {
        SeedLegacyCouple();
        var partnerOid = Guid.NewGuid().ToString();

        await Sut(email: "rach@example.com", oid: partnerOid).ProvisionAsync(null);
        await Sut().ProvisionAsync(null);

        var join = _db.UserJoins.Single();
        Assert.Equal(Oid, join.User1FBKey);
        Assert.Equal(partnerOid, join.User2FBKey);
        Assert.True(join.Confirm);
    }

    [Fact]
    public async Task Second_sign_in_returns_the_same_user_without_relinking_again()
    {
        SeedLegacyCouple();
        var first = await Sut().ProvisionAsync(null);

        var second = await Sut().ProvisionAsync("Other Name");

        Assert.Equal(first.UsersKey, second.UsersKey);
        Assert.Equal("Will", second.Name); // an existing name is never overwritten
        Assert.Equal(2, _db.Users.Count());
    }

    [Fact]
    public async Task Creates_a_new_user_when_no_legacy_account_matches()
    {
        var me = await Sut(email: "new@example.com", name: "New Person").ProvisionAsync("Ignored");

        Assert.Equal(Oid, me.Uid);
        Assert.Equal("new@example.com", me.Email);
        Assert.Equal("New Person", me.Name); // token name wins over the body
        Assert.Null(me.LegacyFirebaseUid);
    }

    [Fact]
    public async Task Uses_the_client_name_only_when_the_token_has_none()
    {
        var me = await Sut(email: "new@example.com", name: null).ProvisionAsync("From Id Token");
        Assert.Equal("From Id Token", me.Name);
    }

    [Fact]
    public async Task Never_relinks_when_two_legacy_accounts_share_the_email()
    {
        _db.Users.AddRange(
            new User { UsersKey = "a", Uid = "FbUidAAAAAAAAAAAAAAAAAAAAAA1", Email = "dup@example.com" },
            new User { UsersKey = "b", Uid = "FbUidBBBBBBBBBBBBBBBBBBBBBB2", Email = "DUP@example.com" });
        _db.SaveChanges();

        var me = await Sut(email: "dup@example.com").ProvisionAsync(null);

        Assert.NotEqual("a", me.UsersKey);
        Assert.NotEqual("b", me.UsersKey);
        Assert.Equal(3, _db.Users.Count());
    }

    [Fact]
    public async Task Never_takes_over_an_account_that_already_belongs_to_an_entra_user()
    {
        var otherOid = Guid.NewGuid().ToString();
        _db.Users.Add(new User { UsersKey = "taken", Uid = otherOid, Email = "will@example.com" });
        _db.SaveChanges();

        var me = await Sut().ProvisionAsync(null);

        Assert.NotEqual("taken", me.UsersKey);
        Assert.Equal(otherOid, _db.Users.Single(u => u.UsersKey == "taken").Uid);
    }

    [Fact]
    public async Task Refuses_to_provision_a_new_user_without_an_email_claim()
    {
        var ex = await Assert.ThrowsAsync<ApiRuleException>(() => Sut(email: null).ProvisionAsync("Name"));
        Assert.Equal(400, ex.StatusCode);
        Assert.Empty(_db.Users);
    }

    [Theory]
    [InlineData("FbUid0000000000000000000abc", true)]
    [InlineData("uid-user-1", true)]
    [InlineData("8f14e45f-ceea-467f-a8b6-2b5e1c1a9d01", false)]
    public void Only_non_guid_uids_count_as_legacy(string uid, bool legacy) =>
        Assert.Equal(legacy, UserProvisioningService.IsLegacyUid(uid));
}
