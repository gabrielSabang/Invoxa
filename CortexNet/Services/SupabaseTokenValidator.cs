using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace CortexNet.Services;

public record TokenUser(string SupabaseUid, string Email);

public class SupabaseTokenValidator
{
    public Task<string?> ValidateAsync(string token)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwtToken = handler.ReadJwtToken(token);

            var supabaseUid = jwtToken.Claims
                .FirstOrDefault(c => c.Type == "sub")?.Value;

            if (string.IsNullOrEmpty(supabaseUid))
                return Task.FromResult<string?>(null);

            return Task.FromResult<string?>(supabaseUid);
        }
        catch
        {
            return Task.FromResult<string?>(null);
        }
    }

    public string? ExtractUserIdFromToken(string token)
    {
        return ValidateAsync(token).GetAwaiter().GetResult();
    }
}
