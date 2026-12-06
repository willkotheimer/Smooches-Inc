using Microsoft.AspNetCore.Mvc;
using SmoochesApp.Services;

namespace SmoochesApp.Controllers;

/// <summary>
/// TRANSITIONAL (phase 1): the list of people you could link with, name + uid only.
/// Users are no longer created/edited/deleted here; sign-in provisions them (see /api/me).
/// Phase 2 replaces linking with invite codes and removes this controller.
/// </summary>
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly IUserService _service;
    public UsersController(IUserService service) => _service = service;

    // GET /api/users  -> everyone except the caller: [{ uid, name }]
    [HttpGet]
    public async Task<ActionResult<List<UserSummary>>> GetDirectory() =>
        await _service.GetDirectoryAsync();
}
