using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Promasy.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniqueUserName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Employees_UserName",
                schema: "PromasyCore",
                table: "Employees",
                column: "UserName",
                unique: true,
                filter: "\"Deleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Employees_UserName",
                schema: "PromasyCore",
                table: "Employees");
        }
    }
}
