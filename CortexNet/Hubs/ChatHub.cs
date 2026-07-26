using CortexNet.Data;
using CortexNet.DTOs.Message;
using CortexNet.Models.Enums;
using CortexNet.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CortexNet.Hubs;

public class ChatHub : Hub
{
    public const string ReceiveMessageMethod = "ReceiveMessage";
    public const string UserTypingMethod = "UserTyping";
    public const string UserJoinedMethod = "UserJoined";
    public const string UserLeftMethod = "UserLeft";

    private readonly ChatService _chatService;
    private readonly MessageService _messageService;
    private readonly SupabaseTokenValidator _tokenValidator;
    private readonly AppDbContext _dbContext;

    public ChatHub(ChatService chatService, MessageService messageService, SupabaseTokenValidator tokenValidator, AppDbContext dbContext)
    {
        _chatService = chatService;
        _messageService = messageService;
        _tokenValidator = tokenValidator;
        _dbContext = dbContext;
    }

    public override async Task OnConnectedAsync()
    {
        var token = Context.GetHttpContext()?.Request.Query["token"].FirstOrDefault();
        if (string.IsNullOrEmpty(token))
        {
            Context.Abort();
            return;
        }

        var supabaseUid = await _tokenValidator.ValidateAsync(token);
        if (supabaseUid is null)
        {
            Context.Abort();
            return;
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.SupabaseUid == supabaseUid);
        if (user is null)
        {
            Context.Abort();
            return;
        }

        Context.Items["UserId"] = user.Id;

        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        Context.Items.Remove("UserId");
        return base.OnDisconnectedAsync(exception);
    }

    public async Task JoinChat(Guid chatId)
    {
        var userId = GetUserId();
        if (userId is null) return;

        var isMember = await _chatService.IsMemberAsync(chatId, userId.Value);
        if (!isMember) return;

        await Groups.AddToGroupAsync(Context.ConnectionId, chatId.ToString());
        await Clients.GroupExcept(chatId.ToString(), Context.ConnectionId).SendAsync(UserJoinedMethod, new { userId = userId.Value, chatId });
    }

    public async Task LeaveChat(Guid chatId)
    {
        var userId = GetUserId();
        if (userId is null) return;

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, chatId.ToString());
        await Clients.Group(chatId.ToString()).SendAsync(UserLeftMethod, new { userId = userId.Value, chatId });
    }

    public async Task SendMessage(Guid chatId, string content, int messageType)
    {
        var userId = GetUserId();
        if (userId is null) return;

        var request = new SendMessageRequest
        {
            Content = content,
            MessageType = (MessageType)messageType
        };

        var message = await _messageService.SendMessageAsync(chatId, userId.Value, request);
        await Clients.Group(chatId.ToString()).SendAsync(ReceiveMessageMethod, message);
    }

    public async Task Typing(Guid chatId)
    {
        var userId = GetUserId();
        if (userId is null) return;

        await Clients.GroupExcept(chatId.ToString(), Context.ConnectionId).SendAsync(UserTypingMethod, new { userId = userId.Value, chatId });
    }

    private Guid? GetUserId()
    {
        return Context.Items.TryGetValue("UserId", out var userId) && userId is Guid id ? id : null;
    }
}
