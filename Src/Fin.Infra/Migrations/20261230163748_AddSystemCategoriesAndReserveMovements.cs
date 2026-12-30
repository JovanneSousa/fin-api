using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fin.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemCategoriesAndReserveMovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSystem",
                table: "Categories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "WalletReserveMovements",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    WalletId = table.Column<string>(type: "text", nullable: false),
                    WalletReserveId = table.Column<string>(type: "text", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Competence = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WalletReserveMovements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WalletReserveMovements_Usuarios_UserId",
                        column: x => x.UserId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WalletReserveMovements_WalletReserves_WalletReserveId",
                        column: x => x.WalletReserveId,
                        principalTable: "WalletReserves",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WalletReserveMovements_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalTable: "Wallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WalletReserveMovements_UserId_Competence",
                table: "WalletReserveMovements",
                columns: new[] { "UserId", "Competence" });

            migrationBuilder.CreateIndex(
                name: "IX_WalletReserveMovements_WalletId",
                table: "WalletReserveMovements",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "IX_WalletReserveMovements_WalletReserveId_OccurredAt",
                table: "WalletReserveMovements",
                columns: new[] { "WalletReserveId", "OccurredAt" });

            // Seed idempotente das 3 categorias técnicas de sistema (ocultas da UI de categorias do usuário).
            // Nenhuma transação legada é modificada.
            migrationBuilder.Sql(@"
INSERT INTO ""Categories"" (""Id"", ""Name"", ""Type"", ""UserId"", ""IsDefault"", ""IsSystem"", ""IconId"", ""CorId"", ""DefaultAllocationBucket"")
SELECT v.""Id"", v.""Name"", 1, NULL, FALSE, TRUE, i.""Id"", c.""Id"", NULL
FROM (VALUES
    ('sys-cat-transfer', 'Transferência'),
    ('sys-cat-invoice-settlement', 'Pagamento de fatura'),
    ('sys-cat-balance-adjustment', 'Ajuste de saldo')
) AS v(""Id"", ""Name"")
CROSS JOIN LATERAL (SELECT ""Id"" FROM ""Icon"" ORDER BY ""Id"" LIMIT 1) i
CROSS JOIN LATERAL (SELECT ""Id"" FROM ""Cor"" ORDER BY ""Id"" LIMIT 1) c
WHERE NOT EXISTS (
    SELECT 1 FROM ""Categories"" existing
    WHERE existing.""IsSystem"" = TRUE AND LOWER(existing.""Name"") = LOWER(v.""Name"")
);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""Categories"" WHERE ""IsSystem"" = TRUE;");

            migrationBuilder.DropTable(
                name: "WalletReserveMovements");

            migrationBuilder.DropColumn(
                name: "IsSystem",
                table: "Categories");
        }
    }
}
