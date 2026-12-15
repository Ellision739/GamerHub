using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamerHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AlbumNamesAndGenreLookup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AlbumName",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "GenresResolved",
                table: "Games",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AlbumName",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "GenresResolved",
                table: "Games");
        }
    }
}
