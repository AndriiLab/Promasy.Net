namespace Promasy.Application.Persistence;

/// <summary>
/// Patterns for <c>ILike</c> in which the text of the user has no wildcards.
/// Pass <see cref="EscapeCharacter"/> as the last argument of <c>ILike</c>: Npgsql turns escaping off without it.
/// </summary>
public static class LikePattern
{
    public const string EscapeCharacter = "\\";

    /// <summary>
    /// Matches the same text in any case. A missing text matches only an empty value.
    /// </summary>
    public static string Exact(string? text) =>
        (text ?? string.Empty).Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    /// <summary>
    /// Matches every value which contains the text.
    /// </summary>
    public static string Contains(string text) => $"%{Exact(text)}%";
}
