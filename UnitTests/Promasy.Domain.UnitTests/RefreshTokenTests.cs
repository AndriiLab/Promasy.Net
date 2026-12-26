using Promasy.Domain.Employees;

namespace Promasy.Domain.UnitTests;

public class RefreshTokenTests
{
    [Theory]
    [InlineData(5, false, false, false, true)]
    [InlineData(-5, false, true, false, false)]
    [InlineData(5, true, false, true, false)]
    [InlineData(-5, true, true, true, false)]
    public void State_depends_on_expiration_and_revocation(int expiresInMinutes, bool isRevoked, bool expectedExpired,
        bool expectedRevoked, bool expectedActive)
    {
        var token = new RefreshToken
        {
            Expires = DateTime.UtcNow.AddMinutes(expiresInMinutes),
            Revoked = isRevoked ? DateTime.UtcNow : null
        };

        Assert.Equal(expectedExpired, token.IsExpired());
        Assert.Equal(expectedRevoked, token.IsRevoked());
        Assert.Equal(expectedActive, token.IsActive());
    }
}
