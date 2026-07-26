using CortexNet.Data;
using CortexNet.Models;
using CortexNet.Models.Enums;
using CortexNet.DTOs.Chat;
using CortexNet.DTOs.Message;
using Microsoft.EntityFrameworkCore;

namespace CortexNet.Services;

public class MessageService
{
    private readonly AppDbContext _context;

    public MessageService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<MessageDto> SendMessageAsync(Guid chatId, Guid senderId, SendMessageRequest request)
    {
        var isMember = await _context.ChatMembers
            .AnyAsync(cm => cm.ChatId == chatId && cm.UserId == senderId);

        if (!isMember)
            throw new InvalidOperationException("User is not a member of this chat");

        var message = new Message
        {
            ChatId = chatId,
            SenderId = senderId,
            Content = request.Content,
            MessageType = request.MessageType
        };

        _context.Messages.Add(message);

        if (request.Attachments != null && request.Attachments.Count > 0)
        {
            foreach (var attachment in request.Attachments)
            {
                var fileData = Convert.FromBase64String(attachment.FileBase64);
                message.Attachments.Add(new MessageAttachment
                {
                    MessageId = message.Id,
                    FileName = attachment.FileName,
                    FileType = attachment.FileType,
                    FileSize = attachment.FileSize,
                    FileData = fileData
                });
            }
        }

        await _context.SaveChangesAsync();

        var sender = await _context.Users.FindAsync(senderId);
        message.Sender = sender!;

        return await MapToMessageDtoAsync(message, senderId);
    }

    public async Task<List<MessageDto>> GetMessagesAsync(Guid chatId, Guid userId, int page = 1, int pageSize = 50)
    {
        var isMember = await _context.ChatMembers
            .AnyAsync(cm => cm.ChatId == chatId && cm.UserId == userId);

        if (!isMember)
            throw new InvalidOperationException("User is not a member of this chat");

        var messages = await _context.Messages
            .Where(m => m.ChatId == chatId)
            .Include(m => m.Sender)
            .Include(m => m.Attachments)
            .Include(m => m.Reactions)
                .ThenInclude(r => r.User)
            .OrderByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var result = new List<MessageDto>();
        foreach (var message in messages)
        {
            result.Add(await MapToMessageDtoAsync(message, userId));
        }

        result.Reverse();
        return result;
    }

    public async Task<MessageDto?> EditMessageAsync(Guid messageId, Guid userId, string content)
    {
        var message = await _context.Messages
            .Include(m => m.Sender)
            .Include(m => m.Attachments)
            .Include(m => m.Reactions)
                .ThenInclude(r => r.User)
            .FirstOrDefaultAsync(m => m.Id == messageId);

        if (message == null) return null;

        if (message.SenderId != userId)
            throw new InvalidOperationException("Only the sender can edit a message");

        message.Content = content;
        message.EditedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return await MapToMessageDtoAsync(message, userId);
    }

    public async Task<bool> DeleteMessageAsync(Guid messageId, Guid userId)
    {
        var message = await _context.Messages.FindAsync(messageId);
        if (message == null) return false;

        if (message.SenderId != userId)
        {
            var isChatAdmin = await _context.ChatMembers
                .AnyAsync(cm => cm.ChatId == message.ChatId &&
                                cm.UserId == userId &&
                                cm.Role == ChatMemberRole.Admin);

            if (!isChatAdmin)
                throw new InvalidOperationException("Only the sender or chat admin can delete a message");
        }

        _context.Messages.Remove(message);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<List<ReactionDto>> AddReactionAsync(Guid messageId, Guid userId, string emoji)
    {
        var existing = await _context.MessageReactions
            .AnyAsync(r => r.MessageId == messageId && r.UserId == userId && r.Emoji == emoji);

        if (!existing)
        {
            var reaction = new MessageReaction
            {
                MessageId = messageId,
                UserId = userId,
                Emoji = emoji
            };
            _context.MessageReactions.Add(reaction);
            await _context.SaveChangesAsync();
        }

        return await _context.MessageReactions
            .Where(r => r.MessageId == messageId)
            .Include(r => r.User)
            .Select(r => new ReactionDto
            {
                Emoji = r.Emoji,
                UserId = r.UserId,
                Username = r.User.Username
            })
            .ToListAsync();
    }

    public async Task<List<ReactionDto>> RemoveReactionAsync(Guid messageId, Guid userId, string emoji)
    {
        var reaction = await _context.MessageReactions
            .FirstOrDefaultAsync(r => r.MessageId == messageId && r.UserId == userId && r.Emoji == emoji);

        if (reaction != null)
        {
            _context.MessageReactions.Remove(reaction);
            await _context.SaveChangesAsync();
        }

        return await _context.MessageReactions
            .Where(r => r.MessageId == messageId)
            .Include(r => r.User)
            .Select(r => new ReactionDto
            {
                Emoji = r.Emoji,
                UserId = r.UserId,
                Username = r.User.Username
            })
            .ToListAsync();
    }

    public async Task<bool> MarkAsReadAsync(Guid messageId, Guid userId)
    {
        var existing = await _context.MessageReads
            .AnyAsync(r => r.MessageId == messageId && r.UserId == userId);

        if (existing) return true;

        var read = new MessageRead
        {
            MessageId = messageId,
            UserId = userId
        };
        _context.MessageReads.Add(read);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<List<UnreadCountResponse>> GetUnreadCountsAsync(Guid userId)
    {
        var memberChatIds = await _context.ChatMembers
            .Where(cm => cm.UserId == userId)
            .Select(cm => cm.ChatId)
            .ToListAsync();

        var result = new List<UnreadCountResponse>();

        foreach (var chatId in memberChatIds)
        {
            var lastRead = await _context.MessageReads
                .Where(mr => mr.UserId == userId && mr.Message.ChatId == chatId)
                .OrderByDescending(mr => mr.Message.CreatedAt)
                .Select(mr => (DateTime?)mr.Message.CreatedAt)
                .FirstOrDefaultAsync();

            int count;
            if (lastRead.HasValue)
            {
                count = await _context.Messages
                    .Where(m => m.ChatId == chatId && m.CreatedAt > lastRead.Value && m.SenderId != userId)
                    .CountAsync();
            }
            else
            {
                count = await _context.Messages
                    .Where(m => m.ChatId == chatId && m.SenderId != userId)
                    .CountAsync();
            }

            result.Add(new UnreadCountResponse
            {
                ChatId = chatId,
                Count = count
            });
        }

        return result;
    }

    private async Task<MessageDto> MapToMessageDtoAsync(Message message, Guid? currentUserId = null)
    {
        bool isRead = false;
        if (currentUserId.HasValue)
        {
            isRead = await _context.MessageReads
                .AnyAsync(r => r.MessageId == message.Id && r.UserId == currentUserId.Value);
        }

        return new MessageDto
        {
            Id = message.Id,
            ChatId = message.ChatId,
            SenderId = message.SenderId,
            SenderUsername = message.Sender?.Username ?? string.Empty,
            SenderAvatarUrl = message.Sender?.AvatarUrl,
            Content = message.Content,
            MessageType = message.MessageType,
            CreatedAt = message.CreatedAt,
            EditedAt = message.EditedAt,
            Attachments = message.Attachments.Select(a => new AttachmentDto
            {
                Id = a.Id,
                FileName = a.FileName,
                FileType = a.FileType,
                FileSize = a.FileSize
            }).ToList(),
            Reactions = message.Reactions.Select(r => new ReactionDto
            {
                Emoji = r.Emoji,
                UserId = r.UserId,
                Username = r.User?.Username ?? string.Empty
            }).ToList(),
            IsRead = isRead
        };
    }
}
