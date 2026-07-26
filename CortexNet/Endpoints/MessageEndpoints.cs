using CortexNet.Data;
using CortexNet.DTOs.Message;
using CortexNet.Services;
using Microsoft.EntityFrameworkCore;

namespace CortexNet.Endpoints;

public static class MessageEndpoints
{
    public static void MapMessageEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api").RequireAuthorization();

        group.MapPost("/chats/{chatId:guid}/messages", async (Guid chatId, SendMessageRequest request, MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await messageService.SendMessageAsync(chatId, userId.Value, request);
            return Results.Created($"/api/messages/{result.Id}", result);
        });

        group.MapGet("/chats/{chatId:guid}/messages", async (Guid chatId, int? page, int? pageSize, MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var messages = await messageService.GetMessagesAsync(chatId, userId.Value, page ?? 1, pageSize ?? 50);
            return Results.Ok(messages);
        });

        group.MapPut("/messages/{id:guid}", async (Guid id, EditMessageRequest request, MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await messageService.EditMessageAsync(id, userId.Value, request.Content);
            return result is not null ? Results.Ok(result) : Results.NotFound();
        });

        group.MapDelete("/messages/{id:guid}", async (Guid id, MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var success = await messageService.DeleteMessageAsync(id, userId.Value);
            return success ? Results.NoContent() : Results.NotFound();
        });

        group.MapPost("/messages/{id:guid}/reactions", async (Guid id, AddReactionRequest request, MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await messageService.AddReactionAsync(id, userId.Value, request.Emoji);
            return result is not null ? Results.Ok(result) : Results.BadRequest();
        });

        group.MapDelete("/messages/{id:guid}/reactions/{emoji}", async (Guid id, string emoji, MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var result = await messageService.RemoveReactionAsync(id, userId.Value, emoji);
            return Results.Ok(result);
        });

        group.MapPost("/messages/{id:guid}/read", async (Guid id, MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            await messageService.MarkAsReadAsync(id, userId.Value);
            return Results.Ok();
        });

        group.MapGet("/chats/unread", async (MessageService messageService, HttpContext context) =>
        {
            var userId = await GetUserIdAsync(context);
            if (userId is null) return Results.Unauthorized();

            var counts = await messageService.GetUnreadCountsAsync(userId.Value);
            return Results.Ok(counts);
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
