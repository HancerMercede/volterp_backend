using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Volterp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountingAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Accounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AccountType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsPostable = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Accounts_Accounts_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Accounts_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_CompanyId_Code",
                table: "Accounts",
                columns: new[] { "CompanyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_CompanyId_ParentId",
                table: "Accounts",
                columns: new[] { "CompanyId", "ParentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_ParentId",
                table: "Accounts",
                column: "ParentId");

            // Every company starts with the default chart; INSERT ... SELECT covers every existing tenant.
            migrationBuilder.Sql(
                """
                INSERT INTO "Accounts" ("Id", "CompanyId", "Code", "Name", "AccountType", "ParentId", "IsPostable", "IsActive", "Notes", "CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy")
                SELECT
                    gen_random_uuid(),
                    c."Id",
                    seed."Code",
                    seed."Name",
                    seed."AccountType",
                    NULL,
                    TRUE,
                    TRUE,
                    NULL,
                    CURRENT_TIMESTAMP,
                    NULL,
                    NULL,
                    NULL
                FROM "Companies" c
                CROSS JOIN (VALUES
                    ('1101', 'Efectivo y equivalentes', 'Asset'),
                    ('1102', 'Cuentas por cobrar', 'Asset'),
                    ('1300', 'Compras de mercaderías', 'Asset'),
                    ('2101', 'Cuentas por pagar', 'Liability'),
                    ('2102', 'ITBIS por pagar', 'Liability'),
                    ('3001', 'Utilidades retenidas', 'Equity'),
                    ('4011', 'Ventas de mercaderías', 'Income'),
                    ('5011', 'Costo de ventas', 'Expense')
                ) AS seed("Code", "Name", "AccountType");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Accounts");
        }
    }
}
