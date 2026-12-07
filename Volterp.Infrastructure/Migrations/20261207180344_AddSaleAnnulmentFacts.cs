using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Volterp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleAnnulmentFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "AnnulmentDate",
                table: "Sales",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AnnulmentType",
                table: "Sales",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnnulmentDate",
                table: "Sales");

            migrationBuilder.DropColumn(
                name: "AnnulmentType",
                table: "Sales");
        }
    }
}
