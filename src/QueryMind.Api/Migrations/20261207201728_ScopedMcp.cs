using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QueryMind.Api.Migrations
{
    /// <inheritdoc />
    public partial class ScopedMcp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "McpGrant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Digest = table.Column<string>(type: "text", nullable: false),
                    Expires = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AllowQuery = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_McpGrant", x => x.Id);
                    table.ForeignKey(
                        name: "FK_McpGrant_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "Workspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_McpGrant_Digest",
                table: "McpGrant",
                column: "Digest",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_McpGrant_WorkspaceId",
                table: "McpGrant",
                column: "WorkspaceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "McpGrant");
        }
    }
}
