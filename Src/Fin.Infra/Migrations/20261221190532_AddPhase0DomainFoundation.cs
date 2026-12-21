using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fin.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase0DomainFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_UserId_DataMovimentacao",
                table: "Transactions");

            migrationBuilder.AddColumn<string>(
                name: "Competence",
                table: "Transactions",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "Transactions",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstallmentPlanId",
                table: "Transactions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceId",
                table: "Transactions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Nature",
                table: "Transactions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Origin",
                table: "Transactions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "RecurrenceRuleId",
                table: "Transactions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RelatedTransactionId",
                table: "Transactions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Transactions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "WalletId",
                table: "Transactions",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CorId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tags_Cor_CorId",
                        column: x => x.CorId,
                        principalTable: "Cor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Tags_Usuarios_UserId",
                        column: x => x.UserId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Wallets",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Nickname = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    NormalizedNickname = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    InitialBalance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CorId = table.Column<string>(type: "text", nullable: true),
                    IconId = table.Column<string>(type: "text", nullable: true),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wallets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Wallets_Cor_CorId",
                        column: x => x.CorId,
                        principalTable: "Cor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Wallets_Icon_IconId",
                        column: x => x.IconId,
                        principalTable: "Icon",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Wallets_Usuarios_UserId",
                        column: x => x.UserId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TransactionTags",
                columns: table => new
                {
                    TransactionId = table.Column<string>(type: "text", nullable: false),
                    TagId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransactionTags", x => new { x.TransactionId, x.TagId });
                    table.ForeignKey(
                        name: "FK_TransactionTags_Tags_TagId",
                        column: x => x.TagId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TransactionTags_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InstallmentPlans",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    OriginalDescription = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalInstallments = table.Column<int>(type: "integer", nullable: false),
                    StartDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CategoryId = table.Column<string>(type: "text", nullable: false),
                    WalletId = table.Column<string>(type: "text", nullable: true),
                    CreditCardId = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstallmentPlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InstallmentPlans_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InstallmentPlans_Usuarios_UserId",
                        column: x => x.UserId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InstallmentPlans_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalTable: "Wallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurrenceRules",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CurrentAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Frequency = table.Column<int>(type: "integer", nullable: false),
                    DayRule = table.Column<int>(type: "integer", nullable: false),
                    BillingDay = table.Column<int>(type: "integer", nullable: false),
                    AutoSettle = table.Column<bool>(type: "boolean", nullable: false),
                    CategoryId = table.Column<string>(type: "text", nullable: false),
                    WalletId = table.Column<string>(type: "text", nullable: true),
                    CreditCardId = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    StartDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastGeneratedCompetence = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurrenceRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurrenceRules_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurrenceRules_Usuarios_UserId",
                        column: x => x.UserId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RecurrenceRules_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalTable: "Wallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurrenceAmountHistories",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    RecurrenceRuleId = table.Column<string>(type: "text", nullable: false),
                    PreviousAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NewAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurrenceAmountHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurrenceAmountHistories_RecurrenceRules_RecurrenceRuleId",
                        column: x => x.RecurrenceRuleId,
                        principalTable: "RecurrenceRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_InstallmentPlanId",
                table: "Transactions",
                column: "InstallmentPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_RelatedTransactionId",
                table: "Transactions",
                column: "RelatedTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_UserId_DataMovimentacao",
                table: "Transactions",
                columns: new[] { "UserId", "DataMovimentacao" })
                .Annotation("Npgsql:IndexInclude", new[] { "Type", "Valor", "Status", "Nature" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_UserId_WalletId_Status",
                table: "Transactions",
                columns: new[] { "UserId", "WalletId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WalletId",
                table: "Transactions",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "UX_Transactions_RecurrenceRuleId_Competence",
                table: "Transactions",
                columns: new[] { "RecurrenceRuleId", "Competence" },
                unique: true,
                filter: "\"RecurrenceRuleId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Transactions_UserId_IdempotencyKey",
                table: "Transactions",
                columns: new[] { "UserId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InstallmentPlans_CategoryId",
                table: "InstallmentPlans",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_InstallmentPlans_UserId_Status",
                table: "InstallmentPlans",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InstallmentPlans_WalletId",
                table: "InstallmentPlans",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceAmountHistories_RecurrenceRuleId",
                table: "RecurrenceAmountHistories",
                column: "RecurrenceRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceRules_CategoryId",
                table: "RecurrenceRules",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceRules_UserId_Status",
                table: "RecurrenceRules",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceRules_WalletId",
                table: "RecurrenceRules",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_CorId",
                table: "Tags",
                column: "CorId");

            migrationBuilder.CreateIndex(
                name: "UX_Tags_UserId_NormalizedName",
                table: "Tags",
                columns: new[] { "UserId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TransactionTags_TagId",
                table: "TransactionTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Wallets_CorId",
                table: "Wallets",
                column: "CorId");

            migrationBuilder.CreateIndex(
                name: "IX_Wallets_IconId",
                table: "Wallets",
                column: "IconId");

            migrationBuilder.CreateIndex(
                name: "IX_Wallets_UserId_NormalizedName",
                table: "Wallets",
                columns: new[] { "UserId", "NormalizedName" });

            migrationBuilder.CreateIndex(
                name: "UX_Wallets_UserId_Default",
                table: "Wallets",
                column: "UserId",
                unique: true,
                filter: "\"IsDefault\" = true");

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_InstallmentPlans_InstallmentPlanId",
                table: "Transactions",
                column: "InstallmentPlanId",
                principalTable: "InstallmentPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_RecurrenceRules_RecurrenceRuleId",
                table: "Transactions",
                column: "RecurrenceRuleId",
                principalTable: "RecurrenceRules",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Transactions_RelatedTransactionId",
                table: "Transactions",
                column: "RelatedTransactionId",
                principalTable: "Transactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Wallets_WalletId",
                table: "Transactions",
                column: "WalletId",
                principalTable: "Wallets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Idempotent PostgreSQL Data Backfill (Phase 0)
            migrationBuilder.Sql(@"
INSERT INTO ""Wallets"" (""Id"", ""UserId"", ""Name"", ""NormalizedName"", ""Nickname"", ""NormalizedNickname"", ""Type"", ""InitialBalance"", ""IsDefault"", ""IsActive"", ""CreatedAt"", ""UpdatedAt"")
SELECT
    'wallet-default-' || u.""Id"",
    u.""Id"",
    'Carteira Principal',
    'carteira principal',
    'Principal',
    'principal',
    0,
    0,
    TRUE,
    TRUE,
    NOW() AT TIME ZONE 'UTC',
    NOW() AT TIME ZONE 'UTC'
FROM ""Usuarios"" u
WHERE NOT EXISTS (
    SELECT 1 FROM ""Wallets"" w WHERE w.""UserId"" = u.""Id"" AND w.""IsDefault"" = TRUE
);

UPDATE ""Transactions"" t
SET
    ""WalletId"" = COALESCE(t.""WalletId"", (SELECT w.""Id"" FROM ""Wallets"" w WHERE w.""UserId"" = t.""UserId"" AND w.""IsDefault"" = TRUE LIMIT 1)),
    ""Nature"" = CASE WHEN t.""Type"" = 0 THEN 0 ELSE 1 END,
    ""Status"" = 1,
    ""Origin"" = 0,
    ""Competence"" = COALESCE(
        to_char(
            CASE
                WHEN t.""DataMovimentacao"" IS NOT NULL AND isfinite(t.""DataMovimentacao"") THEN t.""DataMovimentacao""
                WHEN t.""CreatedAt"" IS NOT NULL AND isfinite(t.""CreatedAt"") THEN t.""CreatedAt""
                ELSE NOW()
            END AT TIME ZONE 'UTC',
            'YYYY-MM'
        ),
        ''
    );

INSERT INTO ""InstallmentPlans"" (""Id"", ""UserId"", ""OriginalDescription"", ""TotalAmount"", ""TotalInstallments"", ""StartDate"", ""CategoryId"", ""WalletId"", ""Status"", ""CreatedAt"", ""UpdatedAt"")
SELECT
    'inst-' || p.""Id"",
    p.""UserId"",
    regexp_replace(p.""Titulo"", '\s*\(\d+/\d+\)\s*$', ''),
    COALESCE((SELECT SUM(c.""Valor"") FROM ""Transactions"" c WHERE c.""Id"" = p.""Id"" OR c.""ParentTransactionId"" = p.""Id""), p.""Valor""),
    p.""Parcelas"",
    CASE
        WHEN p.""DataMovimentacao"" IS NOT NULL AND isfinite(p.""DataMovimentacao"") THEN p.""DataMovimentacao""
        WHEN p.""CreatedAt"" IS NOT NULL AND isfinite(p.""CreatedAt"") THEN p.""CreatedAt""
        ELSE NOW() AT TIME ZONE 'UTC'
    END,
    p.""CategoriaId"",
    p.""WalletId"",
    0,
    p.""CreatedAt"",
    p.""UpdatedAt""
FROM ""Transactions"" p
WHERE p.""Type"" = 1 AND p.""IsRecurring"" = TRUE AND p.""Parcelas"" >= 2 AND p.""ParentTransactionId"" IS NULL
  AND NOT EXISTS (SELECT 1 FROM ""InstallmentPlans"" ip WHERE ip.""Id"" = 'inst-' || p.""Id"");

UPDATE ""Transactions"" t
SET ""InstallmentPlanId"" = 'inst-' || COALESCE(t.""ParentTransactionId"", t.""Id"")
WHERE t.""Type"" = 1 AND t.""IsRecurring"" = TRUE AND t.""Parcelas"" >= 2
  AND EXISTS (SELECT 1 FROM ""InstallmentPlans"" ip WHERE ip.""Id"" = 'inst-' || COALESCE(t.""ParentTransactionId"", t.""Id""));

INSERT INTO ""RecurrenceRules"" (""Id"", ""UserId"", ""Type"", ""Title"", ""CurrentAmount"", ""Frequency"", ""DayRule"", ""BillingDay"", ""AutoSettle"", ""CategoryId"", ""WalletId"", ""Status"", ""StartDate"", ""EndDate"", ""LastGeneratedCompetence"", ""CreatedAt"", ""UpdatedAt"")
SELECT
    'rec-' || p.""Id"",
    p.""UserId"",
    p.""Type"",
    p.""Titulo"",
    p.""Valor"",
    2,
    0,
    COALESCE(
        EXTRACT(DAY FROM (
            CASE
                WHEN p.""DataMovimentacao"" IS NOT NULL AND isfinite(p.""DataMovimentacao"") THEN p.""DataMovimentacao""
                WHEN p.""CreatedAt"" IS NOT NULL AND isfinite(p.""CreatedAt"") THEN p.""CreatedAt""
                ELSE NOW()
            END AT TIME ZONE 'UTC'
        ))::int,
        1
    ),
    TRUE,
    p.""CategoriaId"",
    p.""WalletId"",
    0,
    CASE
        WHEN p.""DataMovimentacao"" IS NOT NULL AND isfinite(p.""DataMovimentacao"") THEN p.""DataMovimentacao""
        WHEN p.""CreatedAt"" IS NOT NULL AND isfinite(p.""CreatedAt"") THEN p.""CreatedAt""
        ELSE NOW() AT TIME ZONE 'UTC'
    END,
    p.""RecorrenciaEndDate"",
    COALESCE(
        to_char(
            CASE
                WHEN p.""DataMovimentacao"" IS NOT NULL AND isfinite(p.""DataMovimentacao"") THEN p.""DataMovimentacao""
                WHEN p.""CreatedAt"" IS NOT NULL AND isfinite(p.""CreatedAt"") THEN p.""CreatedAt""
                ELSE NOW()
            END AT TIME ZONE 'UTC',
            'YYYY-MM'
        ),
        ''
    ),
    p.""CreatedAt"",
    p.""UpdatedAt""
FROM ""Transactions"" p
WHERE p.""Type"" = 0 AND p.""IsRecurring"" = TRUE AND p.""ParentTransactionId"" IS NULL
  AND NOT EXISTS (SELECT 1 FROM ""RecurrenceRules"" rr WHERE rr.""Id"" = 'rec-' || p.""Id"");
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_InstallmentPlans_InstallmentPlanId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_RecurrenceRules_RecurrenceRuleId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Transactions_RelatedTransactionId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Wallets_WalletId",
                table: "Transactions");

            migrationBuilder.DropTable(
                name: "InstallmentPlans");

            migrationBuilder.DropTable(
                name: "RecurrenceAmountHistories");

            migrationBuilder.DropTable(
                name: "TransactionTags");

            migrationBuilder.DropTable(
                name: "RecurrenceRules");

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropTable(
                name: "Wallets");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_InstallmentPlanId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_RelatedTransactionId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_UserId_DataMovimentacao",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_UserId_WalletId_Status",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_WalletId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "UX_Transactions_RecurrenceRuleId_Competence",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "UX_Transactions_UserId_IdempotencyKey",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "Competence",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "InstallmentPlanId",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "InvoiceId",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "Nature",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "Origin",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "RecurrenceRuleId",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "RelatedTransactionId",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "WalletId",
                table: "Transactions");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_UserId_DataMovimentacao",
                table: "Transactions",
                columns: new[] { "UserId", "DataMovimentacao" })
                .Annotation("Npgsql:IndexInclude", new[] { "Type", "Valor" });
        }
    }
}
