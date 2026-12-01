using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CL.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EsoneroContributivo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Esonero",
                schema: "hr",
                table: "Dipendenti",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EsoneroAl",
                schema: "hr",
                table: "Dipendenti",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EsoneroDal",
                schema: "hr",
                table: "Dipendenti",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Esonero",
                schema: "hr",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "EsoneroAl",
                schema: "hr",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "EsoneroDal",
                schema: "hr",
                table: "Dipendenti");
        }
    }
}
