namespace Promasy.Application.Interfaces;

/// <summary>
/// Storage of the generated reports.
/// </summary>
public interface IFileStorage
{
    /// <summary>
    /// Reads the file, returns an empty array when it does not exist.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not a plain file name.</exception>
    Task<byte[]> ReadFileAsync(string fileName);
    /// <summary>
    /// Returns the full path for a new or existing file and creates the directory when needed.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not a plain file name.</exception>
    string GetPathForFile(string fileName);
}