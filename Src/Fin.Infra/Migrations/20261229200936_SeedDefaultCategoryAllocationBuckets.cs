using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fin.Infra.Migrations
{
    /// <inheritdoc />
    public partial class SeedDefaultCategoryAllocationBuckets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Essenciais (1)
            migrationBuilder.Sql(@"
UPDATE ""Categories""
SET ""DefaultAllocationBucket"" = 1
WHERE ""IsDefault"" = TRUE
  AND ""Type"" = 1
  AND ""DefaultAllocationBucket"" IS NULL
  AND LOWER(""Name"") IN (
    'casa', 'moradia', 'aluguel', 'condomínio', 'condominio',
    'alimentação', 'alimentacao', 'mercado', 'supermercado',
    'transporte', 'combustível', 'combustivel', 'uber',
    'saúde', 'saude', 'farmácia', 'farmacia', 'plano de saúde', 'plano de saude',
    'educação', 'educacao', 'estudos', 'cursos',
    'contas', 'contas fixas', 'água', 'agua', 'luz', 'energia', 'internet', 'telefone',
    'impostos', 'taxas', 'seguros'
  );
");

            // Poupança e Investimentos (3)
            migrationBuilder.Sql(@"
UPDATE ""Categories""
SET ""DefaultAllocationBucket"" = 3
WHERE ""IsDefault"" = TRUE
  AND ""Type"" = 1
  AND ""DefaultAllocationBucket"" IS NULL
  AND LOWER(""Name"") IN (
    'investimentos', 'investimento', 'poupança', 'poupanca',
    'reserva', 'reserva de emergência', 'reserva de emergencia', 'aportes'
  );
");

            // Desejos (2) — demais categorias padrão de despesa
            migrationBuilder.Sql(@"
UPDATE ""Categories""
SET ""DefaultAllocationBucket"" = 2
WHERE ""IsDefault"" = TRUE
  AND ""Type"" = 1
  AND ""DefaultAllocationBucket"" IS NULL;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE ""Categories""
SET ""DefaultAllocationBucket"" = NULL
WHERE ""IsDefault"" = TRUE
  AND ""Type"" = 1;
");
        }
    }
}
