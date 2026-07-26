using CortexNet.Data;
using CortexNet.DTOs.Chat;
using CortexNet.Services;
using Microsoft.EntityFrameworkCore;

namespace CortexNet.Endpoints;

public static class ChatEndpoints
{
    public static void MapChatEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/chats").RequireAuthorization();

        group.MapPost("/", async (CreateChatRequest request, ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await chatService.CreateChatAsync(userId.Value, request);
            return Results.Created($"/api/chats/{result.Id}", result);
        });

        group.MapGet("/", async (ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var chats = await chatService.GetUserChatsAsync(userId.Value);
            return Results.Ok(chats);
        });

        group.MapGet("/{id:guid}", async (Guid id, ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var chat = await chatService.GetChatByIdAsync(id, userId.Value);
            return chat is not null ? Results.Ok(chat) : Results.NotFound();
        });

        group.MapPut("/{id:guid}", async (Guid id, UpdateChatRequest request, ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await chatService.UpdateChatAsync(id, userId.Value, request.Name, request.Description);
            return result is not null ? Results.Ok(result) : Results.NotFound();
        });

        group.MapDelete("/{id:guid}", async (Guid id, ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var success = await chatService.DeleteChatAsync(id, userId.Value);
            return success ? Results.NoContent() : Results.NotFound();
        });

        group.MapPost("/join/{inviteLink}", async (string inviteLink, ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await chatService.JoinGroupByInviteLinkAsync(inviteLink, userId.Value);
            return result is not null ? Results.Ok(result) : Results.NotFound();
        });

        group.MapPost("/{id:guid}/members", async (Guid id, AddMemberRequest request, ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await chatService.AddMemberAsync(id, userId.Value, request.UserId);
            return result is not null ? Results.Ok(result) : Results.BadRequest();
        });

        group.MapDelete("/{id:guid}/members/{userId:guid}", async (Guid id, Guid userId, ChatService chatService, HttpContext context) =>
        {
            var currentUserId = await GetUserIdAsync(context);
            if (currentUserId is null) return Results.Unauthorized();

            var success = await chatService.RemoveMemberAsync(id, userId, currentUserId.Value);
            return success ? Results.NoContent() : Results.NotFound();
        });

        group.MapPut("/{id:guid}/members/{userId:guid}/role", async (Guid id, Guid userId, UpdateMemberRoleRequest request, ChatService chatService, HttpContext context) =>
        {
            var currentUserId = await GetUserIdAsync(context);
            if (currentUserId is null) return Results.Unauthorized();

            var result = await chatService.UpdateMemberRoleAsync(id, currentUserId.Value, userId, request.Role);
            return result is not null ? Results.Ok(result) : Results.BadRequest();
        });

        group.MapPut("/{id:guid}/mute", async (Guid id, MuteChatRequest request, ChatService chatService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var success = await chatService.MuteChatAsync(id, userId.Value, request.IsMuted);
            return success ? Results.Ok() : Results.NotFound();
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
