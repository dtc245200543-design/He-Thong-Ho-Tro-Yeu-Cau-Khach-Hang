using System.Text;

namespace CustomerSupport.Contracts.Security;

public sealed record JwtOptions(string Issuer, string Audience, string SigningKey)
{
    public static JwtOptions FromValues(
        string? issuer,
        string? audience,
        string? signingKey)
    {
        if (string.IsNullOrWhiteSpace(signingKey)
            || Encoding.UTF8.GetByteCount(signingKey) < 32)
        {
            throw new InvalidOperationException(
                "Set Authentication__SigningKey to a secret of at least 32 UTF-8 bytes.");
        }

        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                "Authentication issuer and audience must be configured.");
        }

        return new JwtOptions(issuer, audience, signingKey);
    }

    public byte[] GetSigningKeyBytes() => Encoding.UTF8.GetBytes(SigningKey);
}
