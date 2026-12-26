using Promasy.Core.Extensions;

namespace Promasy.Core.UnitTests;

public class StringExtensionsTests
{
    [Theory]
    [InlineData("Name", "name")]
    [InlineData("TotalEquipment", "totalEquipment")]
    [InlineData("Sub Department", "subDepartment")]
    [InlineData("IPAddress", "ipAddress")]
    [InlineData("name", "name")]
    [InlineData("", "")]
    public void ToCamelCase_converts_and_removes_spaces(string name, string expected)
    {
        Assert.Equal(expected, name.ToCamelCase());
    }
}
