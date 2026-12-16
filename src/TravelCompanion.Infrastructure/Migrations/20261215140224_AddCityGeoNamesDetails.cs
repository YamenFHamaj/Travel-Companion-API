#pragma warning disable CA1861
﻿using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCityGeoNamesDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ArabicNameSource",
                table: "cities",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "none");

            migrationBuilder.AddColumn<int>(
                name: "GeoNameId",
                table: "cities",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Population",
                table: "cities",
                type: "integer",
                nullable: true);

            // Arabic names that differ from the English one were written by the seed or an editor; keep them.
            migrationBuilder.Sql("UPDATE cities SET \"ArabicNameSource\" = 'curated' WHERE \"ArabicName\" <> \"EnglishName\";");

            migrationBuilder.CreateIndex(
                name: "IX_cities_CountryCode_Population",
                table: "cities",
                columns: new[] { "CountryCode", "Population" });

            migrationBuilder.CreateIndex(
                name: "IX_cities_GeoNameId",
                table: "cities",
                column: "GeoNameId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_cities_CountryCode_Population",
                table: "cities");

            migrationBuilder.DropIndex(
                name: "IX_cities_GeoNameId",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "ArabicNameSource",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "GeoNameId",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "Population",
                table: "cities");
        }
    }
}
