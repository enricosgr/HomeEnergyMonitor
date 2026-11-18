using Microsoft.AspNetCore.Identity;

namespace EnergyMonitor.Api.Endpoints;

public record LoginRequest(string Username, string Password, bool RememberMe);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth");

        g.MapPost("/login", async (LoginRequest req, SignInManager<IdentityUser> signIn) =>
        {
            if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrEmpty(req.Password))
                return Results.BadRequest();
            var result = await signIn.PasswordSignInAsync(req.Username.Trim(), req.Password, req.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded) return Results.Ok(new { username = req.Username.Trim() });
            // Same message for unknown user and wrong password to avoid user enumeration.
            return Results.Json(new { error = result.IsLockedOut ? "locked" : "invalid" }, statusCode: 401);
        }).RequireRateLimiting("login");

        g.MapPost("/logout", async (SignInManager<IdentityUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        });

        g.MapGet("/me", (HttpContext ctx) => Results.Ok(new { username = ctx.User.Identity!.Name }))
            .RequireAuthorization();

        g.MapPost("/change-password", async (ChangePasswordRequest req, HttpContext ctx,
            UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn) =>
        {
            var user = await users.GetUserAsync(ctx.User);
            if (user is null) return Results.Unauthorized();
            var r = await users.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
            if (!r.Succeeded) return Results.BadRequest(new { errors = r.Errors.Select(e => e.Description) });
            await signIn.RefreshSignInAsync(user); // security stamp changed: other sessions get invalidated
            return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting("login");
    }
}
