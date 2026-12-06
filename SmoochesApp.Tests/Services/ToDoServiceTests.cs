using Moq;
using SmoochesApp.Auth;
using SmoochesApp.Dtos;
using SmoochesApp.Models;
using SmoochesApp.Repositories;
using SmoochesApp.Services;
using Xunit;

namespace SmoochesApp.Tests.Services;

public class ToDoServiceTests
{
    private readonly Mock<IToDoRepository> _repo = new();
    private readonly Mock<IServiceRepository> _services = new();
    private ToDoService Sut(string? partner = FakeScope.Partner) =>
        new(_repo.Object, _services.Object, new FakeScope(partner));

    private void PartnerOffers(string key, bool active = true) =>
        _services.Setup(s => s.GetByKeyAsync(key))
                 .ReturnsAsync(new Service { ServicesKey = key, Uid = FakeScope.Partner, Active = active });

    [Fact]
    public async Task UpdateAsync_complete_task_sets_only_completedTime()
    {
        // Mirrors the client's useCompleteTask PATCH { completedTime }.
        var existing = new ToDo { TodosKey = "t1", Uid = FakeScope.Me, RequesterId = FakeScope.Partner, Status = "pending", CompletedTime = "" };
        _repo.Setup(r => r.GetByKeyAsync("t1")).ReturnsAsync(existing);
        _repo.Setup(r => r.UpdateAsync(It.IsAny<ToDo>())).ReturnsAsync((ToDo t) => t);

        await Sut().UpdateAsync("t1", new ToDoUpdateDto { CompletedTime = "Mon Jul 07 2026" });

        Assert.Equal("Mon Jul 07 2026", existing.CompletedTime);
        Assert.Equal("pending", existing.Status); // untouched
        Assert.False(existing.Hidden);             // untouched
    }

    [Fact]
    public async Task UpdateAsync_hide_task_sets_only_hidden()
    {
        // Mirrors useHideTask PATCH { hidden: true }, from the requester's side.
        var existing = new ToDo { TodosKey = "t1", Uid = FakeScope.Partner, RequesterId = FakeScope.Me, CompletedTime = "done" };
        _repo.Setup(r => r.GetByKeyAsync("t1")).ReturnsAsync(existing);
        _repo.Setup(r => r.UpdateAsync(It.IsAny<ToDo>())).ReturnsAsync((ToDo t) => t);

        await Sut().UpdateAsync("t1", new ToDoUpdateDto { Hidden = true });

        Assert.True(existing.Hidden);
        Assert.Equal("done", existing.CompletedTime); // untouched
    }

    [Fact]
    public async Task UpdateAsync_refuses_a_todo_im_not_part_of()
    {
        _repo.Setup(r => r.GetByKeyAsync("t9")).ReturnsAsync(new ToDo { TodosKey = "t9", Uid = "x", RequesterId = "y" });

        Assert.Null(await Sut().UpdateAsync("t9", new ToDoUpdateDto { Hidden = true }));
        _repo.Verify(r => r.UpdateAsync(It.IsAny<ToDo>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_orders_from_the_partner_as_the_caller()
    {
        PartnerOffers("svc-p");
        _repo.Setup(r => r.AddAsync(It.IsAny<ToDo>())).ReturnsAsync((ToDo t) => t);

        var created = await Sut().CreateAsync(new ToDo { TodosKey = "", Uid = "spoofed", RequesterId = "spoofed", TaskId = "svc-p" });

        Assert.False(string.IsNullOrWhiteSpace(created.TodosKey));
        Assert.Equal(FakeScope.Partner, created.Uid);
        Assert.Equal(FakeScope.Me, created.RequesterId);
        _repo.Verify(r => r.AddAsync(It.IsAny<ToDo>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_requires_a_partner()
    {
        await Assert.ThrowsAsync<ApiRuleException>(() =>
            Sut(partner: null).CreateAsync(new ToDo { TaskId = "svc-p" }));
    }

    [Fact]
    public async Task CreateAsync_rejects_an_inactive_service()
    {
        PartnerOffers("svc-off", active: false);

        await Assert.ThrowsAsync<ApiRuleException>(() => Sut().CreateAsync(new ToDo { TaskId = "svc-off" }));
        _repo.Verify(r => r.AddAsync(It.IsAny<ToDo>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_rejects_a_service_the_partner_doesnt_own()
    {
        _services.Setup(s => s.GetByKeyAsync("mine"))
                 .ReturnsAsync(new Service { ServicesKey = "mine", Uid = FakeScope.Me, Active = true });

        await Assert.ThrowsAsync<ApiRuleException>(() => Sut().CreateAsync(new ToDo { TaskId = "mine" }));
    }
}
