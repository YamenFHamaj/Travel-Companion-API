#pragma warning disable CA1861
﻿using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHotelsPricesAndAdvisories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tiles imported before hotels were mapped are marked stale, so the next look-up imports hotels too;
            // until Overpass answers, the restaurants and other places already stored stay in use.
            migrationBuilder.Sql("UPDATE map_amenity_tiles SET \"FetchedAtUtc\" = '2000-01-01T00:00:00Z';");

            migrationBuilder.AddColumn<bool>(
                name: "Fee",
                table: "map_amenities",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Stars",
                table: "map_amenities",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceLevel",
                table: "countries",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PriceLevelYear",
                table: "countries",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "travel_advisories",
                columns: table => new
                {
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    SourceSlug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    AlertStatuses = table.Column<string>(type: "jsonb", nullable: false),
                    Sections = table.Column<string>(type: "jsonb", nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FetchedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_travel_advisories", x => x.CountryCode);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "travel_advisories");

            migrationBuilder.DropColumn(
                name: "Fee",
                table: "map_amenities");

            migrationBuilder.DropColumn(
                name: "Stars",
                table: "map_amenities");

            migrationBuilder.DropColumn(
                name: "PriceLevel",
                table: "countries");

            migrationBuilder.DropColumn(
                name: "PriceLevelYear",
                table: "countries");
        }
    }
}
