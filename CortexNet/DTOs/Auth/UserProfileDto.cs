namespace CortexNet.DTOs.Auth;

public record UserProfileDto
{
    public Guid Id { get; init; }
    public string Username { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? AvatarUrl { get; init; }
    public bool IsOnline { get; init; }
    public DateTime LastActiveAt { get; init; }
    public DateTime CreatedAt { get; init; }
}

public record SyncUserRequest
{
    public string SupabaseUid { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? AvatarUrl { get; init; }
}

public record UpdateProfileRequest
{
    public string? DisplayName { get; init; }
    public string? AvatarUrl { get; init; }
}
