using Microsoft.EntityFrameworkCore;
using Promasy.Core.Persistence;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;
using Promasy.Domain.Vocabulary;

namespace Promasy.Tests.Common.Database;

/// <summary>
/// Default data and builders. Every builder saves the entity and returns it with its id.
/// <para>
/// The default data has two organizations. The first one has department 1 with sub-departments 1 and 2, and department 2
/// with sub-department 3. The second one has department 3 with sub-department 4. Employee N works in sub-department N,
/// employee 1 is the administrator and is signed in, the others are users.
/// </para>
/// </summary>
public class TestData(SqliteDatabase database)
{
    public const int Year = 2025;

    private int _counter;

    /// <summary>Keeps the generated names unique in a copied database.</summary>
    internal void ContinueAfter(TestData source) => _counter = source._counter;

    internal void Seed()
    {
        // without a signed-in user there is no organization filter and explicit creators are kept
        database.User.Authenticated = false;
        foreach (var role in Enum.GetValues<RoleName>())
        {
            using var context = database.OpenContext();
            context.Roles.Add(new Role(role));
            context.SaveChanges();
        }

        AddOrganization("Organization 1");
        AddOrganization("Organization 2");
        AddDepartment("Department 1", 1);
        AddDepartment("Department 2", 1);
        AddDepartment("Department 3", 2);
        AddSubDepartment("Sub-department 1", 1, 1);
        AddSubDepartment("Sub-department 2", 1, 1);
        AddSubDepartment("Sub-department 3", 2, 1);
        AddSubDepartment("Sub-department 4", 3, 2);
        AddEmployee(1, 1, RoleName.Administrator);
        AddEmployee(2, 1, RoleName.User);
        AddEmployee(3, 1, RoleName.User);
        AddEmployee(4, 2, RoleName.User);
        database.User.Authenticated = true;
    }

    /// <summary>
    /// Saves the entity as is, on behalf of the given employee and regardless of the signed-in user.
    /// </summary>
    public T Add<T>(T entity, int creatorId = 1) where T : class
    {
        var isAuthenticated = database.User.Authenticated;
        database.User.Authenticated = false;
        try
        {
            using var context = database.OpenContext();
            context.Add(entity);
            foreach (var entry in context.ChangeTracker.Entries<IBaseEntity>().Where(e => e.State == EntityState.Added))
            {
                entry.Entity.CreatorId = creatorId;
            }

            context.SaveChanges();
            return entity;
        }
        finally
        {
            database.User.Authenticated = isAuthenticated;
        }
    }

    /// <summary>
    /// Reads or changes the stored data without the organization filter. Changes are saved.
    /// </summary>
    public TResult Use<TResult>(Func<Promasy.Persistence.Context.PromasyContext, TResult> action)
    {
        var isAuthenticated = database.User.Authenticated;
        database.User.Authenticated = false;
        try
        {
            using var context = database.OpenContext();
            var result = action(context);
            context.SaveChanges();
            return result;
        }
        finally
        {
            database.User.Authenticated = isAuthenticated;
        }
    }

    /// <summary>
    /// Finds the entity by its id, also a soft-deleted one.
    /// </summary>
    public T? Find<T>(int id) where T : class, IBaseEntity =>
        Use(c => c.Set<T>().IgnoreQueryFilters().AsNoTracking().FirstOrDefault(e => e.Id == id));

    public Organization AddOrganization(string name) => Add(new Organization
    {
        Name = name, Email = "org@example.com", Edrpou = "12345678", PhoneNumber = "100",
        Address = new Address
        {
            Country = "Ukraine", PostalCode = "01001", Region = "Kyiv", City = "Kyiv", CityType = CityType.City,
            Street = "Main", StreetType = StreetType.Street, BuildingNumber = "1"
        }
    });

    public Department AddDepartment(string name, int organizationId = 1) =>
        Add(new Department { Name = name, OrganizationId = organizationId });

    public SubDepartment AddSubDepartment(string name, int departmentId = 1, int organizationId = 1) =>
        Add(new SubDepartment { Name = name, DepartmentId = departmentId, OrganizationId = organizationId });

    public Employee AddEmployee(int subDepartmentId = 1, int organizationId = 1, params RoleName[] roles)
    {
        var number = ++_counter;
        return Use(c =>
        {
            var employee = new Employee
            {
                FirstName = $"First{number}", MiddleName = $"Middle{number}", LastName = $"Last{number}",
                UserName = $"user{number}", Email = $"user{number}@example.com", PrimaryPhone = $"+38000{number}",
                Password = "hash", SubDepartmentId = subDepartmentId, OrganizationId = organizationId, CreatorId = 1,
                Roles = c.Roles.Where(r => roles.Contains(r.Name)).ToList()
            };
            c.Employees.Add(employee);
            c.SaveChanges();
            return employee;
        });
    }

    public FinanceSource AddFinanceSource(string number = "FS-1", decimal total = 1000, int year = Year,
        int organizationId = 1, int creatorId = 1) => Add(new FinanceSource
    {
        Number = number, Name = $"Source {number}", FundType = FinanceFundType.CommonFund, Kpkvk = "1234567",
        Start = new DateOnly(year, 1, 1), End = new DateOnly(year, 12, 31),
        TotalEquipment = total, TotalMaterials = total, TotalServices = total, OrganizationId = organizationId
    }, creatorId);

    public FinanceSubDepartment AddFinanceSubDepartment(int financeSourceId, int subDepartmentId = 1, decimal total = 500,
        int creatorId = 1) => Add(new FinanceSubDepartment
    {
        FinanceSourceId = financeSourceId, SubDepartmentId = subDepartmentId,
        TotalEquipment = total, TotalMaterials = total, TotalServices = total
    }, creatorId);

    public Unit AddUnit(string name = "Piece", int organizationId = 1, int creatorId = 1) =>
        Add(new Unit { Name = name, OrganizationId = organizationId }, creatorId);

    public Cpv AddCpv(string code = "30190000-7", int level = 4, bool isTerminal = false, int? parentId = null) => Add(new Cpv
    {
        Code = code, Level = level, IsTerminal = isTerminal, ParentId = parentId,
        DescriptionEnglish = $"English {code}", DescriptionUkrainian = $"Ukrainian {code}"
    });

    /// <summary>
    /// Adds an order. The missing references are created.
    /// </summary>
    /// <param name="financeSubDepartmentId">budget of the order</param>
    /// <param name="configure">changes the order before it is saved</param>
    /// <param name="organizationId">organization of the order</param>
    /// <param name="creatorId">employee who has created it</param>
    public Order AddOrder(int financeSubDepartmentId, Action<Order>? configure = null, int organizationId = 1, int creatorId = 1)
    {
        var order = new Order
        {
            Description = "Paper", OnePrice = 10, Amount = 2, Type = OrderType.Material,
            FinanceSubDepartmentId = financeSubDepartmentId, OrganizationId = organizationId,
            Statuses = [new OrderStatusHistory { Status = OrderStatus.Created }]
        };
        configure?.Invoke(order);
        if (order.UnitId == 0)
        {
            order.UnitId = AddUnit($"Unit {++_counter}", organizationId).Id;
        }

        if (order.CpvId == 0)
        {
            order.CpvId = AddCpv().Id;
        }

        return Add(order, creatorId);
    }
}
