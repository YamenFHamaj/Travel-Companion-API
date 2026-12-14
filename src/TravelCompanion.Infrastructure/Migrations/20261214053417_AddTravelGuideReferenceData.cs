using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTravelGuideReferenceData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "country_travel_guides",
                columns: table => new
                {
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Languages = table.Column<string>(type: "jsonb", nullable: false),
                    PaymentMethods = table.Column<string>(type: "jsonb", nullable: false),
                    TransportModes = table.Column<string>(type: "jsonb", nullable: false),
                    CultureAr = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CultureEn = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Source = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_country_travel_guides", x => x.CountryCode);
                });

            migrationBuilder.CreateTable(
                name: "visa_requirements",
                columns: table => new
                {
                    NationalityCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    DestinationCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    NotesAr = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    NotesEn = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Source = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_visa_requirements", x => new { x.NationalityCode, x.DestinationCode });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "country_travel_guides");

            migrationBuilder.DropTable(
                name: "visa_requirements");
        }
    }
}
