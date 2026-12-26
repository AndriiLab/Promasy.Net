using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;

namespace Promasy.Domain.UnitTests;

public class EnumTests
{
    [Fact]
    public void AllExceptUser_contains_every_other_role()
    {
        Assert.Equal(Enum.GetValues<RoleName>().Except([RoleName.User]), RoleNames.AllExceptUser);
    }

    [Fact]
    public void Role_keeps_its_name()
    {
        Assert.Equal(RoleName.Director, new Role(RoleName.Director).Name);
    }

    [Theory]
    [InlineData(typeof(RoleName))]
    [InlineData(typeof(FinanceFundType))]
    [InlineData(typeof(OrderStatus))]
    [InlineData(typeof(OrderType))]
    [InlineData(typeof(CityType))]
    [InlineData(typeof(StreetType))]
    public void Every_value_is_translated(Type enumType)
    {
        var factory = new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions { ResourcesPath = "Resources" }), NullLoggerFactory.Instance);
        var localizer = factory.Create(enumType);
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var name in new[] { "en-US", "uk-UA" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
                Assert.All(Enum.GetNames(enumType), v => Assert.False(localizer[v].ResourceNotFound, $"{name}: {v}"));
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    /// <summary>
    /// The numbers are stored in the database, in JWT claims and in the frontend enums.
    /// </summary>
    [Fact]
    public void Stored_numbers_do_not_change()
    {
        Assert.Equal(Enumerable.Range(1, 10), Enum.GetValues<RoleName>().Select(r => (int)r));
        Assert.Equal((1, 2, 3), ((int)OrderType.Material, (int)OrderType.Equipment, (int)OrderType.Service));
        Assert.Equal([1, 2, 3, 4, 10, 20], Enum.GetValues<OrderStatus>().Select(s => (int)s));
        Assert.Equal((1, 2), ((int)FinanceFundType.CommonFund, (int)FinanceFundType.SpecialFund));
        Assert.Equal((1, 2, 3), ((int)TokenRevokeReason.Revoked, (int)TokenRevokeReason.Replaced, (int)TokenRevokeReason.Compromised));
    }
}
