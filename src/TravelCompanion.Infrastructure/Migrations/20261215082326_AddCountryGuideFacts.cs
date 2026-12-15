using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCountryGuideFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CallingCode",
                table: "country_travel_guides",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FactsSource",
                table: "country_travel_guides",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FactsUpdatedAtUtc",
                table: "country_travel_guides",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LanguageCodes",
                table: "country_travel_guides",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CallingCode",
                table: "country_travel_guides");

            migrationBuilder.DropColumn(
                name: "FactsSource",
                table: "country_travel_guides");

            migrationBuilder.DropColumn(
                name: "FactsUpdatedAtUtc",
                table: "country_travel_guides");

            migrationBuilder.DropColumn(
                name: "LanguageCodes",
                table: "country_travel_guides");
        }
    }
}
