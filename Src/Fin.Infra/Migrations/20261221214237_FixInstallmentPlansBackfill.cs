using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fin.Infra.Migrations
{
    /// <inheritdoc />
    public partial class FixInstallmentPlansBackfill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
-- 1. Link child installment rows (2..N) that had IsRecurring = false in legacy code
UPDATE ""Transactions"" t
SET ""InstallmentPlanId"" = 'inst-' || t.""ParentTransactionId""
WHERE t.""ParentTransactionId"" IS NOT NULL
  AND t.""InstallmentPlanId"" IS NULL
  AND EXISTS (
      SELECT 1 FROM ""InstallmentPlans"" ip WHERE ip.""Id"" = 'inst-' || t.""ParentTransactionId""
  );

-- 2. Mark future installment parcels (competence > current UTC month) as Pending (0),
--    and parcels up to current UTC month as Settled (1)
UPDATE ""Transactions"" t
SET ""Status"" = CASE
    WHEN t.""Competence"" > to_char(NOW() AT TIME ZONE 'UTC', 'YYYY-MM') THEN 0
    ELSE 1
END
WHERE t.""InstallmentPlanId"" IS NOT NULL
  AND t.""Status"" <> 2;

-- 3. Mark InstallmentPlans whose parcels are all settled as Completed (1)
UPDATE ""InstallmentPlans"" ip
SET
    ""Status"" = 1,
    ""UpdatedAt"" = NOW() AT TIME ZONE 'UTC'
WHERE ip.""Status"" = 0
  AND (
      SELECT COUNT(*)
      FROM ""Transactions"" t
      WHERE t.""InstallmentPlanId"" = ip.""Id""
        AND t.""Status"" = 1
  ) >= ip.""TotalInstallments"";
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Data-repair migration: no schema changes to revert.
        }
    }
}
