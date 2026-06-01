using FileFinderHttpServer.Core;
using FileFinderHttpServer.Middleware;
using FileFinderHttpServer.Repositories;

namespace FileFinderHttpServer.Controllers;

[Authorize]
public sealed class SubscriptionController(UsersRepository users) : BaseController
{
    [HttpPost("/subscription/upgrade")]
    public async Task<IActionResult> Upgrade(CancellationToken ct)
    {
        var user = HttpContext.AuthUser!;
        await users.UpdatePlanAsync(user.Id, "plus", ct);
        return Ok(new { plan = "plus" });
    }

    [HttpPost("/subscription/cancel")]
    public async Task<IActionResult> Cancel(CancellationToken ct)
    {
        var user = HttpContext.AuthUser!;
        await users.UpdatePlanAsync(user.Id, "free", ct);
        return Ok(new { plan = "free" });
    }
}
