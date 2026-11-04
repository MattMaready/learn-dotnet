using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace L15.EfCore.Data.Migrations
{
    /// <inheritdoc />
    public partial class RenameCustomerNameToFullName : Migration
    {
        /// <inheritdoc />
        // Exercise 5. EF Core 10 recognized this as a rename because nothing else about the column changed.
        // If you rename AND change the column (e.g. HasMaxLength(200) -> 150) in one step, EF generates
        // DropColumn + AddColumn instead, which deletes the data. Always read generated migrations.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Name",
                table: "Customers",
                newName: "FullName");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "FullName",
                table: "Customers",
                newName: "Name");
        }
    }
}
