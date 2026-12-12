using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QueryMind.Api.Migrations
{
    /// <inheritdoc />
    public partial class WorkspaceOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "Workspaces",
                type: "text",
                nullable: false,
                defaultValue: "");
            migrationBuilder.Sql("""UPDATE "Workspaces" w SET "OwnerId"=(SELECT min(m."UserId") FROM "Members" m WHERE m."WorkspaceId"=w."Id") WHERE EXISTS (SELECT 1 FROM "Members" m WHERE m."WorkspaceId"=w."Id")""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Workspaces");
        }
    }
}

