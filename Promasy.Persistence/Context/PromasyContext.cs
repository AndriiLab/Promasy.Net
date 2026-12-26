using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Promasy.Application.Interfaces;
using Promasy.Application.Persistence;
using Promasy.Application.Persistence.Views;
using Promasy.Core.Persistence;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;
using Promasy.Domain.Suppliers;
using Promasy.Domain.Vocabulary;
using Z.EntityFramework.Plus;

namespace Promasy.Persistence.Context
{
    /// <summary>
    /// EF Core context. Use it through <see cref="IDatabase"/>, except for seeding and migrations.
    /// </summary>
    public class PromasyContext : DbContext
    {
        public DbSet<Role> Roles { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        
        public DbSet<Address> Addresses { get; set; }
        public DbSet<Unit> Units { get; set; }
        public DbSet<OrderStatusHistory> OrderStatuses { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderGroup> OrderGroups { get; set; }
        public DbSet<OrderGroupEmployee> OrderGroupEmployees { get; set; }
        public DbSet<Cpv> Cpvs { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<FinanceSubDepartment> FinanceSubDepartments { get; set; }
        public DbSet<FinanceSource> FinanceSources { get; set; }
        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Manufacturer> Manufacturers { get; set; }
        public DbSet<ReasonForSupplierChoice> ReasonForSupplierChoice { get; set; }
        public DbSet<SubDepartment> SubDepartments { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        
        public DbSet<FinanceSubDepartmentsView> FinanceDepartmentsWithSpendView { get; set; }
        public DbSet<FinanceSourceView> FinanceSourceWithSpendView { get; set; }
        
        
#pragma warning disable CS8618
        /// <summary>Limits the data to the organization of the signed-in user. Without a user there is no limit.</summary>
        public PromasyContext(DbContextOptions<PromasyContext> options, IUserContext? userContext) : base(options)
        {
            // there is no user context at design time
            if (userContext?.IsAuthenticated() == true)
            {
                this.Filter<Organization>(q => q.Where(o => o.Id == userContext.GetOrganizationId()));
                this.Filter<IOrganizationAssociated>(q => q.Where(i => i.OrganizationId == userContext.GetOrganizationId()));
                // these have no OrganizationId of their own; a sub-department can be deleted while its budget remains, a source can not
                this.Filter<FinanceSubDepartment>(q => q.Where(f => f.FinanceSource.OrganizationId == userContext.GetOrganizationId()));
                this.Filter<FinanceSubDepartmentsView>(q => q.Where(f => f.FinanceSource.OrganizationId == userContext.GetOrganizationId()));
            }
        }
#pragma warning restore CS8618

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(PromasyContext).Assembly);
            modelBuilder.UseIdentityAlwaysColumns();
            ConfigureCustomFunctions(modelBuilder);
            ConfigureSoftDeleteFilter(modelBuilder);
            modelBuilder.HasDefaultSchema("PromasyCore");
        }

        private static void ConfigureSoftDeleteFilter(ModelBuilder modelBuilder)
        {
            var entityTypes = modelBuilder.Model.GetEntityTypes()
                .Select(t => t.ClrType)
                .Where(t => typeof(ISoftDeletable).IsAssignableFrom(t))
                .ToList();
            foreach (var entityType in entityTypes)
            {
                var entity = Expression.Parameter(entityType, "e");
                var notDeleted = Expression.Not(Expression.Property(entity, nameof(ISoftDeletable.Deleted)));
                modelBuilder.Entity(entityType).HasQueryFilter(Expression.Lambda(notDeleted, entity));
            }
        }

        private static void ConfigureCustomFunctions(ModelBuilder modelBuilder)
        {
#pragma warning disable CS8604

            modelBuilder.HasDbFunction(
                    typeof(PromasyDbFunction).GetMethod(nameof(PromasyDbFunction.GetEmployeeShortName), new[] {typeof(int)}))
                .HasName("FN_GetEmployeeShortName");

#pragma warning restore CS8604
        }
    }
}