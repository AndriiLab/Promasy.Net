using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Core.Exceptions;
using Promasy.Domain.Employees;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Suppliers;
using Promasy.Modules.Core;
using Promasy.Modules.Orders.Interfaces;
using Promasy.Modules.Orders.Models;
using Promasy.Modules.Orders.Repositories;
using Promasy.Modules.Orders.Services;
using Promasy.Tests.Common;
using UglyToad.PdfPig;

namespace Promasy.Modules.Orders.UnitTests;

public sealed class OrderExportTests : OrdersTestBase, IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("promasy-tests").FullName;

    public OrderExportTests()
    {
        // the license and the fonts are configured as in the application
        new CoreModule().RegisterServices(new ServiceCollection(), new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["CoreModule:QuestPdfLicenseType"] = "Community" }).Build());
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    }

    public void Dispose() => Directory.Delete(_directory, true);

    private OrderExporter CreateExporter()
    {
        var storage = Substitute.For<IFileStorage>();
        storage.GetPathForFile(Arg.Any<string>()).Returns(c => Path.Combine(_directory, c.Arg<string>()));
        return new OrderExporter(new KeyLocalizer<OrderExporter>(), new KeyLocalizer<RoleName>(), Host.User, new KeyLocalizer<OrderType>(),
            storage, new OrderGroupRepository(Db.Open()), new EmployeeRepository(Db.Open()), Open());
    }

    private async Task<string> CreateGroupAsync(int[] orderIds, params (int, RoleName)[] signers) =>
        await new OrderGroupRepository(Db.Open()).CreateOrderGroupAsync(orderIds, signers, FileType.Pdf);

    /// <summary>Exports the orders and returns the text of the file without spaces.</summary>
    private async Task<string> ExportAsync(int[] orderIds, params (int, RoleName)[] signers)
    {
        var key = await CreateGroupAsync(orderIds, signers);
        await CreateExporter().ExportToPdfFileAsync(key);
        Assert.Equal(OrderGroupStatus.FileGenerated, (await new OrderGroupRepository(Db.Open()).GetOrderGroupByKeyAsync(key))!.Status);

        using var document = PdfDocument.Open(Path.Combine(_directory, key));
        var text = new StringBuilder();
        foreach (var page in document.GetPages())
        {
            text.Append(page.Text);
        }

        return string.Concat(text.ToString().Where(c => !char.IsWhiteSpace(c)));
    }

    private int AddEmployee(RoleName role, int subDepartmentId = 1) => Db.Data.AddEmployee(subDepartmentId, roles: role).Id;

    private string NameOf(int id) => Db.Data.Find<Employee>(id)!.LastName;

    [Fact]
    public async Task File_contains_the_order_and_the_signers()
    {
        var (director, accountant, head, liable) = (AddEmployee(RoleName.Director), AddEmployee(RoleName.ChiefAccountant),
            AddEmployee(RoleName.HeadOfDepartment), AddEmployee(RoleName.PersonallyLiableEmployee));
        var otherHead = AddEmployee(RoleName.HeadOfDepartment, 3);
        var manufacturer = Db.Data.Add(new Manufacturer { Name = "Maker", OrganizationId = 1 }).Id;
        var supplier = Db.Data.Add(new Supplier { Name = "Seller", OrganizationId = 1 }).Id;
        var reason = Db.Data.Add(new ReasonForSupplierChoice { Name = "Cheap", OrganizationId = 1 }).Id;
        var order = AddOrder(Budget, 1234.5m, configure: o =>
            (o.Description, o.CatNum, o.ManufacturerId, o.SupplierId, o.ReasonId) = ("Thermometer", "PH-7", manufacturer, supplier, reason));

        var text = await ExportAsync([order], (director, RoleName.Director), (accountant, RoleName.ChiefAccountant));

        foreach (var expected in new[]
                 {
                     "Thermometer", "MakerPH-7", "Seller", "Cheap", "30190000-7", "English30190000-7", "1,234.50", "$1,234.50", "Department1",
                     "Sub-department1", "FS-1-SourceFS-1", NameOf(director), NameOf(accountant), NameOf(head), NameOf(liable), "Last1F.M."
                 })
        {
            Assert.Contains(expected, text);
        }

        Assert.DoesNotContain(NameOf(otherHead), text);
        Assert.DoesNotContain("Totalbyfund", text);
    }

    [Fact]
    public async Task Description_of_the_cpv_is_in_the_language_of_the_user()
    {
        Host.User.Culture = "uk-UA";

        Assert.Contains("Ukrainian30190000-7", await ExportAsync([AddOrder(Budget)], (AddEmployee(RoleName.DeputyDirector), RoleName.DeputyDirector)));
    }

    [Fact]
    public async Task Totals_are_shown_for_every_group()
    {
        var secondFund = Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("FS-2").Id).Id;
        int[] orders = [AddOrder(Budget, 11), AddOrder(secondFund, 22), AddOrder(Budgets[1], 44), AddOrder(Budgets[2], 88)];

        var text = await ExportAsync(orders, (AddEmployee(RoleName.Director), RoleName.Director));

        foreach (var sum in new[] { "$11.00", "$22.00", "$33.00", "$44.00", "$77.00", "$88.00", "$165.00" })
        {
            Assert.Contains(sum, text);
        }
    }

    [Fact, Trait("Bug", "BUG-033")]
    public async Task Total_of_a_type_contains_only_its_orders()
    {
        int[] orders = [AddOrder(Budget, 11), AddOrder(Budget, 22, OrderType.Equipment)];

        var text = await ExportAsync(orders, (AddEmployee(RoleName.Director), RoleName.Director));

        Assert.Contains("Total$11.00", text);
        Assert.Contains("Total$22.00", text);
        Assert.DoesNotContain("$33.00", text);
    }

    [Fact, Trait("Bug", "BUG-034")]
    public async Task Signer_can_export_the_orders()
    {
        var director = AddEmployee(RoleName.Director);
        Db.User.Id = director;

        Assert.Contains(NameOf(director), await ExportAsync([AddOrder(Budget)], (director, RoleName.Director)));
    }

    [Fact]
    public async Task Director_is_required()
    {
        var key = await CreateGroupAsync([AddOrder(Budget)], (AddEmployee(RoleName.ChiefEconomist), RoleName.ChiefEconomist));

        var exception = await Assert.ThrowsAsync<ServiceException>(() => CreateExporter().ExportToPdfFileAsync(key));

        Assert.Equal("Employee with required Role Director/DeputyDirector is missing", exception.Message);
        Assert.Equal(OrderGroupStatus.Created, (await new OrderGroupRepository(Db.Open()).GetOrderGroupByKeyAsync(key))!.Status);
    }

    [Fact]
    public async Task Missing_and_generated_groups_are_skipped()
    {
        var key = await CreateGroupAsync([AddOrder(Budget)], (AddEmployee(RoleName.Director), RoleName.Director));
        await new OrderGroupRepository(Db.Open()).SetGroupStatusAsync(key, OrderGroupStatus.FileGenerated);
        await new OrderGroupRepository(Db.Open()).SetGroupStatusAsync("missing", OrderGroupStatus.FileGenerated);

        await CreateExporter().ExportToPdfFileAsync(key);
        await CreateExporter().ExportToPdfFileAsync("missing");

        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Endpoint_creates_a_group_and_exports_it()
    {
        var director = AddEmployee(RoleName.Director);
        int[] orders = [AddOrder(Budget), AddOrder(Budget)];

        var response = await SendAsync(HttpMethod.Post, "/export/pdf", new ExportToPdfRequest(orders, new() { [RoleName.Director] = director }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var key = (await ReadAsync(response)).GetProperty("fileKey").GetString()!;
        Assert.Matches("^[0-9a-f]{32}\\.pdf$", key);
        await Exporter.Received(1).ExportToPdfFileAsync(key);
        var group = (await new OrderGroupRepository(Db.Open()).GetOrderGroupByKeyAsync(key))!;
        Assert.Equal(orders, group.OrderIds.Order());
        Assert.Equal((director, RoleName.Director), (group.Employees.Single().EmployeeId, group.Employees.Single().Role));
    }

    [Fact]
    public async Task Request_is_validated()
    {
        var order = AddOrder(Budget);

        await AssertInvalidAsync(await ExportRequestAsync([], []), "OrderIds");
        await AssertInvalidAsync(await ExportRequestAsync([order, 99], []), "OrderIds[1]");
        await AssertInvalidAsync(await ExportRequestAsync([order], new() { [RoleName.Director] = 2 }), "SignEmployees[0]");
        await AssertInvalidAsync(await ExportRequestAsync(null, []), "OrderIds");
    }

    [Fact, Trait("Bug", "BUG-035")]
    public async Task Missing_signers_are_a_bad_request()
    {
        await AssertInvalidAsync(await ExportRequestAsync([AddOrder(Budget)], null), "SignEmployees");
    }

    [Fact, Trait("Bug", "BUG-035")]
    public async Task Request_without_a_director_is_a_bad_request()
    {
        await AssertInvalidAsync(await ExportRequestAsync([AddOrder(Budget)], []), "SignEmployees");
        await AssertInvalidAsync(await ExportRequestAsync([AddOrder(Budget)],
            new() { [RoleName.ChiefEconomist] = AddEmployee(RoleName.ChiefEconomist) }), "SignEmployees");
        Assert.Empty(Db.Data.Use(c => c.OrderGroups.ToList()));
        Assert.Equal(HttpStatusCode.OK, (await ExportRequestAsync([AddOrder(Budget)],
            new() { [RoleName.DeputyDirector] = AddEmployee(RoleName.DeputyDirector) })).StatusCode);
    }

    private Task<HttpResponseMessage> ExportRequestAsync(int[]? ids, Dictionary<RoleName, int>? signers) =>
        SendAsync(HttpMethod.Post, "/export/pdf", new { orderIds = ids, signEmployees = signers });
}
