using Microsoft.AspNetCore.Hosting;
using Promasy.Application.Interfaces;
using Promasy.Core.Exceptions;

namespace Promasy.Modules.Files.Services;

internal class FileStorage : IFileStorage
{
    private readonly IWebHostEnvironment _environment;
    private const string ReportsPath = "Reports";

    public FileStorage(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public Task<byte[]> ReadFileAsync(string fileName)
    {
        var path = ResolvePath(fileName);
        return File.Exists(path)
            ? File.ReadAllBytesAsync(path)
            : Task.FromResult(Array.Empty<byte>());
    }

    public string GetPathForFile(string fileName)
    {
        var path = ResolvePath(fileName);
        Directory.CreateDirectory(Path.Combine(_environment.ContentRootPath, ReportsPath));

        return path;
    }

    private string ResolvePath(string fileName)
    {
        Ensure.FileNameSafety(fileName);

        var root = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, ReportsPath));
        var path = Path.GetFullPath(Path.Combine(root, fileName));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("File path is outside of the reports directory", nameof(fileName));
        }

        return path;
    }
}