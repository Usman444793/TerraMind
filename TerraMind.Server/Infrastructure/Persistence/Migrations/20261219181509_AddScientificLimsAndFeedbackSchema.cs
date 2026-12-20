using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TerraMind.Server.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScientificLimsAndFeedbackSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "FertilityClass",
                table: "SoilSamples",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AddColumn<string>(
                name: "AgronomistApprovalNotes",
                table: "SoilSamples",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AgronomistReviewRequired",
                table: "SoilSamples",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAtUtc",
                table: "SoilSamples",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByUserId",
                table: "SoilSamples",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "BoronMgKg",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "BulkDensityGCm3",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CaCo3Pct",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CecCmolKg",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ClayPct",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DataProvenance",
                table: "SoilSamples",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "EspPct",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "IronMgKg",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LabName",
                table: "SoilSamples",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModelVersionUsed",
                table: "SoilSamples",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PhMethod",
                table: "SoilSamples",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhosphorusMethod",
                table: "SoilSamples",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PotassiumMethod",
                table: "SoilSamples",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QcStatus",
                table: "SoilSamples",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RecommendationStatus",
                table: "SoilSamples",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RuleEngineVersion",
                table: "SoilSamples",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "SandPct",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Sar",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SiltPct",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SoilConstraintsJson",
                table: "SoilSamples",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SoilDepthCm",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "WaterHoldingCapacityPct",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ZincMgKg",
                table: "SoilSamples",
                type: "double precision",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecommendationFeedbacks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SoilSampleId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FollowedRecommendation = table.Column<bool>(type: "boolean", nullable: false),
                    ActualCropPlanted = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    ActualUreaKgHa = table.Column<double>(type: "double precision", nullable: true),
                    ActualDapKgHa = table.Column<double>(type: "double precision", nullable: true),
                    ActualMopKgHa = table.Column<double>(type: "double precision", nullable: true),
                    ActualAmendmentTonsHa = table.Column<double>(type: "double precision", nullable: true),
                    ActualInputCostPerHa = table.Column<double>(type: "double precision", nullable: true),
                    ActualHarvestedYieldTHa = table.Column<double>(type: "double precision", nullable: true),
                    Currency = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    EncryptedOutcomeNotes = table.Column<string>(type: "text", nullable: true),
                    VerificationStatus = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecommendationFeedbacks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecommendationFeedbacks_SoilSamples_SoilSampleId",
                        column: x => x.SoilSampleId,
                        principalTable: "SoilSamples",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationFeedbacks_SoilSampleId_RecordedAtUtc",
                table: "RecommendationFeedbacks",
                columns: new[] { "SoilSampleId", "RecordedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecommendationFeedbacks");

            migrationBuilder.DropColumn(
                name: "AgronomistApprovalNotes",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "AgronomistReviewRequired",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "ApprovedAtUtc",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "BoronMgKg",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "BulkDensityGCm3",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "CaCo3Pct",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "CecCmolKg",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "ClayPct",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "DataProvenance",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "EspPct",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "IronMgKg",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "LabName",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "ModelVersionUsed",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "PhMethod",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "PhosphorusMethod",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "PotassiumMethod",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "QcStatus",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "RecommendationStatus",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "RuleEngineVersion",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "SandPct",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "Sar",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "SiltPct",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "SoilConstraintsJson",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "SoilDepthCm",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "WaterHoldingCapacityPct",
                table: "SoilSamples");

            migrationBuilder.DropColumn(
                name: "ZincMgKg",
                table: "SoilSamples");

            migrationBuilder.AlterColumn<string>(
                name: "FertilityClass",
                table: "SoilSamples",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);
        }
    }
}
