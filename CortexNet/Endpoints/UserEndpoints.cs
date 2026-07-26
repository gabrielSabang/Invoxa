using CortexNet.Data;
using CortexNet.DTOs.Auth;
using CortexNet.Services;
using Microsoft.EntityFrameworkCore;

namespace CortexNet.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/users").RequireAuthorization();

        group.MapPost("/sync", async (SyncUserRequest request, UserService userService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await userService.SyncUserAsync(request);
            return Results.Ok(result);
        });

        group.MapGet("/me", async (UserService userService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var profile = await userService.GetUserProfileAsync(userId.Value);
            return profile is not null ? Results.Ok(profile) : Results.NotFound();
        });

        group.MapPut("/me", async (UpdateProfileRequest request, UserService userService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await userService.UpdateProfileAsync(userId.Value, request);
            return Results.Ok(result);
        });

        group.MapGet("/search", async (string q, UserService userService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var results = await userService.SearchUsersAsync(q);
            return Results.Ok(results);
        });

        group.MapGet("/{id:guid}", async (Guid id, UserService userService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var profile = await userService.GetUserProfileAsync(id);
            return profile is not null ? Results.Ok(profile) : Results.NotFound();
        });
    }

    private static async Task<Guid?> GetUserIdAsync(HttpContext context)
    {
        var tokenValidator = context.RequestServices.GetRequiredService<SupabaseTokenValidator>();
        var dbContext = context.RequestServices.GetRequiredService<AppDbContext>();

        var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
        if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
            return null;

        var token = authHeader["Bearer ".Length..].Trim();
        var supabaseUid = await tokenValidator.ValidateAsync(token);
        if (supabaseUid is null) return null;

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.SupabaseUid == supabaseUid);
        return user?.Id;
    }
}
