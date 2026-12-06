using System.Net;
using System.Net.Http.Json;
using SmoochesApp.Models;
using SmoochesApp.Services;
using Xunit;

namespace SmoochesApp.Tests.Integration;

// Users 1 and 2 are confirmed partners; user 3 is signed in but linked to nobody.
// The fixture is shared across these tests, so tests that write create their own rows.
public class SmoochesApiTests : IClassFixture<SmoochesWebAppFactory>
{
    private readonly SmoochesWebAppFactory _factory;
    private readonly HttpClient _anon;
    private readonly HttpClient _user1;
    private readonly HttpClient _user2;
    private readonly HttpClient _outsider;

    public SmoochesApiTests(SmoochesWebAppFactory factory)
    {
        _factory = factory;
        _anon = factory.CreateClient();
        _user1 = factory.ClientAs(TestData.User1Uid);
        _user2 = factory.ClientAs(TestData.User2Uid);
        _outsider = factory.ClientAs(TestData.User3Uid);
    }

    // ---------------------------------------------------------------- auth

    [Fact]
    public async Task Health_is_anonymous()
    {
        var body = await _anon.GetFromJsonAsync<HealthResponse>("/api/health");
        Assert.Equal("ok", body!.Status);
    }

    [Theory]
    [InlineData("/api/services")]
    [InlineData("/api/todos")]
    [InlineData("/api/reviews")]
    [InlineData("/api/userjoins")]
    [InlineData("/api/me")]
    public async Task Everything_else_requires_a_token(string url)
    {
        var response = await _anon.GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ------------------------------------------------------------ services

    [Fact]
    public async Task Services_without_uid_are_mine_and_my_partners_only()
    {
        var services = await _user1.GetFromJsonAsync<List<Service>>("/api/services");
        var keys = services!.Select(s => s.ServicesKey).ToHashSet();

        Assert.Contains("svc-1", keys);
        Assert.Contains("svc-2", keys);
        Assert.DoesNotContain("svc-3", keys); // the outsider's
    }

    [Fact]
    public async Task Services_filter_by_partner_uid()
    {
        var services = await _user1.GetFromJsonAsync<List<Service>>($"/api/services?uid={TestData.User2Uid}");
        Assert.Contains(services!, s => s.ServicesKey == "svc-2");
        Assert.All(services!, s => Assert.Equal(TestData.User2Uid, s.Uid));
    }

    [Fact]
    public async Task Outsider_sees_nothing_of_the_couple()
    {
        var byUid = await _outsider.GetFromJsonAsync<List<Service>>($"/api/services?uid={TestData.User1Uid}");
        Assert.Empty(byUid!);

        var byKey = await _outsider.GetAsync("/api/services/svc-1");
        Assert.Equal(HttpStatusCode.NotFound, byKey.StatusCode);

        var todos = await _outsider.GetFromJsonAsync<List<ToDo>>($"/api/todos?uid={TestData.User2Uid}");
        Assert.Empty(todos!);

        var reviews = await _outsider.GetFromJsonAsync<List<Review>>("/api/reviews");
        Assert.DoesNotContain(reviews!, r => r.ReviewsKey == "review-1");
    }

    [Fact]
    public async Task Get_unknown_service_returns_404()
    {
        var response = await _user1.GetAsync("/api/services/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_service_belongs_to_the_caller_whatever_uid_is_sent()
    {
        var create = await _user1.PostAsJsonAsync("/api/services",
            new { servicesKey = "", uid = TestData.User2Uid, name = "Walk the dog", description = "twice" });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<Service>();
        Assert.False(string.IsNullOrWhiteSpace(created!.ServicesKey));
        Assert.Equal(TestData.User1Uid, created.Uid); // not the uid in the body

        var fetched = await _user1.GetFromJsonAsync<Service>($"/api/services/{created.ServicesKey}");
        Assert.Equal("Walk the dog", fetched!.Name);
    }

    [Fact]
    public async Task Patch_service_updates_only_supplied_fields()
    {
        var created = await CreateServiceAs(_user1, "Original", "keep-me");

        var patch = await _user1.PatchAsJsonAsync($"/api/services/{created.ServicesKey}", new { name = "Renamed" });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var updated = await patch.Content.ReadFromJsonAsync<Service>();
        Assert.Equal("Renamed", updated!.Name);
        Assert.Equal("keep-me", updated.Description); // untouched
    }

    [Fact]
    public async Task Partner_can_read_but_not_change_my_service()
    {
        var mine = await CreateServiceAs(_user1, "Mine", "hands off");

        var read = await _user2.GetAsync($"/api/services/{mine.ServicesKey}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        var patch = await _user2.PatchAsJsonAsync($"/api/services/{mine.ServicesKey}", new { name = "Hijacked" });
        Assert.Equal(HttpStatusCode.NotFound, patch.StatusCode);

        var delete = await _user2.DeleteAsync($"/api/services/{mine.ServicesKey}");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Delete_service_removes_it()
    {
        var created = await CreateServiceAs(_user1, "Temp", "gone soon");

        var delete = await _user1.DeleteAsync($"/api/services/{created.ServicesKey}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var afterDelete = await _user1.GetAsync($"/api/services/{created.ServicesKey}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    // --------------------------------------------------------------- todos

    [Fact]
    public async Task Todos_filter_by_assignee_uid()
    {
        var todos = await _user1.GetFromJsonAsync<List<ToDo>>($"/api/todos?uid={TestData.User2Uid}");
        Assert.Contains(todos!, t => t.TodosKey == "todo-1");
        Assert.All(todos!, t => Assert.Equal(TestData.User2Uid, t.Uid));
    }

    [Fact]
    public async Task Ordering_always_goes_from_caller_to_partner()
    {
        var create = await _user1.PostAsJsonAsync("/api/todos",
            new { taskId = "svc-2", uid = TestData.User3Uid, requesterId = TestData.User3Uid, status = "pending" });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var todo = await create.Content.ReadFromJsonAsync<ToDo>();
        Assert.Equal(TestData.User2Uid, todo!.Uid);          // the partner, not the body's uid
        Assert.Equal(TestData.User1Uid, todo.RequesterId);   // the caller, not the body's requesterId
    }

    [Fact]
    public async Task Cannot_order_a_service_that_isnt_your_partners()
    {
        var own = await _user1.PostAsJsonAsync("/api/todos", new { taskId = "svc-1" });
        Assert.Equal(HttpStatusCode.BadRequest, own.StatusCode);

        var outsiders = await _user1.PostAsJsonAsync("/api/todos", new { taskId = "svc-3" });
        Assert.Equal(HttpStatusCode.BadRequest, outsiders.StatusCode);
    }

    [Fact]
    public async Task Cannot_order_without_a_partner()
    {
        var response = await _outsider.PostAsJsonAsync("/api/todos", new { taskId = "svc-1" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ------------------------------------------------------------- reviews

    [Fact]
    public async Task Review_is_written_as_the_caller()
    {
        var create = await _user2.PostAsJsonAsync("/api/reviews",
            new { uid = TestData.User1Uid, serviceid = "svc-1", toDoid = "x", reviewStars = "4", reviewText = "ok", dateTime = "now" });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var review = await create.Content.ReadFromJsonAsync<Review>();
        Assert.Equal(TestData.User2Uid, review!.Uid);
    }

    // ----------------------------------------------------- users and links

    [Fact]
    public async Task No_endpoint_lists_users_and_links_cant_be_created_via_the_api()
    {
        // The old "pick a user" directory is gone (it leaked everyone's name/email).
        var users = await _user1.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.NotFound, users.StatusCode);

        // Until phase 2's invite codes, links are made by hand in SQL.
        var create = await _user1.PostAsJsonAsync("/api/userjoins", new { user2FBKey = TestData.User3Uid });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, create.StatusCode);
    }

    [Fact]
    public async Task Userjoins_only_ever_return_my_own_links()
    {
        var mine = await _user1.GetFromJsonAsync<List<UserJoin>>($"/api/userjoins?uid={TestData.User3Uid}");
        Assert.Single(mine!);
        Assert.Equal("join-1", mine![0].UserJoinsKey);

        var outsiders = await _outsider.GetFromJsonAsync<List<UserJoin>>($"/api/userjoins?uid={TestData.User1Uid}");
        Assert.Empty(outsiders!);
    }

    [Fact]
    public async Task Me_link_resolves_the_partner()
    {
        var link = await _user1.GetFromJsonAsync<LinkView>("/api/me/link");
        Assert.Equal("join-1", link!.Join!.UserJoinsKey);
        Assert.Equal(TestData.User2Uid, link.Partner!.Uid);
        Assert.Equal("Rachel", link.Partner.Name);
    }

    [Fact]
    public async Task Provision_returns_the_existing_user()
    {
        var response = await _user1.PostAsJsonAsync("/api/me/provision", new { name = "Ignored" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var me = await response.Content.ReadFromJsonAsync<User>();
        Assert.Equal("user-1", me!.UsersKey);
        Assert.Equal("William", me.Name); // existing name kept
    }

    [Fact]
    public async Task Provision_without_an_email_claim_is_refused_for_new_users()
    {
        var stranger = _factory.ClientAs(Guid.NewGuid().ToString());
        var response = await stranger.PostAsJsonAsync("/api/me/provision", new { name = "New" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("email claim", await response.Content.ReadAsStringAsync());
    }

    private static async Task<Service> CreateServiceAs(HttpClient client, string name, string description)
    {
        var create = await client.PostAsJsonAsync("/api/services", new { name, description });
        create.EnsureSuccessStatusCode();
        return (await create.Content.ReadFromJsonAsync<Service>())!;
    }

    private record HealthResponse(string Status, string Time);
}
