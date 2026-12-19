using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TableAndTaste.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Stage1IdentityBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StaffInvitations_OrganizationId",
                table: "StaffInvitations");

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "RestaurantOrganizations",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BrandName",
                table: "RestaurantOrganizations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "RestaurantOrganizations",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "NPR");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "RestaurantOrganizations",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "RestaurantOrganizations",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "RestaurantOrganizations"
                SET "Name" = 'The Trio',
                    "LegalName" = 'The Trio',
                    "BrandName" = COALESCE("BrandName", 'Table & Taste'),
                    "Address" = COALESCE("Address", 'Mechi Highway, Birtamode-05, Jhapa 57204, Nepal'),
                    "Phone" = COALESCE("Phone", '+977 23-540118'),
                    "Email" = COALESCE("Email", 'hello@tableandtaste.com.np'),
                    "Currency" = 'NPR'
                WHERE "Name" = 'Table & Taste' AND "BrandName" IS NULL;

                UPDATE "AspNetUsers"
                SET "FullName" = 'Suman Rajbanshi'
                WHERE "FullName" = 'Development Owner';

                UPDATE "AspNetUsers"
                SET "FullName" = 'Bikash Limbu'
                WHERE "FullName" = 'Gordon Ramsay';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_StaffInvitations_InvitedByUserId",
                table: "StaffInvitations",
                column: "InvitedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffInvitations_OrganizationId_Status_ExpiresAtUtc",
                table: "StaffInvitations",
                columns: new[] { "OrganizationId", "Status", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffInvitations_RoleId",
                table: "StaffInvitations",
                column: "RoleId");

            migrationBuilder.AddForeignKey(
                name: "FK_StaffInvitations_AspNetRoles_RoleId",
                table: "StaffInvitations",
                column: "RoleId",
                principalTable: "AspNetRoles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StaffInvitations_AspNetUsers_InvitedByUserId",
                table: "StaffInvitations",
                column: "InvitedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StaffInvitations_AspNetRoles_RoleId",
                table: "StaffInvitations");

            migrationBuilder.DropForeignKey(
                name: "FK_StaffInvitations_AspNetUsers_InvitedByUserId",
                table: "StaffInvitations");

            migrationBuilder.DropIndex(
                name: "IX_StaffInvitations_InvitedByUserId",
                table: "StaffInvitations");

            migrationBuilder.DropIndex(
                name: "IX_StaffInvitations_OrganizationId_Status_ExpiresAtUtc",
                table: "StaffInvitations");

            migrationBuilder.DropIndex(
                name: "IX_StaffInvitations_RoleId",
                table: "StaffInvitations");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "RestaurantOrganizations");

            migrationBuilder.DropColumn(
                name: "BrandName",
                table: "RestaurantOrganizations");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "RestaurantOrganizations");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "RestaurantOrganizations");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "RestaurantOrganizations");

            migrationBuilder.CreateIndex(
                name: "IX_StaffInvitations_OrganizationId",
                table: "StaffInvitations",
                column: "OrganizationId");
        }
    }
}

