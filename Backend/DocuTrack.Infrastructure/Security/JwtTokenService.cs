using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DocuTrack.Infrastructure.Security;

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _options;
    private readonly TimeProvider _timeProvider;

    public JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
    {
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    public GeneratedJwtToken GenerateAccessToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var currentTime = _timeProvider.GetUtcNow().UtcDateTime;
        var now = new DateTime(
            currentTime.Ticks - currentTime.Ticks % TimeSpan.TicksPerSecond,
            DateTimeKind.Utc);
        var expiresAtUtc = now.AddMinutes(_options.AccessTokenLifetimeMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.UserId.ToString(CultureInfo.InvariantCulture)),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new Claim("credential_stamp", CreateCredentialStamp(user)),
            new Claim(
                JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(now).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
                ClaimValueTypes.Integer64),
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(_options.GetSigningKeyBytes()),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        return new GeneratedJwtToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }

    public bool IsCredentialStampValid(User user, string credentialStamp)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (string.IsNullOrEmpty(credentialStamp) || credentialStamp.Length != 64)
        {
            return false;
        }

        try
        {
            var provided = Convert.FromHexString(credentialStamp);
            var expected = Convert.FromHexString(CreateCredentialStamp(user));
            return CryptographicOperations.FixedTimeEquals(provided, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private string CreateCredentialStamp(User user)
    {
        ArgumentException.ThrowIfNullOrEmpty(user.PasswordHash);
        var value = Encoding.UTF8.GetBytes($"DocuTrack credential stamp v1\0{user.PasswordHash}");
        return Convert.ToHexString(HMACSHA256.HashData(_options.GetSigningKeyBytes(), value));
    }
}
