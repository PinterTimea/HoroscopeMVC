using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoroscopeMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddCoordinatesToPerson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "People",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "People",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "People");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "People");
        }
    }
}
