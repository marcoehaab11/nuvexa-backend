using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Nuvexa.Api.Controllers;

[ApiController, Route("api/admin/auth")]
public sealed class AdminAuthController(SignInManager<IdentityUser> signInManager, UserManager<IdentityUser> userManager) : ControllerBase
{
    public sealed record LoginRequest(string Email, string Password);

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("public-write")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.EmailConfirmed || !user.LockoutEnabled) return Unauthorized();
        var result = await signInManager.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded ? NoContent() : Unauthorized();
    }

    [HttpPost("logout"), Authorize]
    public async Task<IActionResult> Logout() { await signInManager.SignOutAsync(); return NoContent(); }

    [HttpGet("me"), Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await userManager.GetUserAsync(User); if (user is null) return Unauthorized();
        return Ok(new { user.Id, user.Email, Roles = await userManager.GetRolesAsync(user) });
    }
}
