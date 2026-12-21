using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChessUno.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReconnectWindow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "Reconnect0Utc",
                table: "Rooms",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Reconnect1Utc",
                table: "Rooms",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_Reconnect0Utc",
                table: "Rooms",
                column: "Reconnect0Utc",
                filter: "\"Reconnect0Utc\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_Reconnect1Utc",
                table: "Rooms",
                column: "Reconnect1Utc",
                filter: "\"Reconnect1Utc\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Rooms_Reconnect0Utc",
                table: "Rooms");

            migrationBuilder.DropIndex(
                name: "IX_Rooms_Reconnect1Utc",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "Reconnect0Utc",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "Reconnect1Utc",
                table: "Rooms");
        }
    }
}
