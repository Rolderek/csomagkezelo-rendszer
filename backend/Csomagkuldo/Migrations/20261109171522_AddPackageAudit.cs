using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Csomagkuldo.Migrations
{
    public partial class AddPackageAudit : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ChangedByUserId",
                table: "PackageStatuses",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CreatedByUserId",
                table: "Packages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "CourierTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StartedByUserId",
                table: "CourierTasks",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PackageStatuses_ChangedByUserId",
                table: "PackageStatuses",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Packages_CreatedByUserId",
                table: "Packages",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CourierTasks_StartedByUserId",
                table: "CourierTasks",
                column: "StartedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CourierTasks_AspNetUsers_StartedByUserId",
                table: "CourierTasks",
                column: "StartedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Packages_AspNetUsers_CreatedByUserId",
                table: "Packages",
                column: "CreatedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PackageStatuses_AspNetUsers_ChangedByUserId",
                table: "PackageStatuses",
                column: "ChangedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CourierTasks_AspNetUsers_StartedByUserId",
                table: "CourierTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Packages_AspNetUsers_CreatedByUserId",
                table: "Packages");

            migrationBuilder.DropForeignKey(
                name: "FK_PackageStatuses_AspNetUsers_ChangedByUserId",
                table: "PackageStatuses");

            migrationBuilder.DropIndex(
                name: "IX_PackageStatuses_ChangedByUserId",
                table: "PackageStatuses");

            migrationBuilder.DropIndex(
                name: "IX_Packages_CreatedByUserId",
                table: "Packages");

            migrationBuilder.DropIndex(
                name: "IX_CourierTasks_StartedByUserId",
                table: "CourierTasks");

            migrationBuilder.DropColumn(
                name: "ChangedByUserId",
                table: "PackageStatuses");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Packages");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "CourierTasks");

            migrationBuilder.DropColumn(
                name: "StartedByUserId",
                table: "CourierTasks");
        }
    }
}
