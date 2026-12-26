using System.Security.Cryptography;
using System.Text;

namespace Promasy.Application.Security;

/// <summary>
/// Hashing of passwords.
/// </summary>
public static class PasswordHelper
{
    /// <summary>
    /// BCrypt ignores all further bytes.
    /// </summary>
    private const int MaxBCryptBytes = 72;

    /// <summary>
    /// Hashes the password with BCrypt. The salt is a part of the hash.
    /// </summary>
    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        return IsTooLongForBCrypt(password)
            ? BCrypt.Net.BCrypt.EnhancedHashPassword(password)
            : BCrypt.Net.BCrypt.HashPassword(password);
    }

    /// <summary>
    /// Checks the password.
    /// </summary>
    /// <param name="password">password to check, an empty one is never valid</param>
    /// <param name="hash">stored hash, no password is valid for an empty one</param>
    /// <param name="salt">salt of the legacy application, <c>null</c> for BCrypt hashes</param>
    public static bool Validate(string password, string hash, long? salt)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrEmpty(hash))
        {
            return false;
        }

        if (salt.HasValue)
        {
            // fallback to old validation scheme
#pragma warning disable CS0618 // Type or member is obsolete
            var calculatedHash = CalculateOldHash(password, salt.Value);
#pragma warning restore CS0618 // Type or member is obsolete
            return string.Equals(calculatedHash, hash);
        }

        return IsTooLongForBCrypt(password)
            ? BCrypt.Net.BCrypt.EnhancedVerify(password, hash)
            : BCrypt.Net.BCrypt.Verify(password, hash);
    }

    /// <summary>
    /// Such passwords are hashed with SHA-384 before BCrypt, so that every character matters.
    /// </summary>
    private static bool IsTooLongForBCrypt(string password) => Encoding.UTF8.GetByteCount(password) > MaxBCryptBytes;
    
    [Obsolete("Used for compatibility with old version passwords")]
    private static string CalculateOldHash(string password, long salt)
    {
        var hasher = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(password).Concat(BitConverter.GetBytes(salt).Reverse()).ToArray();
        var hash = hasher.ComputeHash(bytes);
        var sb = new StringBuilder();
        foreach (var b in hash)
        {
            sb.Append($"{b:x2}".ToUpper());
        }
        return sb.ToString();
    }
}