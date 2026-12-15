#pragma warning disable CA1861
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceGoogleWithOpenStreetMap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GooglePlaceId",
                table: "places");

            // Google check dates say nothing about the map, so places start unchecked rather than "not found".
            migrationBuilder.DropColumn(
                name: "GoogleCheckedAtUtc",
                table: "places");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MapCheckedAtUtc",
                table: "places",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OsmKey",
                table: "places",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);


            migrationBuilder.CreateTable(
                name: "map_amenities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OsmKey = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Subtype = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ArabicName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    EnglishName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    Cuisine = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    OpeningHours = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Phone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Website = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FetchedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_map_amenities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "map_amenity_tiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AmenityCount = table.Column<int>(type: "integer", nullable: false),
                    FetchedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_map_amenity_tiles", x => x.Id);
                });




            migrationBuilder.CreateIndex(
                name: "IX_map_amenities_Kind_Latitude_Longitude",
                table: "map_amenities",
                columns: new[] { "Kind", "Latitude", "Longitude" });

            migrationBuilder.CreateIndex(
                name: "IX_map_amenities_OsmKey",
                table: "map_amenities",
                column: "OsmKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_map_amenity_tiles_Key",
                table: "map_amenity_tiles",
                column: "Key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "map_amenities");

            migrationBuilder.DropTable(
                name: "map_amenity_tiles");

            migrationBuilder.DropColumn(
                name: "OsmKey",
                table: "places");

            migrationBuilder.DropColumn(
                name: "MapCheckedAtUtc",
                table: "places");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "GoogleCheckedAtUtc",
                table: "places",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GooglePlaceId",
                table: "places",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }
    }
}
