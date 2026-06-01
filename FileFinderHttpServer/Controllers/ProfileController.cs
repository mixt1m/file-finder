using FileFinderHttpServer.Core;
using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Validation;

namespace FileFinderHttpServer.Controllers;

[Authorize]
public sealed class ProfileController(UsersRepository users) : BaseController
{
    [HttpGet("/profile")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        var user = await users.GetByIdAsync(sessionUser.Id, ct);
        if (user is null)
            return Unauthorized();

        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Email,
            user.Plan,
            HasGoogle = !string.IsNullOrWhiteSpace(user.GoogleId)
        });
    }

    [HttpPut("/profile")]
    public async Task<IActionResult> Update(ProfileUpdateRequest request, CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        await users.UpdateEmailAsync(sessionUser.Id, request.Email, ct);
        return NoContent();
    }
}

