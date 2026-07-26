using CortexNet.Data;
using CortexNet.Models;
using CortexNet.DTOs.Auth;
using Microsoft.EntityFrameworkCore;

namespace CortexNet.Services;

public class UserService
{
    private readonly AppDbContext _context;

    public UserService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<UserProfileDto> SyncUserAsync(SyncUserRequest request)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.SupabaseUid == request.SupabaseUid);

        if (user == null)
        {
            user = new User
            {
                SupabaseUid = request.SupabaseUid,
                Username = request.Username,
                DisplayName = request.DisplayName,
                Email = request.Email,
                AvatarUrl = request.AvatarUrl
            };
            _context.Users.Add(user);
            await _context.SaveChangesAsync();
        }

        return new UserProfileDto
        {
            Id = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            Email = user.Email,
            AvatarUrl = user.AvatarUrl,
            IsOnline = user.IsOnline,
            LastActiveAt = user.LastActiveAt,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<UserProfileDto?> GetUserProfileAsync(Guid userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return null;

        return new UserProfileDto
        {
            Id = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            Email = user.Email,
            AvatarUrl = user.AvatarUrl,
            IsOnline = user.IsOnline,
            LastActiveAt = user.LastActiveAt,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<UserProfileDto?> GetUserProfileBySupabaseUidAsync(string supabaseUid)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.SupabaseUid == supabaseUid);
        if (user == null) return null;

        return new UserProfileDto
        {
            Id = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            Email = user.Email,
            AvatarUrl = user.AvatarUrl,
            IsOnline = user.IsOnline,
            LastActiveAt = user.LastActiveAt,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<UserProfileDto?> UpdateProfileAsync(Guid userId, UpdateProfileRequest request)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return null;

        if (request.DisplayName != null)
            user.DisplayName = request.DisplayName;
        if (request.AvatarUrl != null)
            user.AvatarUrl = request.AvatarUrl;

        await _context.SaveChangesAsync();

        return new UserProfileDto
        {
            Id = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            Email = user.Email,
            AvatarUrl = user.AvatarUrl,
            IsOnline = user.IsOnline,
            LastActiveAt = user.LastActiveAt,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<List<UserProfileDto>> SearchUsersAsync(string query)
    {
        var lowerQuery = query.ToLower();
        var users = await _context.Users
            .Where(u => u.Username.ToLower().Contains(lowerQuery) ||
                        u.DisplayName.ToLower().Contains(lowerQuery))
            .Take(20)
            .ToListAsync();

        return users.Select(u => new UserProfileDto
        {
            Id = u.Id,
            Username = u.Username,
            DisplayName = u.DisplayName,
            Email = u.Email,
            AvatarUrl = u.AvatarUrl,
            IsOnline = u.IsOnline,
            LastActiveAt = u.LastActiveAt,
            CreatedAt = u.CreatedAt
        }).ToList();
    }

    public async Task UpdateOnlineStatusAsync(Guid userId, bool isOnline)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return;

        user.IsOnline = isOnline;
        user.LastActiveAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
    }
}
