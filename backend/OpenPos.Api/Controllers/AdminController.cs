using Microsoft.AspNetCore.Mvc;
using OpenPos.Api.Auth;

namespace OpenPos.Api.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IConfiguration _config;
    public AdminController(IConfiguration config) => _config = config;

    /// <summary>Whether an admin key is required at all (UI can skip login if not).</summary>
    [HttpGet("auth-required")]
    public IActionResult AuthRequired() =>
        Ok(new { required = !string.IsNullOrWhiteSpace(_config["Admin:ApiKey"]) });

    /// <summary>Validate the supplied admin key. 200 if OK, 401 otherwise.</summary>
    [HttpGet("ping")]
    [AdminAuthorize]
    public IActionResult Ping() => Ok(new { ok = true });
}
