# CONTEXT.md — Fin.Domain (`Src/Fin.Domain`)

> **Módulo:** Núcleo de Domínio (`Fin.Domain`) | **Target:** `net10.0` | **Leitura AI-First**
> Voltar ao índice raiz: [../../CONTEXT.md](../../CONTEXT.md)

---

## 1. Propósito e Responsabilidade

`Fin.Domain` concentra o **núcleo de regras puras de negócio** da Fin-API: entidades de domínio, Value Objects, serviços de domínio sem I/O, enums canônicos e validadores estruturais. Deve expressar invariantes financeiras (rateio de centavos, ciclo de faturamento, ciclo de vida de faturas, caixinhas/reservas, snapshots patrimoniais, orçamentos e regra 50/30/20) de forma independente de HTTP, banco de dados ou frameworks de infraestrutura.

---

## 2. Fronteiras e Regras de Dependência

- **Referências de Projeto Permitidas:** Nenhuma (camada mais interna da arquitetura).
- **Proibido Depender De:** `Fin.Application`, `Fin.Infra`, `Fin.API`, EF Core, ASP.NET Core ou bibliotecas de I/O.
- **Pacotes NuGet Atuais (`Fin.Domain.csproj`):** `FluentValidation` (`12.1.1`).
- **Configuração de Compilação:** `ImplicitUsings=enable`, `Nullable=disable` (embora arquivos mais novos usem anotações `?`).

---

## 3. Mapa de Componentes e Lógicas Existentes

### 3.1 Entidades Ricas / Semi-Ricas (`Models/`)

| Arquivo / Classe | Responsabilidade e Lógicas Implementadas |
| :--- | :--- |
| `Models/Entity.cs` | Classe base abstrata com `string Id = Guid.NewGuid().ToString()`. |
| `Models/Transacao.cs` | Ledger central. Constantes (`MinParcelas=2`, `MaxParcelas=120`, `MinTituloLength=2`, `MaxTituloLength=255`, `MesesJanelaRecorrencia=12`). Métodos: `FormatCompetence(date)`, `Settle()`, `Cancel()`, `ParcelaValida()`, `CalcularValoresParcelas(total, n)` (rateio exato de centavos na 1ª parcela), `ExtrairTituloBaseParcela`, `FormatarTituloParcela`. |
| `Models/InstallmentPlan.cs` | Plano de parcelamento. `GenerateInstallments(firstStatus, origin)` gera `N` instâncias mensais de `Transacao` usando o rateio de centavos de `Transacao` (1ª parcela recebe `firstStatus`, demais `Pending`); `Cancel()`. |
| `Models/RecurrenceRule.cs` | Regra de recorrência/assinatura. `Pause()`, `Resume()`, `Cancel(endDate?)`, `UpdateAmount(newAmount, effectiveFrom?)` (lança erro se `<= 0` e registra `RecurrenceAmountHistory`), `CalculateDueDateForMonth(y, m)`, `IsDueInMonth(y, m)`, `ProjectOccurrences(start, end)` e `CreateCycleTransaction(dueDate, competence, utcNow)`. |
| `Models/CreditCard.cs` | Cartão de crédito. `GetBestPurchaseDay()` (delega para `BillingCycle`), `CalculateAvailableLimit(committed)`, `UpdateNames(name, nickname)` (via `TextNormalizer`), `Archive()`. |
| `Models/Invoice.cs` | Motor de fatura. Propriedades computadas `NetDueAmount` e `RemainingBalance`; `RecalculateTotal(items)` (ignora `Cancelled`, abate `Refund`, limita `>= 0` e sincroniza `Paid`/`PartiallyPaid`); `SyncLifecycleStatus(utcNow)` (`Open -> Closed -> Overdue`); `RegisterPayment(amount)`; `AdjustPayment(old, new, utcNow)`; `ExtractCarryOverBalance()` (fecha fatura atual e retorna saldo restante); `ApplyCarryOver(amount)`. |
| `Models/Wallet.cs` | Carteira financeira. `CreateDefault(userId)`, `UpdateNames(name, nickname)`, `SetAsDefault()`, `UnsetDefault()`, `Archive()`. |
| `Models/WalletReserve.cs` | Caixinha/reserva lógica dentro de uma carteira. `UpdateDetails(...)`, `Allocate(amount)` (lança se `<= 0`), `Redeem(amount)` (lança se `<= 0` ou `> CurrentAmount`), `CalculateProgressPercentage()` (limitado `0..100`). |
| `Models/MonthlySnapshot.cs` | Fotografia patrimonial mensal. `UpdateMetrics(...)` calcula `AvailableCash`, `NetWorth`, `SavingsAmount` e `SavingsRate` (arredondamento 2 casas `AwayFromZero`). |
| `Models/CategoryBudget.cs` | Orçamento mensal por categoria. `DefaultWarningThresholdPercent = 80m`, `Create(...)`, `CalculateUsagePercent(spent)`, `EvaluateStatus(spent)` (`Exceeded`/`Warning`/`Normal`), `ValidateBudgetAmounts(...)`, `UpdateBudget(...)` (valida e lança `ArgumentOutOfRangeException`). |
| `Models/AllocationRule.cs` | Regra 50/30/20 customizável. `CreateDefault(userId)`, `ValidateAllocation(...)` (não-negativos e soma == `100m` em 2 casas), `IsValidAllocation()`, `UpdateRule(...)`. |

### 3.2 Entidades Anêmicas, Lookup e Tabelas de Junção (`Models/`)

| Grupo | Classes | Observações |
| :--- | :--- | :--- |
| **Entidades Legadas** | `Categoria`, `Usuario` | `Categoria` expõe `[NotMapped]` `Icone`, `Cor` e `AllocationBucket` lendo `.FirstOrDefault()` das coleções de override do usuário. `Usuario` possui `EhValido()` chamando `UsuarioValidation` e guardando `ValidationResult`. |
| **Lookup / Histórico** | `Cor`, `Icon`, `InvoicePayment`, `RecurrenceAmountHistory` | Herdam de `Entity`, sem comportamento próprio. |
| **Junção (Chave Composta)** | `CorCategoriaUsuario`, `IconeCategoriaUsuario`, `UserCategoryAllocation`, `UserHiddenCategory` | Não herdam de `Entity`; representam overrides e ocultação por `(UserId, CategoriaId)`. |
| **Não-Entidades (Atenção)** | `Notificacao`, `SecuritySettings` (+ `RateLimitingSettings`) | `Notificacao` é envelope de erro do Notification Pattern. `SecuritySettings` é config HTTP da API (débito técnico). |

### 3.3 Value Objects, Domain Services, Validations, Exceptions e Enums

| Pasta | Arquivos | Lógicas / Conteúdo |
| :--- | :--- | :--- |
| `ValueObjects/` | `BillingCycle.cs` | Record selado `(Year, Month, ClosingDate, DueDate)` com `Competence`, `ResolveForPurchase`, `ForMonth`, `NextCycle` e `CalculateBestPurchaseDay`. |
| `Services/` | `BusinessDayCalculator.cs`, `TextNormalizer.cs` | Cálculo de dia útil (`FixedDay`, `NthBusinessDay`, `LastBusinessDay`, seg–sex sem feriados) e normalização de texto (trim + remoção de acentos FormD/FormC + lowercase). |
| `Validations/` | `CreditCardValidation`, `InstallmentPlanValidation`, `RecurrenceRuleValidation`, `TransacaoValidation`, `UsuarioValidation` | Validadores `FluentValidation.AbstractValidator<T>`. |
| `Exceptions/` | `DatabaseException.cs` | Exceção de infraestrutura alojada no domínio (débito técnico). |
| `Enums/` (15 arquivos) | `AccountingRegime`, `AllocationBucket`, `BudgetStatus`, `CardBrand`, `EntryOrigin`, `InstallmentPlanStatus`, `InvoiceStatus`, `RecorrenciaType`, `RecurrenceDayRule`, `RecurrenceFrequency`, `RecurrenceStatus`, `TransacaoType`, `TransactionNature`, `TransactionStatus`, `WalletType` | Vocabulário fechado do domínio financeiro. |

---

## 4. Invariantes, Contratos e Armadilhas Conhecidas (Gotchas)

1. **Rateio Exato de Centavos:** `Transacao.CalcularValoresParcelas` coloca eventual diferença de arredondamento na **1ª parcela**, garantindo soma exata igual ao valor total.
2. **Overrides em `Categoria`:** As propriedades `[NotMapped]` (`Icone`, `Cor`, `AllocationBucket`) assumem que o repositório carregou as coleções já filtradas pelo `userId` atual; chamar em grafo não filtrado retorna override de outro usuário.
3. **Validação Assimétrica entre Entidades:** `CategoryBudget.UpdateBudget` valida internamente e lança exceção; já `AllocationRule.UpdateRule` **não** chama `ValidateAllocation` automaticamente — o chamador deve validar antes.
4. **Convivência Legado vs. Fase 0 em `Transacao`:** `Transacao` mantém campos legados (`IsRecurring`, `RecorrenciaType`, `Parcelas`, `ParcelaAtual`, `ParentTransactionId`) ao lado dos vínculos modernos (`InstallmentPlanId`, `RecurrenceRuleId`, `Nature`, `Status`, `Competence`). `RecorrenciaType` coexiste com `RecurrenceFrequency` e `TransacaoType` (PT) coexiste com `TransactionNature` (EN).
5. **Relógio (`DateTime.UtcNow`):** `Invoice.SyncLifecycleStatus(utcNow)` e `RecurrenceRule.CreateCycleTransaction(..., utcNow)` aceitam clock explícito, mas outros métodos de entidade chamam `DateTime.UtcNow` diretamente.

---

## 5. Anti-Patterns ("O que NÃO pertence a este módulo")

- **Não** adicionar classes de configuração HTTP/API (como `SecuritySettings`), DTOs de request/response ou lógica de serialização (`[JsonIgnore]`).
- **Não** adicionar anotações ou tipos de ORM (`[NotMapped]`, EF Core) — o mapeamento pertence a `Fin.Infra/Data/Configurations/`.
- **Não** colocar consultas, acesso a repositórios ou orquestração de transações de banco (`IUnitOfWork`).
- **Não** adicionar novas exceções de infraestrutura aqui.

---

## 6. Pontos de Extensão

- **Nova regra pura de negócio ou cálculo financeiro:** implemente na entidade proprietária (`Models/`), em um Value Object (`ValueObjects/`) ou em um Domain Service estático/sem estado (`Services/`).
- **Nova entidade:** herde de `Entity` (ou use chave composta se for tabela de junção), mantenha invariantes nos métodos de mutação e depois crie a `IEntityTypeConfiguration<T>` correspondente em `Fin.Infra`.
- **Novo enum:** adicione em `Enums/` e configure a conversão/armazenamento em `Fin.Infra/Data/Configurations/`.

---

## 7. Débitos Técnicos Mapeados

Itens específicos deste módulo registrados em [docs/issues/refactor-module-boundaries.md](../../docs/issues/refactor-module-boundaries.md):
- **P1:** Mover `SecuritySettings` para `Fin.API` e retirar `DatabaseException` do domínio; consolidar Value Object `Competence` e `MoneyRounding` único (`AwayFromZero`); mover lógica pura de `Fin.Application` de volta para entidades (`RecurrenceRule`, `InstallmentPlan`, `AllocationRule.UpdateRule`).
- **P3:** Habilitar `<Nullable>enable</Nullable>`, padronizar nomenclatura PT/EN e remover `ValidationResult` acoplado à entidade `Usuario`.
