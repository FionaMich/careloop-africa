using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareLoop.Messaging.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GatewayProviderIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "provider_message_id",
                table: "gateway",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_status",
                table: "gateway",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "send_attempts",
                table: "gateway",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "ix_gateway_provider_message_id",
                table: "gateway",
                column: "provider_message_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_gateway_provider_message_id",
                table: "gateway");

            migrationBuilder.DropColumn(
                name: "provider_message_id",
                table: "gateway");

            migrationBuilder.DropColumn(
                name: "provider_status",
                table: "gateway");

            migrationBuilder.DropColumn(
                name: "send_attempts",
                table: "gateway");
        }
    }
}
