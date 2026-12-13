using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Csomagkuldo.Migrations
{
    public partial class AddManagementFeatures : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "PackageStatuses",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Packages",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "CourierTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "CourierTasks",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Result",
                table: "CourierTasks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "CourierCars",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "PackageStatuses");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Packages");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "CourierTasks");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "CourierTasks");

            migrationBuilder.DropColumn(
                name: "Result",
                table: "CourierTasks");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "CourierCars");
        }
    }
}
