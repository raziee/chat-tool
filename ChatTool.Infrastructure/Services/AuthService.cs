using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ChatTool.Core.Entities;
using ChatTool.Core.Services;
using ChatTool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ChatTool.Infrastructure.Services;

public sealed class AuthService(AppDbContext db, IConfiguration configuration) : IAuthService
{
    public async Task<(bool Success, string? Token, string? Error)> RegisterAsync(
        string email, string password, CancellationToken cancellationToken = default)
    {
        email = email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, null, "ایمیل و رمز عبور الزامی است.");

        if (password.Length < 6)
            return (false, null, "رمز عبور باید حداقل ۶ کاراکتر باشد.");

        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            return (false, null, "این ایمیل قبلاً ثبت شده است.");

        var user = new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password)
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return (true, GenerateToken(user), null);
    }

    public async Task<(bool Success, string? Token, string? Error)> LoginAsync(
        string email, string password, CancellationToken cancellationToken = default)
    {
        email = email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return (false, null, "ایمیل یا رمز عبور اشتباه است.");

        return (true, GenerateToken(user), null);
    }

    public Guid? GetUserIdFromToken(string token)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(GetSecret()));
            handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidateIssuer = false,
                ValidateAudience = false,
                ClockSkew = TimeSpan.Zero
            }, out var validated);

            var jwt = (JwtSecurityToken)validated;
            var sub = jwt.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(sub, out var id) ? id : null;
        }
        catch
        {
            return null;
        }
    }

    private string GenerateToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(GetSecret()));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email)
            ],
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private string GetSecret() =>
        configuration["Jwt:Secret"] ?? "default-dev-secret-key-min-32-chars!!";
}
