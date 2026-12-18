using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareLoop.Loops.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GuidelineRefs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "guideline_refs",
                table: "summaries",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "guideline_refs",
                table: "summaries");
        }
    }
}
