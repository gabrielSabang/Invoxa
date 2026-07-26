using CortexNet.Models.Enums;

namespace CortexNet.DTOs.Message;

public record SendMessageRequest
{
    public string? Content { get; init; }
    public MessageType MessageType { get; init; } = MessageType.Text;
    public List<AttachmentUpload>? Attachments { get; init; }
}

public record AttachmentUpload
{
    public string FileName { get; init; } = string.Empty;
    public string FileType { get; init; } = string.Empty;
    public long FileSize { get; init; }
    public string FileBase64 { get; init; } = string.Empty;
}

public record EditMessageRequest
{
    public string Content { get; init; } = string.Empty;
}

public record AddReactionRequest
{
    public string Emoji { get; init; } = string.Empty;
}

public record AttachmentDto
{
    public Guid Id { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string FileType { get; init; } = string.Empty;
    public long FileSize { get; init; }
}

public record ReactionDto
{
    public string Emoji { get; init; } = string.Empty;
    public Guid UserId { get; init; }
    public string Username { get; init; } = string.Empty;
}

public record UnreadCountResponse
{
    public Guid ChatId { get; init; }
    public int Count { get; init; }
}
