using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScratchBoard.ResourceAccess.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "scratch_items",
                columns: table => new
                {
                    id = table.Column<string>(type: "TEXT", nullable: false),
                    title = table.Column<string>(type: "TEXT", nullable: false),
                    description = table.Column<string>(type: "TEXT", nullable: true),
                    status = table.Column<string>(type: "TEXT", nullable: false, defaultValue: "open"),
                    priority = table.Column<string>(type: "TEXT", nullable: false, defaultValue: "medium"),
                    category = table.Column<string>(type: "TEXT", nullable: true),
                    tags_json = table.Column<string>(type: "TEXT", nullable: false, defaultValue: "[]"),
                    version = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 1),
                    created_at = table.Column<string>(type: "TEXT", nullable: false),
                    updated_at = table.Column<string>(type: "TEXT", nullable: false),
                    completed_at = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scratch_items", x => x.id);
                    table.CheckConstraint("CK_scratch_items_priority", "priority IN ('low', 'medium', 'high')");
                    table.CheckConstraint("CK_scratch_items_status", "status IN ('open', 'in_progress', 'done')");
                    table.CheckConstraint("CK_scratch_items_version", "version >= 1");
                });

            migrationBuilder.CreateIndex(
                name: "IX_scratch_items_category",
                table: "scratch_items",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "IX_scratch_items_priority",
                table: "scratch_items",
                column: "priority");

            migrationBuilder.CreateIndex(
                name: "IX_scratch_items_status",
                table: "scratch_items",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_scratch_items_updated_at",
                table: "scratch_items",
                column: "updated_at",
                descending: new bool[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "scratch_items");
        }
    }
}
