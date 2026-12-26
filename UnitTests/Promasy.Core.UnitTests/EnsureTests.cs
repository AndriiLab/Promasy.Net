using Promasy.Core.Exceptions;

namespace Promasy.Core.UnitTests;

public class EnsureTests
{
    [Theory]
    [InlineData("report.pdf")]
    [InlineData("0f8fad5bd9cb469fa165.pdf")]
    [InlineData("звіт 2025.pdf")]
    [InlineData("console.pdf")]
    [InlineData("noextension")]
    public void FileNameSafety_accepts_plain_file_names(string fileName)
    {
        Assert.Null(Record.Exception(() => Ensure.FileNameSafety(fileName)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a\0b.pdf")]
    [InlineData("dir/file.pdf")]
    [InlineData("dir\\file.pdf")]
    [InlineData("..")]
    [InlineData("../file.pdf")]
    [InlineData("file..pdf")]
    [InlineData("CON")]
    [InlineData("con.pdf")]
    [InlineData("Lpt9.txt")]
    public void FileNameSafety_rejects_unsafe_file_names(string? fileName)
    {
        var exception = Assert.Throws<ArgumentException>(() => Ensure.FileNameSafety(fileName));

        Assert.Equal("fileName", exception.ParamName);
    }
}
