using Microsoft.AspNetCore.Mvc;
using SmoochesApp.Models;
using SmoochesApp.Services;

namespace SmoochesApp.Controllers;

/// <summary>The signed-in caller. Identity always comes from the access token.</summary>
[ApiController]
[Route("api/me")]
public class MeController : ControllerBase
{
    private readonly IUserProvisioningService _provisioning;
    private readonly IUserService _users;

    public MeController(IUserProvisioningService provisioning, IUserService users)
    {
        _provisioning = provisioning;
        _users = users;
    }

    public record ProvisionRequest(string? Name);

    // POST /api/me/provision  -> find-or-create (and relink) the caller. Call after each sign-in.
    [HttpPost("provision")]
    public async Task<ActionResult<User>> Provision([FromBody] ProvisionRequest? body) =>
        await _provisioning.ProvisionAsync(body?.Name);

    // GET /api/me  -> the caller's Users row (404 until provisioned)
    [HttpGet]
    public async Task<ActionResult<User>> Get() =>
        await _users.GetMeAsync() is { } me ? me : NotFound(new { error = "Not provisioned yet" });

    // GET /api/me/link  -> { join, partner } for the caller's pending or confirmed link
    [HttpGet("link")]
    public async Task<ActionResult<LinkView>> Link() => await _users.GetLinkAsync();
}
