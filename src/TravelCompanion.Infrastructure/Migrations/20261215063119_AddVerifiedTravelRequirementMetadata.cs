using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddVerifiedTravelRequirementMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConfidenceLevel",
                table: "visa_requirements",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastVerifiedAtUtc",
                table: "visa_requirements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "visa_requirements",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationStatus",
                table: "visa_requirements",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "AffectedCountryCode",
                table: "route_alerts",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfidenceLevel",
                table: "route_alerts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastVerifiedAtUtc",
                table: "route_alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceProvider",
                table: "route_alerts",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "route_alerts",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationStatus",
                table: "route_alerts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfidenceLevel",
                table: "visa_requirements");

            migrationBuilder.DropColumn(
                name: "LastVerifiedAtUtc",
                table: "visa_requirements");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "visa_requirements");

            migrationBuilder.DropColumn(
                name: "VerificationStatus",
                table: "visa_requirements");

            migrationBuilder.DropColumn(
                name: "AffectedCountryCode",
                table: "route_alerts");

            migrationBuilder.DropColumn(
                name: "ConfidenceLevel",
                table: "route_alerts");

            migrationBuilder.DropColumn(
                name: "LastVerifiedAtUtc",
                table: "route_alerts");

            migrationBuilder.DropColumn(
                name: "SourceProvider",
                table: "route_alerts");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "route_alerts");

            migrationBuilder.DropColumn(
                name: "VerificationStatus",
                table: "route_alerts");
        }
    }
}
