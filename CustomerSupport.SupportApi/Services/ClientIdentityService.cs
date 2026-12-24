using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CustomerSupport.Contracts.Security;
using CustomerSupport.SupportApi.Contracts;
using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace CustomerSupport.SupportApi.Services;

public sealed class ClientIdentityService(
    SupportDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    JwtOptions jwtOptions)
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(8);

    public async Task<ClientSessionResponse?> RegisterAsync(
        ClientCredentialsRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        if (await dbContext.Users.AnyAsync(
                user => user.Email == email,
                cancellationToken))
        {
            return null;
        }

        var user = new User
        {
            UserId = Guid.NewGuid(),
            Email = email
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_users_email"
            })
        {
            return null;
        }

        return CreateSession(user);
    }

    public async Task<ClientSessionResponse?> LoginAsync(
        ClientCredentialsRequest request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var user = await dbContext.Users.SingleOrDefaultAsync(
            candidate => candidate.Email == email,
            cancellationToken);
        if (user?.PasswordHash is null)
        {
            return null;
        }

        var verification = passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return CreateSession(user);
    }

    private ClientSessionResponse CreateSession(User user)
    {
        var expiresAt = DateTimeOffset.UtcNow.Add(TokenLifetime);
        var token = new JwtSecurityToken(
            issuer: jwtOptions.Issuer,
            audience: jwtOptions.Audience,
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString("D")),
                new Claim(ClaimTypes.Email, user.Email!)
            ],
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(jwtOptions.GetSigningKeyBytes()),
                SecurityAlgorithms.HmacSha256));

        return new ClientSessionResponse(
            user.UserId,
            new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt);
    }

    private static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();
}
