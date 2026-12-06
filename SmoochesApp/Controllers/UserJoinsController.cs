using Microsoft.AspNetCore.Mvc;
using SmoochesApp.Dtos;
using SmoochesApp.Models;
using SmoochesApp.Services;

namespace SmoochesApp.Controllers;

[ApiController]
[Route("api/userjoins")]
// No create endpoint: until phase 2's invite codes, couples are linked by hand with
// Smooches.UI/sql/manual-link-partners.sql. Viewing, confirming and unlinking stay.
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
