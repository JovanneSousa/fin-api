# Mapeamento de Fluxos e Arquitetura — Fin-API (`docs/flows.md`)

Este documento mapeia os fluxos reais implementados na `Fin-API` cobrindo as **Fases 0, 1, 2A, 3 e 4**.

---

## 1. Visão Arquitetural

```mermaid
flowchart LR
    Front["FinControl (React 19 SPA)"] -->|OIDC JWT Bearer| Api["Fin.API (Controllers + JIT Middleware)"]
    Smart["SmartApi (Spring AI)"] -->|JWT Bearer| Api
    IdP["Identix / Auth.Api"] <-->|JWKS Discovery| Api
    Api --> App["Fin.Application (Services + Shared SOLID)"]
    Job1["RecurrenceGenerationHostedService (6h)"] --> App
    Job2["MonthlySnapshotHostedService (12h)"] --> App
    App --> Infra["Fin.Infra (Repositories + UnitOfWork + EF Core)"]
    Infra --> PG[(PostgreSQL)]
```

### Serviços Transversais SOLID (`Src/Fin.Application/Services/Shared/`)
- **`ICategoryValidator`:** valida existência, permissão (`IsDefault || UserId`), `Type` e bloqueio de categoria oculta (`IsCategoryHiddenAsync`).
- **`IWalletResolver`:** resolve carteira solicitada ou provisiona/retorna a `"Carteira Principal"` (`EnsureDefaultWalletAsync` idempotente).
- **`IFallbackCategoryResolver`:** resolve categoria preferencial ou faz fallback para a primeira categoria de despesa (ou qualquer) do usuário.
- **`IInvoiceAllocationService`:** valida cartão ativo, aloca transações em `Invoice`s sequenciais via `BillingCycle`, protege faturas fechadas/pagas, recalcula totais e resolve fatura de destino para estornos.
- **`CompetenceExpenseHelper`:** resolve competência `YYYY-MM`, limites UTC do mês, agrega despesas líquidas (`Despesa - Refund`) e padroniza `RoundMoney` (`AwayFromZero`).

---

## 2. Provisionamento JIT de Usuário e Carteira Padrão

```mermaid
sequenceDiagram
    participant Client as FinControl / SmartApi
    participant MW as UserJitProvisioningMiddleware
    participant Svc as UsuarioService
    participant Wallet as WalletRepository
    participant DB as PostgreSQL

    Client->>MW: Request com JWT válido (sub, name, email)
    MW->>MW: Verifica IMemoryCache (evita hit repetido)
    MW->>Svc: GarantirUsuarioAsync(sub, name, email)
    Svc->>DB: Upsert em Usuarios
    Svc->>Wallet: EnsureDefaultWalletAsync(userId)
    Wallet->>DB: Insere "Carteira Principal" (IsDefault=true) se ausente
    MW->>Client: Segue pipeline HTTP normalmente
```

---

## 3. Regra Contábil: Competência vs. Caixa (Anti-Dupla-Contagem)

```mermaid
flowchart LR
    subgraph Competencia["Visão de Competência (GetValuesByMonth / Categorias)"]
        C1["Compra / Parcela / Assinatura no Cartão\n(InvoiceId != null, Nature = Expense)"] --> C2["Contabiliza na Categoria original"]
        C3["Estorno (Nature = Refund)"] --> C4["Deduz da Despesa no período"]
    end

    subgraph Caixa["Visão de Caixa (GetBalanceSummaryAsync / GetSaldoTotal)"]
        X1["Transação em Carteira\n(InvoiceId == null, Data < início próximo mês)"] --> X2["RealBalance (Settled)\nProjectedBalance (+PendingIncome -PendingExpense)"]
        X3["Pagamento de Fatura\n(Nature = InvoiceSettlement, WalletId != null, InvoiceId == null)"] --> X4["Reduz saldo da Carteira e libera Limite\nNÃO soma novamente em GetValuesByMonth"]
    end
```

---

## 4. Fluxo de Transações, Estorno e Baixa (`/api/transacoes`)

| Endpoint | Permissão | Comportamento |
| :--- | :--- | :--- |
| `POST /api/transacoes/novo` | `FIN:TRN_CRIAR` | Aceita `Idempotency-Key`. Suporta `walletId` (ou carteira padrão) **ou** `creditCardId` (somente `Despesa`). Se `creditCardId` for informado, zera `WalletId`, aloca via `IInvoiceAllocationService` e recalcula faturas. Se parcelado legado (`isRecurring && parcelas >= 2`), cria também o `InstallmentPlan` vinculado. |
| `PATCH /api/transacoes/{id}/settle` | `FIN:TRN_EDITAR` | Transiciona `Pending -> Settled` e marca o `InstallmentPlan` associado como `Completed` quando todas as parcelas estiverem efetivadas. |
| `POST /api/transacoes/refund` | `FIN:TRN_CRIAR` | Exige `original.Nature == Expense` e valida saldo estornável (`alreadyRefunded + amount <= original.Valor`). Se a compra original for de cartão (`original.InvoiceId != null`), aloca o estorno na fatura original (se `Open`) ou na fatura aberta atual do cartão e recalcula o total (sem inflar saldo em caixa). |
| `PUT /api/transacoes/{id}` | `FIN:TRN_EDITAR` | Bloqueia edição de `InvoiceSettlement` e de lançamentos em faturas fechadas/pagas. Atualiza `Competence`, preserva alocação em faturas ao regenerar parcelas e recalcula todas as faturas afetadas. |
| `DELETE /api/transacoes/{id}` | `FIN:TRN_EXCLUIR` | Bloqueia exclusão de `InvoiceSettlement`, parcelas filhas individuais e lançamentos em faturas fechadas/pagas. Recalcula todas as faturas afetadas e remove `InstallmentPlan` vazio. |

---

## 5. Fluxo de Parcelamentos (`/api/installments`)

```mermaid
flowchart TD
    A["POST /api/installments"] --> B["ICategoryValidator (Despesa ativa)"]
    B --> C{"CreditCardId informado?"}
    C -- Sim --> D["Valida cartão ativo\nWalletId = null"]
    C -- Não --> E["IWalletResolver\n(Carteira informada ou Padrão)"]
    D --> F["InstallmentPlan.GenerateInstallments\n(rateio exato de centavos na 1ª parcela)"]
    E --> F
    F --> G["IUnitOfWork.ExecuteInTransactionAsync"]
    G --> H{"Cartão?"}
    H -- Sim --> I["AllocateSequentialAsync (BillingCycle 1..N)\n+ RecalculateInvoicesAsync"]
    H -- Não --> J["Salva Plan + Parcelas na Carteira"]
```

- `GET /api/installments?status=active|completed|all&competence=YYYY-MM`: para planos em cartão, a conclusão é calculada pelas faturas pagas (`Invoice.Status == Paid`), não apenas pelo status `Settled` da compra.
- `DELETE /api/installments/{id}`: bloqueia se houver parcela em fatura fechada/paga e recalcula todas as faturas afetadas após remover as parcelas.

---

## 6. Fluxo de Recorrências, Assinaturas e HostedService (`/api/recurrences`)

- **Criação e Edição (`POST` / `PUT`):** suportam `WalletId` ou `CreditCardId` (somente `Despesa`), com `Frequency` (`Weekly`..`Annual`) e `DayRule` (`FixedDay`, `NthBusinessDay`, `LastBusinessDay`). `UpdateAsync` preserva/troca `CreditCardId` sem contaminar `WalletId`.
- **Materialização Idempotente (`RecurrenceGenerationHostedService`):** executa a cada 6 horas verificando `ExistsCycleTransactionAsync(rule.Id, competence)` (protegido por `UX_Transactions_RecurrenceRuleId_Competence`). Se a regra apontar para um cartão arquivado, registra warning e ignora o ciclo sem criar transação órfã.
- **Painel de Assinaturas (`GET /api/recurrences/subscriptions-summary`):** consolida despesas recorrentes ativas (carteira e cartão), normalizando `MonthlyEquivalent`, `AnnualizedAmount`, `NextDueDate`, `CreditCardName` e `WalletName`.

---

## 7. Motor de Cartões e Faturas (`/api/cards` e `/api/invoices`)

```mermaid
stateDiagram-v2
    [*] --> Open: Compra alocada via BillingCycle
    Open --> Closed: Hoje > ClosingDate (ou CarryOver)
    Open --> PartiallyPaid: Pagamento parcial
    Open --> Paid: Pagamento integral
    Closed --> PartiallyPaid: Pagamento parcial
    Closed --> Paid: Pagamento integral
    Closed --> Overdue: Hoje > DueDate e RemainingBalance > 0
    PartiallyPaid --> Paid: Quitação do saldo
    PartiallyPaid --> Closed: CarryOver para próxima fatura
```

| Operação | Endpoint | Regras e Invariantes |
| :--- | :--- | :--- |
| **Pagamento** | `POST /api/invoices/{id}/pay` | Atômico via `IUnitOfWork`: cria `Transacao` (`InvoiceSettlement`) na carteira, cria `InvoicePayment`, atualiza `PaidAmount` e transiciona para `Paid` ou `PartiallyPaid`. |
| **Transporte de Saldo** | `POST /api/invoices/{id}/carry-over` | Extrai `RemainingBalance`, fecha a fatura atual (`Closed`, `PaidAmount = NetDueAmount` para evitar dupla contagem no limite comprometido) e soma em `CarriedOverAmount` da próxima fatura. |
| **Estorno na Fatura** | `POST /api/invoices/{id}/refund` | Bloqueia fatura já `Paid`, valida categoria de despesa ativa, cria `Transacao` (`Nature = Refund`) na fatura e recalcula `TotalAmount`. |
| **Antecipação de Parcelas** | `POST /api/invoices/{id}/anticipate` | Exige fatura destino `Open`, todas as parcelas de `Nature == Expense`, pertencentes ao **mesmo cartão**, em faturas **futuras `Open`** (`source.Competence > target.Competence`), desconto `<= soma`, e categoria de desconto válida. Move as parcelas, lança desconto opcional (`Refund`) e recalcula todas as faturas afetadas. |

---

## 8. Carteiras, Transferências, Ajuste de Saldo e Caixinhas/Reservas (`/api/wallets` — Fase 2A)

- **Troca de Carteira Padrão (`POST /api/wallets/{id}/set-default`):** atômica via `IUnitOfWork`, respeitando o índice único filtrado `UX_Wallets_UserId_Default`.
- **Transferência entre Carteiras (`POST /api/wallets/transfer`):** idempotente (`IdempotencyKey`), valida saldo disponível (`RealBalance - TotalReserved`) da carteira de origem e cria par atômico de transações (`Nature = Transfer`, débito na origem + crédito no destino). No saldo consolidado (`walletId == null`) e nos gráficos de competência, `Transfer` é neutro; na exclusão de qualquer perna, ambas são removidas atomicamente.
- **Ajuste de Saldo (`POST /api/wallets/{id}/adjust-balance`):** reconciliação idempotente via `Nature = BalanceAdjustment`, bloqueando saldo resultante menor que o total alocado em reservas.
- **Caixinhas / Reservas (`WalletReserve`):** reservas lógicas vinculadas a uma carteira (`allocate` / `redeem`). `AvailableBalance = RealBalance - sum(Reserves.CurrentAmount)`. Arquivamento de carteira é bloqueado se for padrão, possuir cartões ativos vinculados, saldo real diferente de zero ou reservas com saldo positivo.

---

## 9. Snapshots Patrimoniais e Relatórios Analíticos (`/api/reports` — Fase 3)

- **Consolidação de Snapshots (`MonthlySnapshot`):** o `MonthlySnapshotHostedService` consolida periodicamente (a cada 12h) o mês anterior e o atual para todos os usuários ativos. Sob demanda, `MonthlySnapshotService` executa backfill preguiçoso de até 24 meses (com cache TTL de 15 min para o mês corrente) e permite recálculo manual em `POST /api/reports/snapshots/recalculate`.
- **Patrimônio Líquido (`GET /api/reports/net-worth`):** soma o caixa das carteiras (quebrado por liquidez e reservas) e subtrai todos os passivos de faturas de cartão em aberto (`NetWorth = AvailableCash + ReservedCash - UnpaidCardPassives`).
- **Previsão de Fluxo de Caixa (`GET /api/reports/cash-flow-forecast`):** projeta de 1 a 12 meses combinando saldo inicial, transações pendentes em carteira, faturas em aberto e ocorrências virtuais de recorrências ativas ainda não materializadas (evitando dupla contagem), sinalizando risco de saldo negativo.
- **Saúde Financeira, Calendário e Comparativo:** `AnalyticsReportService` consolida taxa de poupança, despesas fixas vs. variáveis, calendário diário de vencimentos e comparativo/DRE por categoria sob `AccountingRegime` (`Accrual` ou `Cash`).

---

## 10. Planejamento Ativo: Orçamentos e Regra 50/30/20 (`/api/budgets` — Fase 4)

- **Orçamentos Mensais (`/api/budgets`):** `CategoryBudget` por `(UserId, CategoryId, Competence)` exclusivo para categorias de `Despesa`. O gasto realizado segue o regime de competência (`Accrual`: débito/PIX + cartão − `Refund`, ignorando `InvoiceSettlement`, `Transfer`, `BalanceAdjustment` e `Cancelled`). Status: `Exceeded` (`spent > planned`), `Warning` (`usage >= WarningThresholdPercent`, default `80%`) e `Normal`. Cópia do mês anterior (`POST /api/budgets/copy-previous`) é atômica via `IUnitOfWork` e respeita `overwrite` (default `false`).
- **Regra 50/30/20 (`/api/budgets/allocation-rule`):** `AllocationRule` por usuário (default virtual `50/30/20`, validação soma `== 100%`, `MonthlyIncomeTarget` opcional como fallback de `IncomeBase` quando a renda do mês ainda é zero). Categorias de despesa suportam `AllocationBucket` (`Essential`, `Want`, `Savings`), com overrides por usuário em categorias padrão via `UserCategoryAllocation`. No resumo (`/summary`), despesas sem balde aparecem em `Unclassified` e `SavingsRealized = SavingsCategoryExpenses + max(0, TotalIncome - TotalExpense)`.
