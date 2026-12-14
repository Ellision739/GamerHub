using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamerHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AlbumFavorites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AlbumFavorite",
                table: "Games",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFavorite",
                table: "GalleryFolders",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AlbumFavorite",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "IsFavorite",
                table: "GalleryFolders");
        }
    }
}
