using System.ComponentModel.DataAnnotations;
using System.Text;

namespace DocuTrack.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Required]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenLifetimeMinutes { get; set; } = 15;

    public byte[] GetSigningKeyBytes()
    {
        var key = Encoding.UTF8.GetBytes(SigningKey);
        if (key.Length < 32)
        {
            throw new InvalidOperationException("JWT signing key must contain at least 32 UTF-8 bytes.");
        }

        return key;
    }
}
