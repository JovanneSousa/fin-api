# CONTEXT.md — Fin-API (.NET 10)

> **Propósito:** Fonte única de verdade (AI-First) para agentes de IA e desenvolvedores entenderem rapidamente a arquitetura, padrões SOLID, fluxos reais das Fases 0 e 1, armadilhas conhecidas e regras de contribuição da **Fin-API**.

---

## 1. Visão Geral do Projeto

API RESTful de gestão de finanças pessoais em **.NET 10** (`net10.0`), responsável por gerenciar usuários (JIT Provisioning via OIDC), carteiras base (`Wallet`), categorias, transações (`Ledger` com `Nature`, `Status`, `Origin`, `Competence` e `IdempotencyKey`), parcelamentos (`InstallmentPlan`), recorrências/assinaturas (`RecurrenceRule` + `RecurrenceGenerationHostedService`), cartões de crédito (`CreditCard`) e motor de faturas (`Invoice` + `BillingCycle`).

### Integrações no Ecossistema
- **`Identix / Auth.Api` (OIDC + JWT):** Validação via **JWKS Discovery** e provisionamento Just-in-Time no `UserJitProvisioningMiddleware` -> `UsuarioService.GarantirUsuarioAsync` (cria usuário + `"Carteira Principal"` automaticamente).
- **`FinControl` (`fin` — React 19 SPA):** Frontend web que consome todas as rotas das Fases 0 e 1.
- **`SmartApi` (Java + Spring AI):** Assistente financeiro via voz/texto que consome `/api/categories`, `/api/transacoes/novo` e endpoints *AI-Ready* (`/resolve`, `Idempotency-Key`).

---

## 2. Estrutura da Solution (`Fin.Infra` / `Fin.Application` / `Fin.Domain` / `Fin.API`)

| Projeto | Responsabilidade | Destaques |
| :--- | :--- | :--- |
| `Src/Fin.API` | `Program.cs`, Controllers (`MainController`, `TransacoesController`, `CategoriesController`, `UsuarioController`, `WalletsController`, `InstallmentsController`, `RecurrencesController`, `CreditCardsController`, `InvoicesController`, `ReportsController`, `BudgetsController`, `GoalsController`), `UserJitProvisioningMiddleware`, `LogContextMiddleware`, `GlobalExceptionHandler`, `RecurrenceGenerationHostedService` e `MonthlySnapshotHostedService` | `net10.0`. Claims-Based Auth (`FIN:CTG_*`, `FIN:TRN_*`). |
| `Src/Fin.Application` | Serviços de aplicação (`TransactionService`, `CategoriaService`, `UsuarioService`, `WalletService`, `WalletReserveService`, `InstallmentService`, `RecurrenceService`, `CreditCardService`, `InvoiceService`, `MonthlySnapshotService`, `PatrimonyReportService`, `AnalyticsReportService`, `BudgetService`, `AllocationRuleService`, `GoalService`), serviços transversais SOLID em `Services/Shared/` (`CategoryValidator`, `FallbackCategoryResolver`, `WalletResolver`, `InvoiceAllocationService`, `CompetenceExpenseHelper`), AutoMapper Profiles, DTOs e `IUnitOfWork` | `BaseService` + `INotificador` (Notification Pattern). Sem dependência de `Fin.Infra`. |
| `Src/Fin.Domain` | Entidades (`Transacao`, `Categoria`, `Usuario`, `Wallet`, `WalletReserve`, `InstallmentPlan`, `RecurrenceRule`, `RecurrenceAmountHistory`, `CreditCard`, `Invoice`, `InvoicePayment`, `MonthlySnapshot`, `CategoryBudget`, `AllocationRule`, `UserCategoryAllocation`, `FinancialGoal`, `GoalContribution`), Value Object `BillingCycle`, Services (`BusinessDayCalculator`, `TextNormalizer`), Enums (`AccountingRegime`, `AllocationBucket`, `BudgetStatus`, `GoalLinkType`, `GoalStatus`, `GoalPaceStatus`, etc.) e FluentValidation | Regras puras de domínio (rateio exato de centavos, ciclo de faturamento, `SyncLifecycleStatus`, reservas lógicas em caixinhas, snapshots patrimoniais, orçamentos/50-30-20 e ritmo de metas). |
| `Src/Fin.Infra` | `ApiDbContext` (EF Core 10 + Npgsql), `IEntityTypeConfiguration<T>`, `UnitOfWork`, Repositórios (`AsNoTracking`/`AsSplitQuery`, incluindo `MonthlySnapshotRepository`, `ReportQueryRepository`, `CategoryBudgetRepository`, `AllocationRuleRepository` e `FinancialGoalRepository`), `Notificador` e Migrations (Fases 0, 1, 2A, 3 e 4) | Índices únicos (`UX_Wallets_UserId_Default`, `UX_Transactions_UserId_IdempotencyKey`, `UX_Transactions_RecurrenceRuleId_Competence`, `UX_MonthlySnapshots_UserId_Competence`, `UX_CategoryBudgets_UserId_CategoryId_Competence`, `UX_AllocationRules_UserId`). |
| `Tests/Application.UnitTests` | Suíte `xUnit` + `Moq` + `EF Core SQLite` cobrindo serviços, `UnitOfWork`, mapeamento EF Core e invariantes das Fases 0, 1, 2A, 3 e 4 | **166 testes automatizados** passando. |

---

## 3. Padrões Arquiteturais e SOLID Obrigatórios

1. **Envelope HTTP (`MainController.CustomResponse`):** `200 OK` -> `{ "success": true, "data": ... }` | `400 Bad Request` -> `{ "success": false, "errors": [...] }`.
2. **Notification Pattern (`INotificador` + `BaseService`):** nunca lançar exceção para erro de negócio; usar `RetornaErroProcessamento<T>(...)`.
3. **Serviços Compartilhados SOLID (`Src/Fin.Application/Services/Shared/`):**
   - `ICategoryValidator`: ponto único de validação de categoria (existência, posse, `Type` e `IsCategoryHiddenAsync`).
   - `IWalletResolver`: ponto único de resolução de carteira ativa ou provisionamento da carteira padrão.
   - `IInvoiceAllocationService`: ponto único de validação de cartão ativo, alocação sequencial de parcelas em `Invoice` (`BillingCycle`), guarda de faturas abertas, recálculo de totais e resolução de fatura de estorno.
4. **Atomicidade (`IUnitOfWork.ExecuteInTransactionAsync`):** obrigatório em toda operação multi-etapa (parcelamentos, recorrências, pagamento/carry-over/estorno/antecipação de fatura, mutações de transações vinculadas a faturas).
5. **Regra Anti-Dupla-Contagem (Competência vs. Caixa):**
   - **Saldo em caixa (`GetBalanceSummaryAsync` / `GetSaldoTotal`):** considera `InitialBalance` das carteiras + transações com `InvoiceId == null`, `Status != Cancelled` e `DataMovimentacao < inicioProximoMes`. No consolidado (`walletId == null`), `Transfer` é ignorado (neutro); por carteira (`walletId != null`), `Transfer` soma na destino e subtrai na origem. Compras no cartão (`InvoiceId != null`) **não** reduzem caixa; pagamentos de fatura (`Nature == InvoiceSettlement`, `InvoiceId == null`) **reduzem** caixa.
   - **Comparativo mensal (`GetValuesByMonth`):** contabiliza despesas pela competência/compra (incluindo compras no cartão) e **exclui** `InvoiceSettlement`, `Transfer`, `BalanceAdjustment` e `Cancelled`, abatendo `Refund`.
6. **Autorização (`[ClaimsAuthorize]`):** Fases 0 e 1 reutilizam as claims `FIN:TRN_LER`, `FIN:TRN_CRIAR`, `FIN:TRN_EDITAR`, `FIN:TRN_EXCLUIR` (e `FIN:CTG_*` para categorias).

---

## 4. Fluxos Críticos (Resumo)

> Diagramas Mermaid e detalhes completos em **[docs/flows.md](docs/flows.md)**.

- **JIT Provisioning:** `UserJitProvisioningMiddleware` -> `UsuarioService.GarantirUsuarioAsync` -> `EnsureDefaultWalletAsync` (idempotente sob concorrência).
- **Compras no Cartão:** via `POST /api/transacoes/novo` (à vista ou parcelado com sincronização automática de `InstallmentPlan`), `POST /api/installments` (`CreditCardId`) ou `POST /api/recurrences` (`CreditCardId`).
- **Faturas (`/api/invoices`):** ciclo via `BillingCycle`, projeção de status `Open -> Closed -> Overdue`, pagamento total/parcial (`InvoiceSettlement`), `carry-over`, `refund` e `anticipate` (validando mesmo cartão, faturas futuras abertas e categoria de desconto).
- **Recorrências:** `RecurrenceGenerationHostedService` gera lançamentos idempotentes por `(RecurrenceRuleId, Competence)` a cada 6h e ignora cartões arquivados para evitar transações órfãs.
- **Planejamento Ativo (`/api/budgets` e `/api/goals`):** orçamentos mensais por categoria de despesa (`Accrual`, limiar `Warning` configurável e cópia do mês anterior com `overwrite`), regra 50/30/20 customizável (`AllocationRule` + `UserCategoryAllocation` para overrides em categorias padrão) e metas financeiras (`FinancialGoal` + `GoalContribution`) com vínculo opcional a `Wallet`/`WalletReserve`, ritmo linear (`±5 pp`), aporte mensal sugerido e `/api/goals/resolve` *AI-Ready*.

---

## 5. Comandos Úteis

```powershell
dotnet tool restore
dotnet build
dotnet test --verbosity minimal
dotnet tool run dotnet-ef database update --project Src/Fin.Infra --startup-project Src/Fin.API
```

Consulte **[docs/git-workflow.md](docs/git-workflow.md)** para o fluxo de branches (`branch -> preview -> main`).
