using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TerraMind.Server.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialEnterpriseV2Schema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FullName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    Role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Organization = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    GoogleSubjectId = table.Column<string>(type: "text", nullable: true),
                    MetaSubjectId = table.Column<string>(type: "text", nullable: true),
                    AuthProvider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    EncryptedContactPhone = table.Column<string>(type: "text", nullable: true),
                    EncryptedTotpSecret = table.Column<string>(type: "text", nullable: true),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    FailedLoginAttempts = table.Column<int>(type: "integer", nullable: false),
                    LockoutEndUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastLoginAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    EventType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    UserAgent = table.Column<string>(type: "text", nullable: true),
                    ResourcePath = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    StatusCode = table.Column<int>(type: "integer", nullable: false),
                    Details = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    TokenFamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReplacedByTokenHash = table.Column<string>(type: "text", nullable: true),
                    CreatedByIp = table.Column<string>(type: "text", nullable: true),
                    RevocationReason = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SoilSamples",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SampleCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Region = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Nitrogen = table.Column<double>(type: "double precision", nullable: false),
                    Phosphorus = table.Column<double>(type: "double precision", nullable: false),
                    Potassium = table.Column<double>(type: "double precision", nullable: false),
                    Temperature = table.Column<double>(type: "double precision", nullable: false),
                    Humidity = table.Column<double>(type: "double precision", nullable: false),
                    Ph = table.Column<double>(type: "double precision", nullable: false),
                    Rainfall = table.Column<double>(type: "double precision", nullable: false),
                    Ec = table.Column<double>(type: "double precision", nullable: false),
                    OrganicCarbon = table.Column<double>(type: "double precision", nullable: false),
                    SoilTexture = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Season = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    EncryptedFieldNotes = table.Column<string>(type: "text", nullable: true),
                    EncryptedPlotIdentifier = table.Column<string>(type: "text", nullable: true),
                    FertilityClass = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    FertilityConfidence = table.Column<double>(type: "double precision", nullable: false),
                    SoilHealthScore = table.Column<double>(type: "double precision", nullable: false),
                    TopRecommendedCrop = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TopCropConfidence = table.Column<double>(type: "double precision", nullable: false),
                    TopCropsJson = table.Column<string>(type: "text", nullable: false),
                    FertilityProbabilitiesJson = table.Column<string>(type: "text", nullable: false),
                    ShapCropJson = table.Column<string>(type: "text", nullable: false),
                    ShapFertilityJson = table.Column<string>(type: "text", nullable: false),
                    ModelMetadataJson = table.Column<string>(type: "text", nullable: false),
                    EmbeddingVectorLiteral = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoilSamples", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SoilSamples_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdvisoryReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SoilSampleId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserQuestion = table.Column<string>(type: "character varying(800)", maxLength: 800, nullable: true),
                    Language = table.Column<string>(type: "text", nullable: false),
                    EngineMode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ModelUsed = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EncryptedAdvisoryMarkdown = table.Column<string>(type: "text", nullable: false),
                    VoiceSummaryText = table.Column<string>(type: "text", nullable: true),
                    FertilizerPrescriptionJson = table.Column<string>(type: "text", nullable: false),
                    SalinityAssessmentJson = table.Column<string>(type: "text", nullable: false),
                    EconomicRoiJson = table.Column<string>(type: "text", nullable: false),
                    LiteratureReferencesJson = table.Column<string>(type: "text", nullable: false),
                    McpToolTraceJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvisoryReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdvisoryReports_SoilSamples_SoilSampleId",
                        column: x => x.SoilSampleId,
                        principalTable: "SoilSamples",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdvisoryReports_SoilSampleId_CreatedAtUtc",
                table: "AdvisoryReports",
                columns: new[] { "SoilSampleId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAtUtc",
                table: "AuditLogs",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EventType",
                table: "AuditLogs",
                column: "EventType");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenFamilyId",
                table: "RefreshTokens",
                column: "TokenFamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SoilSamples_FertilityClass",
                table: "SoilSamples",
                column: "FertilityClass");

            migrationBuilder.CreateIndex(
                name: "IX_SoilSamples_SampleCode",
                table: "SoilSamples",
                column: "SampleCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SoilSamples_UserId_CreatedAtUtc",
                table: "SoilSamples",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_GoogleSubjectId",
                table: "Users",
                column: "GoogleSubjectId",
                unique: true,
                filter: "\"GoogleSubjectId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_MetaSubjectId",
                table: "Users",
                column: "MetaSubjectId",
                unique: true,
                filter: "\"MetaSubjectId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_NormalizedEmail",
                table: "Users",
                column: "NormalizedEmail",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdvisoryReports");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "SoilSamples");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
