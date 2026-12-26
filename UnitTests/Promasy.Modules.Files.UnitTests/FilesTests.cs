using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Core.Exceptions;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Modules.Files.Helpers;
using Promasy.Modules.Files.Models;
using Promasy.Modules.Files.Services;
using Promasy.Tests.Common;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Files.UnitTests;

public sealed class FilesTests : IDisposable
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly string _root = Directory.CreateTempSubdirectory("promasy-tests").FullName;
    private readonly FileStorage _storage;

    public FilesTests()
    {
        var environment = Substitute.For<IWebHostEnvironment>();
        environment.ContentRootPath.Returns(_root);
        _storage = new FileStorage(environment);
    }

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public async Task File_is_written_and_read_in_the_reports_directory()
    {
        var path = _storage.GetPathForFile("a.pdf");
        await File.WriteAllBytesAsync(path, [1, 2], Ct);

        Assert.Equal(Path.Combine(_root, "Reports", "a.pdf"), path);
        Assert.Equal([1, 2], await _storage.ReadFileAsync("a.pdf"));
    }

    [Fact]
    public async Task Missing_file_is_empty()
    {
        Assert.Empty(await _storage.ReadFileAsync("missing.pdf"));
    }

    [Theory]
    [InlineData("../appsettings.json")]
    [InlineData("dir/a.pdf")]
    [InlineData("")]
    public async Task Unsafe_names_are_refused(string fileName)
    {
        Assert.Throws<ArgumentException>(() => _storage.GetPathForFile(fileName));
        await Assert.ThrowsAsync<ArgumentException>(() => _storage.ReadFileAsync(fileName));
    }

    [Theory]
    [InlineData("a.pdf", "application/pdf")]
    [InlineData("a.PDF", "application/pdf")]
    [InlineData("a.csv", "text/csv")]
    [InlineData("a.xls", "application/vnd.ms-excel")]
    [InlineData("a.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    public void Media_type_depends_on_the_extension(string fileName, string expected)
    {
        Assert.Equal(expected, MediaTypeNameHelper.GetMediaTypeName(fileName));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("a.exe")]
    public void Unknown_media_type_throws(string fileName)
    {
        Assert.Throws<ServiceException>(() => MediaTypeNameHelper.GetMediaTypeName(fileName));
    }

    [Theory]
    [InlineData("0f8fad5bd9cb469fa165.pdf", true)]
    [InlineData("my_file-1.csv", true)]
    [InlineData("", false)]
    [InlineData("a", false)]
    [InlineData("a.b.pdf", false)]
    [InlineData("../a.pdf", false)]
    [InlineData("a b.pdf", false)]
    public void Requested_name_is_validated(string fileName, bool expected)
    {
        Assert.Equal(expected, Validate(fileName));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-011")]
    public void Xlsx_files_can_be_requested()
    {
        Assert.True(Validate("a.xlsx"));
    }

    private static bool Validate(string fileName) =>
        new GetFilesByNameRequestValidator(new KeyLocalizer<SharedResource>()).Validate(new GetFileByNameRequest(fileName)).IsValid;

    [Fact]
    public async Task Endpoint_returns_the_file()
    {
        await File.WriteAllBytesAsync(_storage.GetPathForFile("a.pdf"), [1, 2], Ct);
        await using var host = await ModuleTestHost.StartAsync(new FilesModule(), s => s.AddSingleton<IFileStorage>(_storage));

        var response = await host.SendAsync(RoleName.User, HttpMethod.Get, "/api/files/a.pdf");

        Assert.Equal([1, 2], await response.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await host.SendAsync(RoleName.User, HttpMethod.Get, "/api/files/b.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await host.SendAsync(RoleName.User, HttpMethod.Get, "/api/files/a")).StatusCode);
        host.User.Authenticated = false;
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(RoleName.User, HttpMethod.Get, "/api/files/a.pdf")).StatusCode);
    }

    [Fact]
    public void Module_registers_the_storage()
    {
        var services = new FilesModule().RegisterServices(new ServiceCollection(), null!);

        Assert.Equal(typeof(FileStorage), Assert.Single(services, s => s.ServiceType == typeof(IFileStorage)).ImplementationType);
    }
}
