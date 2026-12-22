using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamerHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AllowGamesWithoutExe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Games_ExecutablePath",
                table: "Games");

            migrationBuilder.CreateIndex(
                name: "IX_Games_ExecutablePath",
                table: "Games",
                column: "ExecutablePath",
                unique: true,
                filter: "\"ExecutablePath\" <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Games_ExecutablePath",
                table: "Games");

            migrationBuilder.CreateIndex(
                name: "IX_Games_ExecutablePath",
                table: "Games",
                column: "ExecutablePath",
                unique: true);
        }
    }
}
