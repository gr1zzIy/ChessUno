using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChessUno.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RoomClock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BaseSeconds",
                table: "Rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineUtc",
                table: "Rooms",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Increment",
                table: "Rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "PerMove",
                table: "Rooms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_DeadlineUtc",
                table: "Rooms",
                column: "DeadlineUtc",
                filter: "\"DeadlineUtc\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Rooms_DeadlineUtc",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "BaseSeconds",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "DeadlineUtc",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "Increment",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "PerMove",
                table: "Rooms");
        }
    }
}
