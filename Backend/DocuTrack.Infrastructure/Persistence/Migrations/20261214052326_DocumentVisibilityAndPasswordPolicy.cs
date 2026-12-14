using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocuTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DocumentVisibilityAndPasswordPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "must_change_password",
                table: "USERS",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "offline_allowed",
                table: "DOCUMENTS",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "visibility_scope",
                table: "DOCUMENTS",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Private");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DOCUMENTS_visibility_scope",
                table: "DOCUMENTS",
                sql: "[visibility_scope] IN (N'Private', N'Department', N'ManagersOnly')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_DOCUMENTS_visibility_scope",
                table: "DOCUMENTS");

            migrationBuilder.DropColumn(
                name: "must_change_password",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "offline_allowed",
                table: "DOCUMENTS");

            migrationBuilder.DropColumn(
                name: "visibility_scope",
                table: "DOCUMENTS");
        }
    }
}
