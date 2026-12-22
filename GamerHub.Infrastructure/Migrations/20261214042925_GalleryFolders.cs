using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamerHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GalleryFolders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "GameId",
                table: "Screenshots",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "TEXT");

            migrationBuilder.AddColumn<Guid>(
                name: "GalleryFolderId",
                table: "Screenshots",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasAlbum",
                table: "Games",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "GalleryFolders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GalleryFolders", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Screenshots_GalleryFolderId",
                table: "Screenshots",
                column: "GalleryFolderId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Screenshots_Owner",
                table: "Screenshots",
                sql: "(GameId IS NULL) <> (GalleryFolderId IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_Screenshots_GalleryFolders_GalleryFolderId",
                table: "Screenshots",
                column: "GalleryFolderId",
                principalTable: "GalleryFolders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Screenshots_GalleryFolders_GalleryFolderId",
                table: "Screenshots");

            migrationBuilder.DropTable(
                name: "GalleryFolders");

            migrationBuilder.DropIndex(
                name: "IX_Screenshots_GalleryFolderId",
                table: "Screenshots");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Screenshots_Owner",
                table: "Screenshots");

            migrationBuilder.DropColumn(
                name: "GalleryFolderId",
                table: "Screenshots");

            migrationBuilder.DropColumn(
                name: "HasAlbum",
                table: "Games");

            migrationBuilder.AlterColumn<Guid>(
                name: "GameId",
                table: "Screenshots",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);
        }
    }
}
