using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamerHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class JournalEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Comment",
                table: "Sessions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Collection",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Hidden",
                table: "Games",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFavorite",
                table: "Games",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LaunchPath",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Review",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "Score",
                table: "Games",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Comment",
                table: "Sessions");

            migrationBuilder.DropColumn(
                name: "Collection",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "Hidden",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "IsFavorite",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "LaunchPath",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "Review",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "Score",
                table: "Games");
        }
    }
}
