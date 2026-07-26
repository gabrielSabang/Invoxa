using CortexNet.DTOs.Message;
using CortexNet.Models.Enums;

namespace CortexNet.DTOs.Chat;

public record CreateChatRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
    public ChatType ChatType { get; init; }
    public List<Guid>? MemberIds { get; init; }
}

public record AddMemberRequest
{
    public Guid UserId { get; init; }
}

public record UpdateMemberRoleRequest
{
    public ChatMemberRole Role { get; init; }
}

public record UpdateChatRequest
{
    public string? Name { get; init; }
    public string? Description { get; init; }
}

public record MuteChatRequest
{
    public bool IsMuted { get; init; }
}

public record ChatResponse
{
    public Guid Id { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? InviteLink { get; init; }
    public ChatType ChatType { get; init; }
    public Guid CreatedBy { get; init; }
    public string CreatorUsername { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public List<ChatMemberDto> Members { get; init; } = new();
    public MessageDto? LastMessage { get; init; }
    public int UnreadCount { get; init; }
}

public record ChatMemberDto
{
    public Guid UserId { get; init; }
    public string Username { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string? AvatarUrl { get; init; }
    public ChatMemberRole Role { get; init; }
    public bool IsMuted { get; init; }
    public bool IsOnline { get; init; }
    public DateTime JoinedAt { get; init; }
}

public record MessageDto
{
    public Guid Id { get; init; }
    public Guid ChatId { get; init; }
    public Guid SenderId { get; init; }
    public string SenderUsername { get; init; } = string.Empty;
    public string? SenderAvatarUrl { get; init; }
    public string? Content { get; init; }
    public MessageType MessageType { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? EditedAt { get; init; }
    public List<AttachmentDto> Attachments { get; init; } = new();
    public List<ReactionDto> Reactions { get; init; } = new();
    public bool IsRead { get; init; }
}
