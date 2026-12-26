using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Promasy.Application.Persistence;
using Promasy.Application.Security;

namespace Promasy.Application.UnitTests;

public class PasswordHelperTests
{
    [Fact]
    public void Hash_can_be_validated_and_is_salted()
    {
        var hash = PasswordHelper.Hash("пароль-1");

        Assert.NotEqual(hash, PasswordHelper.Hash("пароль-1"));
        Assert.True(PasswordHelper.Validate("пароль-1", hash, null));
        Assert.False(PasswordHelper.Validate("Пароль-1", hash, null));
    }

    [Fact]
    public void Hash_requires_a_password()
    {
        Assert.Throws<ArgumentNullException>(() => PasswordHelper.Hash(null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_password_is_never_valid(string? password)
    {
        Assert.False(PasswordHelper.Validate(password!, "hash", null));
        Assert.False(PasswordHelper.Validate(password!, "hash", 1));
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(-8123456789012345678L)]
    public void Password_of_the_legacy_application_is_valid(long salt)
    {
        // SHA-256 of the UTF-8 password followed by the big-endian salt, as upper-case hex
        var saltBytes = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(saltBytes, salt);
        var hash = Convert.ToHexString(SHA256.HashData([.. Encoding.UTF8.GetBytes("secret"), .. saltBytes]));

        Assert.True(PasswordHelper.Validate("secret", hash, salt));
        Assert.False(PasswordHelper.Validate("Secret", hash, salt));
        Assert.False(PasswordHelper.Validate("secret", hash, salt + 1));
    }

    [Fact, Trait("Bug", "BUG-002")]
    public void Every_character_of_a_long_password_matters()
    {
        var hash = PasswordHelper.Hash(new string('a', 72) + "1");

        Assert.False(PasswordHelper.Validate(new string('a', 72) + "2", hash, null));
    }

    [Theory, Trait("Bug", "BUG-002")]
    [InlineData('a', 72)]
    [InlineData('a', 73)]
    [InlineData('a', 100)]
    [InlineData('ї', 36)]
    [InlineData('ї', 37)]
    [InlineData('ї', 100)]
    public void Password_of_any_length_is_valid(char letter, int length)
    {
        var password = new string(letter, length);
        var hash = PasswordHelper.Hash(password);

        Assert.True(PasswordHelper.Validate(password, hash, null));
        Assert.False(PasswordHelper.Validate(password[1..], hash, null));
        Assert.False(PasswordHelper.Validate(password + letter, hash, null));
    }

    [Fact, Trait("Bug", "BUG-003")]
    public void Password_is_not_valid_for_an_employee_without_a_password()
    {
        Assert.False(PasswordHelper.Validate("password", string.Empty, null));
        Assert.False(PasswordHelper.Validate("password", null!, null));
        Assert.False(PasswordHelper.Validate("password", string.Empty, 1));
    }

    [Fact]
    public void Database_function_cannot_be_called_from_code()
    {
        Assert.Throws<NotSupportedException>(() => PromasyDbFunction.GetEmployeeShortName(1));
    }
}
