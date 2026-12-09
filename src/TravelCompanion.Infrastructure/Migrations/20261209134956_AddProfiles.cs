using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProfiles : Migration
    {
        private static readonly string[] ProfilePreferenceIndexColumns = ["ProfileId", "Category", "Value"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "profiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CountryOfResidenceCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    NationalityCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    PreferredLanguage = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    PreferredCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TimeFormat = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    MarketingConsent = table.Column<bool>(type: "boolean", nullable: false),
                    EmergencyWhatsApp = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    EmergencyEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    EmergencyMessageTemplate = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "profile_preferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Value = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profile_preferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_profile_preferences_profiles_ProfileId",
                        column: x => x.ProfileId,
                        principalTable: "profiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_profile_preferences_ProfileId_Category_Value",
                table: "profile_preferences",
                columns: ProfilePreferenceIndexColumns,
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "profile_preferences");

            migrationBuilder.DropTable(
                name: "profiles");
        }
    }
}
