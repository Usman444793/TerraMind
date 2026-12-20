using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TerraMind.Server.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEnvironmentalTelemetryColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EnvironmentalTelemetryJson",
                table: "SoilSamples",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EnvironmentalTelemetryJson",
                table: "SoilSamples");
        }
    }
}
