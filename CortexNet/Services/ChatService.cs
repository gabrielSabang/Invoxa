using CortexNet.Data;
using CortexNet.Models;
using CortexNet.Models.Enums;
using CortexNet.DTOs.Chat;
using CortexNet.DTOs.Message;
using Microsoft.EntityFrameworkCore;

namespace CortexNet.Services;

public class ChatService
{
    private readonly AppDbContext _context;

    public ChatService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ChatResponse> CreateChatAsync(Guid creatorId, CreateChatRequest request)
    {
        var creator = await _context.Users.FindAsync(creatorId)
            ?? throw new InvalidOperationException("Creator not found");

        var chat = new Chat
        {
            Name = request.Name,
            Description = request.Description,
            ChatType = request.ChatType,
            CreatedBy = creatorId,
            InviteLink = request.ChatType == ChatType.Group
                ? Guid.NewGuid().ToString("N")
                : null
        };

        _context.Chats.Add(chat);

        var members = new List<ChatMember>
        {
            new ChatMember
            {
                ChatId = chat.Id,
                UserId = creatorId,
                Role = ChatMemberRole.Admin
            }
        };

        var users = new List<User>();

        if (request.ChatType == ChatType.DirectMessage)
        {
            if (request.MemberIds == null || request.MemberIds.Count != 1)
                throw new InvalidOperationException("Direct message requires exactly one other member");

            var otherUserId = request.MemberIds[0];
            var otherUser = await _context.Users.FindAsync(otherUserId)
                ?? throw new InvalidOperationException("Member not found");

            users.Add(otherUser);

            var existingDm = await _context.Chats
                .Where(c => c.ChatType == ChatType.DirectMessage)
                .Where(c => c.Members.Any(m => m.UserId == creatorId) &&
                            c.Members.Any(m => m.UserId == otherUserId))
                .AnyAsync();

            if (existingDm)
                throw new InvalidOperationException("Direct message already exists between these users");

            members.Add(new ChatMember
            {
                ChatId = chat.Id,
                UserId = otherUserId,
                Role = ChatMemberRole.Member
            });
        }
        else if (request.MemberIds != null && request.MemberIds.Count > 0)
        {
            users = await _context.Users
                .Where(u => request.MemberIds.Contains(u.Id))
                .ToListAsync();

            foreach (var user in users)
            {
                members.Add(new ChatMember
                {
                    ChatId = chat.Id,
                    UserId = user.Id,
                    Role = ChatMemberRole.Member
                });
            }
        }

        _context.ChatMembers.AddRange(members);
        await _context.SaveChangesAsync();

        return new ChatResponse
        {
            Id = chat.Id,
            Name = chat.Name,
            Description = chat.Description,
            InviteLink = chat.InviteLink,
            ChatType = chat.ChatType,
            CreatedBy = chat.CreatedBy,
            CreatorUsername = creator.Username,
            CreatedAt = chat.CreatedAt,
            Members = members.Select(m => new ChatMemberDto
            {
                UserId = m.UserId,
                Username = m.UserId == creatorId ? creator.Username : users.First(u => u.Id == m.UserId).Username,
                DisplayName = m.UserId == creatorId ? creator.DisplayName : users.First(u => u.Id == m.UserId).DisplayName,
                AvatarUrl = m.UserId == creatorId ? creator.AvatarUrl : users.First(u => u.Id == m.UserId).AvatarUrl,
                Role = m.Role,
                IsMuted = m.IsMuted,
                IsOnline = m.UserId == creatorId ? creator.IsOnline : users.First(u => u.Id == m.UserId).IsOnline,
                JoinedAt = m.JoinedAt
            }).ToList()
        };
    }

    public async Task<List<ChatResponse>> GetUserChatsAsync(Guid userId)
    {
        var memberChatIds = await _context.ChatMembers
            .Where(cm => cm.UserId == userId)
            .Select(cm => cm.ChatId)
            .ToListAsync();

        var chats = await _context.Chats
            .Where(c => memberChatIds.Contains(c.Id))
            .Include(c => c.Members)
                .ThenInclude(m => m.User)
            .ToListAsync();

        var result = new List<ChatResponse>();

        foreach (var chat in chats)
        {
            var lastMessage = await _context.Messages
                .Where(m => m.ChatId == chat.Id)
                .Include(m => m.Sender)
                .OrderByDescending(m => m.CreatedAt)
                .FirstOrDefaultAsync();

            var lastReadMessageId = await _context.MessageReads
                .Where(mr => mr.UserId == userId)
                .Where(mr => mr.Message.ChatId == chat.Id)
                .OrderByDescending(mr => mr.Message.CreatedAt)
                .Select(mr => (Guid?)mr.MessageId)
                .FirstOrDefaultAsync();

            var unreadCount = 0;
            if (lastReadMessageId.HasValue)
            {
                unreadCount = await _context.Messages
                    .Where(m => m.ChatId == chat.Id)
                    .Where(m => m.CreatedAt > _context.MessageReads
                        .Where(mr => mr.MessageId == lastReadMessageId.Value && mr.UserId == userId)
                        .Select(mr => mr.Message.CreatedAt)
                        .First())
                    .Where(m => m.SenderId != userId)
                    .CountAsync();
            }
            else
            {
                unreadCount = await _context.Messages
                    .Where(m => m.ChatId == chat.Id)
                    .Where(m => m.SenderId != userId)
                    .CountAsync();
            }

            result.Add(MapChatToResponse(chat, lastMessage, unreadCount));
        }

        return result;
    }

    public async Task<ChatResponse?> GetChatByIdAsync(Guid chatId, Guid userId)
    {
        var chat = await _context.Chats
            .Include(c => c.Members)
                .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(c => c.Id == chatId);

        if (chat == null) return null;

        var isMember = chat.Members.Any(m => m.UserId == userId);
        if (!isMember) return null;

        var lastMessage = await _context.Messages
            .Where(m => m.ChatId == chatId)
            .Include(m => m.Sender)
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefaultAsync();

        var lastReadMessage = await _context.MessageReads
            .Where(mr => mr.UserId == userId && mr.Message.ChatId == chatId)
            .OrderByDescending(mr => mr.Message.CreatedAt)
            .FirstOrDefaultAsync();

        int unreadCount;
        if (lastReadMessage != null)
        {
            unreadCount = await _context.Messages
                .Where(m => m.ChatId == chatId && m.CreatedAt > lastReadMessage.Message.CreatedAt && m.SenderId != userId)
                .CountAsync();
        }
        else
        {
            unreadCount = await _context.Messages
                .Where(m => m.ChatId == chatId && m.SenderId != userId)
                .CountAsync();
        }

        return MapChatToResponse(chat, lastMessage, unreadCount);
    }

    public async Task<ChatResponse?> UpdateChatAsync(Guid chatId, Guid userId, string? name, string? description)
    {
        var chat = await _context.Chats
            .Include(c => c.Members)
                .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(c => c.Id == chatId);

        if (chat == null) return null;

        var member = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (member == null || member.Role != ChatMemberRole.Admin || chat.ChatType != ChatType.Group)
            throw new InvalidOperationException("Only group admins can update group chats");

        if (name != null) chat.Name = name;
        if (description != null) chat.Description = description;

        await _context.SaveChangesAsync();

        var lastMessage = await _context.Messages
            .Where(m => m.ChatId == chatId)
            .Include(m => m.Sender)
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefaultAsync();

        return MapChatToResponse(chat, lastMessage, 0);
    }

    public async Task<bool> DeleteChatAsync(Guid chatId, Guid userId)
    {
        var chat = await _context.Chats.FindAsync(chatId);
        if (chat == null) return false;

        if (chat.CreatedBy != userId)
        {
            var member = await _context.ChatMembers
                .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
            if (member == null || member.Role != ChatMemberRole.Admin)
                throw new InvalidOperationException("Only creator or admin can delete a chat");
        }

        _context.Chats.Remove(chat);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<ChatResponse?> JoinGroupByInviteLinkAsync(string inviteLink, Guid userId)
    {
        var chat = await _context.Chats
            .Include(c => c.Members)
                .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(c => c.InviteLink == inviteLink);

        if (chat == null) return null;

        if (chat.ChatType != ChatType.Group)
            throw new InvalidOperationException("Invite links are only available for group chats");

        var existingMember = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (existingMember != null)
            throw new InvalidOperationException("User is already a member of this chat");

        var user = await _context.Users.FindAsync(userId)
            ?? throw new InvalidOperationException("User not found");

        var newMember = new ChatMember
        {
            ChatId = chat.Id,
            UserId = userId,
            Role = ChatMemberRole.Member
        };

        _context.ChatMembers.Add(newMember);
        await _context.SaveChangesAsync();

        chat.Members.Add(newMember);
        return MapChatToResponse(chat, null, 0);
    }

    public async Task<ChatMemberDto?> AddMemberAsync(Guid chatId, Guid adminId, Guid userId)
    {
        var chat = await _context.Chats
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == chatId);

        if (chat == null) return null;

        if (chat.ChatType != ChatType.Group)
            throw new InvalidOperationException("Cannot add members to direct messages");

        var adminMember = chat.Members.FirstOrDefault(m => m.UserId == adminId);
        if (adminMember == null || adminMember.Role != ChatMemberRole.Admin)
            throw new InvalidOperationException("Only group admins can add members");

        var existingMember = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (existingMember != null)
            throw new InvalidOperationException("User is already a member of this chat");

        var user = await _context.Users.FindAsync(userId)
            ?? throw new InvalidOperationException("User not found");

        var newMember = new ChatMember
        {
            ChatId = chatId,
            UserId = userId,
            Role = ChatMemberRole.Member
        };

        _context.ChatMembers.Add(newMember);
        await _context.SaveChangesAsync();

        return new ChatMemberDto
        {
            UserId = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            AvatarUrl = user.AvatarUrl,
            Role = newMember.Role,
            IsMuted = newMember.IsMuted,
            IsOnline = user.IsOnline,
            JoinedAt = newMember.JoinedAt
        };
    }

    public async Task<bool> RemoveMemberAsync(Guid chatId, Guid requesterId, Guid userId)
    {
        var chat = await _context.Chats.FindAsync(chatId);
        if (chat == null) return false;

        var membership = await _context.ChatMembers
            .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == requesterId);
        if (membership == null) return false;

        var targetMember = await _context.ChatMembers
            .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (targetMember == null) return false;

        if (requesterId == userId)
        {
            _context.ChatMembers.Remove(targetMember);
        }
        else
        {
            if (membership.Role != ChatMemberRole.Admin)
                throw new InvalidOperationException("Only admins can remove other members");
            _context.ChatMembers.Remove(targetMember);
        }

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<ChatMemberDto?> UpdateMemberRoleAsync(Guid chatId, Guid adminId, Guid userId, ChatMemberRole role)
    {
        var chat = await _context.Chats
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == chatId);

        if (chat == null) return null;

        if (chat.ChatType != ChatType.Group)
            throw new InvalidOperationException("Cannot update roles in direct messages");

        var adminMember = chat.Members.FirstOrDefault(m => m.UserId == adminId);
        if (adminMember == null || adminMember.Role != ChatMemberRole.Admin)
            throw new InvalidOperationException("Only group admins can update member roles");

        var targetMember = await _context.ChatMembers
            .Include(cm => cm.User)
            .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);

        if (targetMember == null)
            throw new InvalidOperationException("Target user is not a member of this chat");

        targetMember.Role = role;
        await _context.SaveChangesAsync();

        return new ChatMemberDto
        {
            UserId = targetMember.User.Id,
            Username = targetMember.User.Username,
            DisplayName = targetMember.User.DisplayName,
            AvatarUrl = targetMember.User.AvatarUrl,
            Role = targetMember.Role,
            IsMuted = targetMember.IsMuted,
            IsOnline = targetMember.User.IsOnline,
            JoinedAt = targetMember.JoinedAt
        };
    }

    public async Task<bool> MuteChatAsync(Guid chatId, Guid userId, bool isMuted)
    {
        var member = await _context.ChatMembers
            .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);

        if (member == null) return false;

        member.IsMuted = isMuted;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> IsMemberAsync(Guid chatId, Guid userId)
    {
        return await _context.ChatMembers
            .AnyAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
    }

    private ChatResponse MapChatToResponse(Chat chat, Message? lastMessage, int unreadCount)
    {
        return new ChatResponse
        {
            Id = chat.Id,
            Name = chat.Name,
            Description = chat.Description,
            InviteLink = chat.InviteLink,
            ChatType = chat.ChatType,
            CreatedBy = chat.CreatedBy,
            CreatorUsername = chat.Creator?.Username ?? string.Empty,
            CreatedAt = chat.CreatedAt,
            Members = chat.Members.Select(m => new ChatMemberDto
            {
                UserId = m.User.Id,
                Username = m.User.Username,
                DisplayName = m.User.DisplayName,
                AvatarUrl = m.User.AvatarUrl,
                Role = m.Role,
                IsMuted = m.IsMuted,
                IsOnline = m.User.IsOnline,
                JoinedAt = m.JoinedAt
            }).ToList(),
            LastMessage = lastMessage != null ? new MessageDto
            {
                Id = lastMessage.Id,
                ChatId = lastMessage.ChatId,
                SenderId = lastMessage.SenderId,
                SenderUsername = lastMessage.Sender?.Username ?? string.Empty,
                SenderAvatarUrl = lastMessage.Sender?.AvatarUrl,
                Content = lastMessage.Content,
                MessageType = lastMessage.MessageType,
                CreatedAt = lastMessage.CreatedAt,
                EditedAt = lastMessage.EditedAt,
                IsRead = false
            } : null,
            UnreadCount = unreadCount
        };
    }
}
