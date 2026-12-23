using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamerHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewScoresAndExclusions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReviewScores",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExcludedExecutables",
                columns: table => new
                {
                    Path = table.Column<string>(type: "TEXT", nullable: false, collation: "NOCASE")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExcludedExecutables", x => x.Path);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExcludedExecutables");

            migrationBuilder.DropColumn(
                name: "ReviewScores",
                table: "Games");
        }
    }
}
