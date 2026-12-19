using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TableAndTaste.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class DefaultContactInfo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "RestaurantOrganizations"
                SET "Phone" = '9749211035',
                    "Email" = 'tableandtaste.local@gmail.com';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "RestaurantOrganizations"
                SET "Phone" = '+977 23-540118',
                    "Email" = 'hello@tableandtaste.com.np';
                """);
        }
    }
}

