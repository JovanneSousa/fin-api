using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fin.Infra.Migrations
{
    /// <inheritdoc />
    public partial class RepairLegacyRecurrenceRuleLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
-- Link legacy recurring income rows (parent and children) to their backfilled RecurrenceRules
-- while respecting the unique partial index UX_Transactions_RecurrenceRuleId_Competence.
WITH candidates AS (
    SELECT
        t.""Id"",
        'rec-' || COALESCE(t.""ParentTransactionId"", t.""Id"") AS target_rule_id,
        t.""Competence"",
        ROW_NUMBER() OVER (
            PARTITION BY 'rec-' || COALESCE(t.""ParentTransactionId"", t.""Id""), t.""Competence""
            ORDER BY CASE WHEN t.""ParentTransactionId"" IS NULL THEN 0 ELSE 1 END, t.""CreatedAt"" ASC, t.""Id"" ASC
        ) AS rn
    FROM ""Transactions"" t
    WHERE t.""RecurrenceRuleId"" IS NULL
      AND t.""Type"" = 0
      AND EXISTS (
          SELECT 1
          FROM ""RecurrenceRules"" r
          WHERE r.""Id"" = 'rec-' || COALESCE(t.""ParentTransactionId"", t.""Id"")
      )
)
UPDATE ""Transactions"" t
SET ""RecurrenceRuleId"" = c.target_rule_id
FROM candidates c
WHERE t.""Id"" = c.""Id""
  AND c.rn = 1
  AND NOT EXISTS (
      SELECT 1
      FROM ""Transactions"" existing
      WHERE existing.""RecurrenceRuleId"" = c.target_rule_id
        AND existing.""Competence"" = c.""Competence""
  );
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Data-repair migration: no schema changes to revert.
        }
    }
}
