using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareLoop.Loops.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AiCostAndStallReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cost_usd",
                table: "ai_events",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "stall_reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    loop_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    stalled_at_step = table.Column<int>(type: "integer", nullable: false),
                    why = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    proposed_action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    rule_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    rule_proposed_value = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    rule_why = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    model = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stall_reviews", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_events_at",
                table: "ai_events",
                column: "at");

            migrationBuilder.CreateIndex(
                name: "ix_stall_reviews_loop_id",
                table: "stall_reviews",
                column: "loop_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stall_reviews");

            migrationBuilder.DropIndex(
                name: "ix_ai_events_at",
                table: "ai_events");

            migrationBuilder.DropColumn(
                name: "cost_usd",
                table: "ai_events");
        }
    }
}
