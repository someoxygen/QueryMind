using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QueryMind.Api.Migrations
{
    /// <inheritdoc />
    public partial class UserDatabases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Earlier registrations named administrator-configured endpoints that no longer exist; they cannot be carried over
            // (and two per workspace would violate the new unique index).
            migrationBuilder.Sql("DELETE FROM \"TargetRegistration\";");

            migrationBuilder.DropIndex(
                name: "IX_TargetRegistration_WorkspaceId",
                table: "TargetRegistration");

            migrationBuilder.RenameColumn(
                name: "Endpoint",
                table: "TargetRegistration",
                newName: "SslMode");

            migrationBuilder.AddColumn<string>(
                name: "Database",
                table: "TargetRegistration",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Host",
                table: "TargetRegistration",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Port",
                table: "TargetRegistration",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Schema",
                table: "TargetRegistration",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_TargetRegistration_WorkspaceId",
                table: "TargetRegistration",
                column: "WorkspaceId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TargetRegistration_WorkspaceId",
                table: "TargetRegistration");

            migrationBuilder.DropColumn(
                name: "Database",
                table: "TargetRegistration");

            migrationBuilder.DropColumn(
                name: "Host",
                table: "TargetRegistration");

            migrationBuilder.DropColumn(
                name: "Port",
                table: "TargetRegistration");

            migrationBuilder.DropColumn(
                name: "Schema",
                table: "TargetRegistration");

            migrationBuilder.RenameColumn(
                name: "SslMode",
                table: "TargetRegistration",
                newName: "Endpoint");

            migrationBuilder.CreateIndex(
                name: "IX_TargetRegistration_WorkspaceId",
                table: "TargetRegistration",
                column: "WorkspaceId");
        }
    }
}
