using Microsoft.AspNetCore.Mvc;
using SmoochesApp.Dtos;
using SmoochesApp.Models;
using SmoochesApp.Services;

namespace SmoochesApp.Controllers;

[ApiController]
[Route("api/userjoins")]
public class UserJoinsController : ControllerBase
{
    private readonly IUserJoinService _service;
    public UserJoinsController(IUserJoinService service) => _service = service;

    // GET /api/userjoins  -> only links the caller is part of (any ?uid= is ignored)
    [HttpGet]
    public async Task<ActionResult<List<UserJoin>>> GetMine() => await _service.GetMineAsync();

    [HttpGet("{id}")]
    public async Task<ActionResult<UserJoin>> GetById(string id)
    {
        var join = await _service.GetByKeyAsync(id);
        return join is null ? NotFound(new { error = "UserJoin not found" }) : Ok(join);
    }

    // POST /api/userjoins { user2FBKey }  -> link request from the caller
    [HttpPost]
    public async Task<ActionResult<UserJoin>> Create([FromBody] UserJoin input) =>
        StatusCode(StatusCodes.Status201Created, await _service.CreateAsync(input));

    // PATCH /api/userjoins/{id} { confirm: true }  -> only the invitee
    [HttpPatch("{id}")]
    public async Task<ActionResult<UserJoin>> Update(string id, [FromBody] UserJoinUpdateDto changes)
    {
        var updated = await _service.UpdateAsync(id, changes);
        return updated is null ? NotFound(new { error = "UserJoin not found" }) : Ok(updated);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id) =>
        await _service.DeleteAsync(id) ? NoContent() : NotFound(new { error = "UserJoin not found" });
}
