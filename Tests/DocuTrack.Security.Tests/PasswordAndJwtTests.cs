using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using DocuTrack.Backend.Configuration;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using DocuTrack.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DocuTrack.Security.Tests;

public sealed class PasswordAndJwtTests
{
    [Fact]
    public void PasswordHashesAreSaltedAndVerifyOnlyTheOriginalPassword()
    {
        var service = CreatePasswordHasher(1_000);
        var user = new User { UserId = 12 };

        var firstHash = service.HashPassword(user, "Initial!Password2026");
        var secondHash = service.HashPassword(user, "Initial!Password2026");

        Assert.NotEqual(firstHash, secondHash);
        Assert.Equal(PasswordCheckResult.Success, service.VerifyPassword(user, firstHash, "Initial!Password2026"));
        Assert.Equal(PasswordCheckResult.Failed, service.VerifyPassword(user, firstHash, "Different!Password2026"));
        Assert.Equal(PasswordCheckResult.Failed, service.VerifyPassword(user, "not-a-hash", "Initial!Password2026"));
    }

    [Fact]
    public void PasswordVerificationRequestsRehashWhenStoredWorkFactorIsLower()
    {
        var user = new User { UserId = 18 };
        var oldHasher = new PasswordHasher<User>(
            Options.Create(new PasswordHasherOptions { IterationCount = 500 }));
        var oldHash = oldHasher.HashPassword(user, "Rehash!Password2026");
        var currentHasher = CreatePasswordHasher(1_000);

        Assert.Equal(
            PasswordCheckResult.SuccessRehashNeeded,
            currentHasher.VerifyPassword(user, oldHash, "Rehash!Password2026"));
    }

    [Fact]
    public void GeneratedJwtValidatesIssuerAudienceSignatureAndSubject()
    {
        var options = CreateJwtOptions();
        var service = new JwtTokenService(Options.Create(options), TimeProvider.System);
        var token = service.GenerateAccessToken(new User { UserId = 42, PasswordHash = "stored-hash" });
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };

        var principal = handler.ValidateToken(
            token.AccessToken,
            JwtTokenValidationParametersFactory.Create(options),
            out var validatedToken);

        Assert.Equal("42", principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);
        Assert.Equal(options.Issuer, validatedToken.Issuer);
        Assert.Equal(token.ExpiresAtUtc, new DateTime(
            validatedToken.ValidTo.Ticks,
            DateTimeKind.Utc));
    }

    [Fact]
    public void JwtWithDifferentSigningKeyIsRejected()
    {
        var options = CreateJwtOptions();
        var token = new JwtTokenService(Options.Create(options), TimeProvider.System)
            .GenerateAccessToken(new User { UserId = 42, PasswordHash = "stored-hash" });
        var wrongKeyOptions = CreateJwtOptions();
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };

        Assert.ThrowsAny<SecurityTokenException>(() =>
            handler.ValidateToken(
                token.AccessToken,
                JwtTokenValidationParametersFactory.Create(wrongKeyOptions),
                out _));
    }

    [Fact]
    public void ExpiredJwtIsRejected()
    {
        var options = CreateJwtOptions();
        var timeProvider = new ManualTimeProvider(DateTimeOffset.UtcNow.AddHours(-1));
        var token = new JwtTokenService(Options.Create(options), timeProvider)
            .GenerateAccessToken(new User { UserId = 42, PasswordHash = "stored-hash" });
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };

        Assert.Throws<SecurityTokenExpiredException>(() =>
            handler.ValidateToken(
                token.AccessToken,
                JwtTokenValidationParametersFactory.Create(options),
                out _));
    }

    [Fact]
    public void JwtSigningKeyMustMeetTheMinimumByteLength()
    {
        var options = CreateJwtOptions();
        options.SigningKey = "too-short";

        Assert.Throws<InvalidOperationException>(() => options.GetSigningKeyBytes());
    }

    [Fact]
    public void CredentialStampChangesWhenTheStoredPasswordHashChanges()
    {
        var options = CreateJwtOptions();
        var service = new JwtTokenService(Options.Create(options), TimeProvider.System);
        var user = new User { UserId = 24, PasswordHash = "hash-v1" };
        var token = service.GenerateAccessToken(user);
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ReadJwtToken(token.AccessToken);
        var stamp = principal.Claims.Single(claim => claim.Type == "credential_stamp").Value;

        Assert.True(service.IsCredentialStampValid(user, stamp));
        user.PasswordHash = "hash-v2";
        Assert.False(service.IsCredentialStampValid(user, stamp));
    }

    private static PasswordHashingService CreatePasswordHasher(int iterations) =>
        new(Options.Create(new PasswordHasherOptions { IterationCount = iterations }));

    private static JwtOptions CreateJwtOptions() =>
        new()
        {
            Issuer = "DocuTrack.Tests",
            Audience = "DocuTrack.TestClient",
            SigningKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            AccessTokenLifetimeMinutes = 1
        };
}
