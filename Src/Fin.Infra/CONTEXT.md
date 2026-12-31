# CONTEXT.md — Fin.Infra (`Src/Fin.Infra`)

> **Módulo:** Infraestrutura, Persistência e Repositórios (`Fin.Infra`) | **Target:** `net10.0` | **Leitura AI-First**
> Voltar ao índice raiz: [../../CONTEXT.md](../../CONTEXT.md)

---

## 1. Propósito e Responsabilidade

`Fin.Infra` implementa a **camada de persistência relacional (PostgreSQL + EF Core 10)**, mapeamento Fluent API (`IEntityTypeConfiguration<T>`), Migrations, controle transacional (`UnitOfWork`), repositórios concretos de leitura/escrita e a implementação em memória de `INotificador`.

---

## 2. Fronteiras e Regras de Dependência

- **Referências de Projeto Permitidas:** `Fin.Application` e `Fin.Domain`.
- **Proibido Depender De:** `Fin.API`.
- **Pacotes NuGet Atuais (`Fin.Infra.csproj`):** `Microsoft.EntityFrameworkCore` (`10.0.15`), `Microsoft.EntityFrameworkCore.Relational` (`10.0.15`), `Microsoft.EntityFrameworkCore.Design` (`10.0.9` — divergência de versão), `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.4`), `Microsoft.Extensions.Configuration.{Json,EnvironmentVariables,UserSecrets}` (`10.0.0`).
- **Configuração de Compilação:** `ImplicitUsings=enable`, `Nullable=disable`.

---

## 3. Mapa de Componentes e Lógicas Existentes

### 3.1 Contexto, Transações e Notificações (`Data/` e `Notificacoes/`)

| Arquivo | Responsabilidade e Lógicas |
| :--- | :--- |
| `Data/ApiDbContext.cs` | 20 `DbSet`s (`Transactions`, `Categories`, `UserHiddenCategories`, `Icon`, `IconeCategoriaUsuarios`, `Cor`, `CorCategoriaUsuarios`, `Usuarios`, `Wallets`, `WalletReserves`, `InstallmentPlans`, `RecurrenceRules`, `RecurrenceAmountHistories`, `CreditCards`, `Invoices`, `InvoicePayments`, `MonthlySnapshots`, `UserCategoryAllocations`, `CategoryBudgets`, `AllocationRules`). Carrega todas as 20 configurations via `ApplyConfigurationsFromAssembly`. |
| `Data/ApiDbContextFactory.cs` | Design-time factory para `dotnet ef`, resolvendo `Fin.API` e lendo `DefaultConnection` / `DEFAULT_CONNECTION` (contém `UserSecretsId` fixo). |
| `Data/UnitOfWork.cs` | `CommitAsync()` envolve `SaveChangesAsync`. `ExecuteInTransactionAsync<T>` usa `CreateExecutionStrategy()`, suporta chamadas reentrantes (`CurrentTransaction != null`) e faz rollback + `ChangeTracker.Clear()` se `_notificador.TemNotificacao()` ou em caso de exceção. |
| `Notificacoes/Notificador.cs` | Implementação scoped em memória (`List<Notificacao>`) de `INotificador`. |

### 3.2 Índices Únicos e Constraints Críticas (`Data/Configurations/`)

| Índice / Constraint | Tabela / Colunas | Regra de Negócio Protegida |
| :--- | :--- | :--- |
| `UX_Wallets_UserId_Default` | `Wallets(UserId)` filtrado `"IsDefault" = true` | Garante no máximo 1 carteira padrão por usuário. |
| `UX_Transactions_UserId_IdempotencyKey` | `Transactions(UserId, IdempotencyKey)` filtrado `IS NOT NULL` | Garante idempotência de criação/estorno/transferência/ajuste. |
| `UX_Transactions_RecurrenceRuleId_Competence` | `Transactions(RecurrenceRuleId, Competence)` filtrado `IS NOT NULL` | Impede duplicação de recorrência na mesma competência. |
| `UX_Invoices_CreditCardId_Competence` | `Invoices(CreditCardId, Competence)` | 1 fatura por cartão e mês (`YYYY-MM`). |
| `UX_MonthlySnapshots_UserId_Competence` | `MonthlySnapshots(UserId, Competence)` | 1 snapshot patrimonial por usuário e competência. |
| `UX_CategoryBudgets_UserId_CategoryId_Competence` | `CategoryBudgets(UserId, CategoryId, Competence)` | 1 orçamento por usuário/categoria/mês. |
| `UX_AllocationRules_UserId` | `AllocationRules(UserId)` | 1 regra 50/30/20 por usuário. |
| `IX_Transactions_UserId_DataMovimentacao` | Covering index incluindo `(Type, Valor, Status, Nature)` | Acelera consultas de saldo e extrato por período. |
| Chaves Compostas | `CorCategoriaUsuarios`, `IconeCategoriaUsuarios`, `UserCategoryAllocations`, `UserHiddenCategories` | Chave `(UserId, CategoriaId)` para overrides e ocultação. |

### 3.3 Repositórios (`Repositories/`)

| Repositório | Responsabilidade e Padrões Notáveis |
| :--- | :--- |
| `BaseRepository.cs` | Envolve operações em `ExecuteAsync`, traduzindo exceções de banco para `DatabaseException`. `SaveChangesAsync()` não aceita `CancellationToken`. |
| `TransacaoRepository.cs` | Consultas de saldo em caixa (SQL `SumAsync` em `GetBalanceSummaryAsync`), paginação (`GetPagedAsync`), comparativo mensal (`GetValuesByMonth` — agrega em memória), idempotência, estornos e CRUD. Retorna `BalanceSummaryResponse`/`SaldoMensalDTO`. |
| `CategoriaRepository.cs` | Consultas com `AsSplitQuery()` e `.Include` filtrado por `userId` para overrides de ícone/cor/bucket; gestão de categorias ocultas e catálogo de ícones/cores. Retorna `CategoriaDTO`/`IconDTO`/`CorDTO`. |
| `UsuarioRepository.cs` | CRUD e `UpsertUsuarioAsync` usando PostgreSQL nativo `INSERT ... ON CONFLICT DO UPDATE`. |
| `WalletRepository.cs` | CRUD de carteiras e reservas (`WalletReserves`), busca normalizada e `EnsureDefaultWalletAsync` com retry para race condition em `UX_Wallets_UserId_Default`. |
| `CreditCardRepository.cs` | CRUD de cartões, busca normalizada e `GetCommittedLimitAsync` (consulta faturas não pagas do cartão). |
| `InvoiceRepository.cs` | `GetOrCreateForCycleAsync`, consulta de fatura com itens/pagamentos (`AsSplitQuery`), timeline e CRUD de `Invoice`/`InvoicePayment`. |
| `InstallmentPlanRepository.cs` | Listagem com parcelas (`AsSplitQuery`), criação e remoção de planos. |
| `RecurrenceRuleRepository.cs` | CRUD de regras, histórico de valores e checagem `ExistsCycleTransactionAsync`. |
| `MonthlySnapshotRepository.cs` | Leitura de histórico, `UpsertAsync` e listagem de usuários ativos. |
| `CategoryBudgetRepository.cs` / `AllocationRuleRepository.cs` | CRUD de orçamentos mensais, regra 50/30/20 e overrides `UserCategoryAllocation`. |
| `ReportQueryRepository.cs` | Repositório CQRS read-only (`AsNoTracking`) retornando projection records (`ReportWalletSnapshotRow`, `ReportTransactionRow`, `ReportInvoiceRow`) para relatórios e orçamentos. |

---

## 4. Invariantes, Contratos e Armadilhas Conhecidas (Gotchas)

1. **`SaveChangesAsync()` Direto nos Repositórios:** todos os 11 repositórios de escrita chamam `SaveChangesAsync()` imediatamente em cada método. Dentro de `UnitOfWork.ExecuteInTransactionAsync`, isso ainda respeita a transação ativa, mas gera round-trips extras; fora do `UnitOfWork`, operações multi-repositório não são atômicas.
2. **Isolamento de Tenant (Atenção):** `TransacaoRepository.GetByIdAsync(id, userId)` e `CategoriaRepository.GetByIdAsync(id, userId)` atualmente filtram `userId` apenas nos `.Include(...)`, não no predicado raiz — a validação de posse depende hoje dos Services (risco de defense-in-depth).
3. **Double-Wrapping no `BaseRepository`:** chamar `SaveChangesAsync()` (que já chama `ExecuteAsync`) dentro de outro `ExecuteAsync` faz o `catch (Exception)` externo re-empacotar `DatabaseException` numa mensagem genérica e também captura `OperationCanceledException`.
4. **Divergências de Schema:** `Usuario.Nome` tem `MaxLength(150)` na configuration vs. `100` em `UsuarioValidation`; `Competence` tem `MaxLength(7)` em `CategoryBudget`/`MonthlySnapshot` vs. `10` em `Invoice`/`Transacao`/`RecurrenceRule`.
5. **Agregações em Memória:** `ReportQueryRepository` (`GetWalletsCashAsOfAsync`, `GetTotalUnpaidCreditCardPassivesAsync`), `TransacaoRepository.GetValuesByMonth` e `CreditCardRepository.GetCommittedLimitAsync` materializam linhas em memória para somar/agrupar em C#.

---

## 5. Anti-Patterns ("O que NÃO pertence a este módulo")

- **Não** colocar regras contábeis/de negócio (ex.: cálculo de `RemainingBalance` ou classificação `IsCashInflow`) duplicadas em repositórios.
- **Não** retornar DTOs de `Fin.Application` em novos repositórios (use entidades de domínio ou projection records dedicados de leitura).
- **Não** omitir filtro de `userId` no predicado raiz nem `AsNoTracking()` em consultas somente leitura.
- **Não** executar migrations manualmente no startup da API sem controle; use `dotnet ef database update`.

---

## 6. Pontos de Extensão

- **Nova entidade/tabela:** adicione `DbSet<T>` em `ApiDbContext.cs`, crie `Data/Configurations/<Entidade>Configuration.cs` (com `decimal(18,2)`, índices e `DeleteBehavior` explícitos), valide em `DbContextModelMappingTests.cs` e gere migration via:
  ```powershell
  dotnet tool run dotnet-ef migrations add <NomeMigration> --project Src/Fin.Infra --startup-project Src/Fin.API
  ```
- **Novo repositório:** defina a interface em `Fin.Application/Interfaces/Repositories/`, implemente herdando de `BaseRepository` propagando `CancellationToken`, use `AsNoTracking()` em leituras e registre em `Fin.API/Configuration/DiConfig.cs`.

---

## 7. Débitos Técnicos Mapeados

Itens específicos deste módulo registrados em [docs/issues/refactor-module-boundaries.md](../../docs/issues/refactor-module-boundaries.md):
- **P0:** Adicionar filtro de `userId` no predicado raiz em `TransacaoRepository` e `CategoriaRepository`.
- **P1:** Remover `SaveChangesAsync()` direto dos repositórios (centralizando em `UnitOfWork`), extrair lógica contábil/criação de agregados dos repositórios e mover `Notificador` para `Fin.Application`.
- **P2:** Migrar agregações em memória para SQL, adicionar `AsNoTracking()` faltante, corrigir double-wrapping e propagação de `CancellationToken` em `BaseRepository`/`UnitOfWork`.
- **P3:** Alinhar versão `Microsoft.EntityFrameworkCore.Design` (`10.0.9` -> `10.0.15`) e divergências de `MaxLength`.
