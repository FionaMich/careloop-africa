using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CareLoop.PatientApi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class HelperAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "access_ends_at",
                table: "devices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "devices",
                type: "text",
                nullable: false,
                defaultValue: "patient");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "access_ends_at",
                table: "devices");

            migrationBuilder.DropColumn(
                name: "role",
                table: "devices");
        }
    }
}
