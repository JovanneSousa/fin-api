# CONTEXT.md — Fin.Application (`Src/Fin.Application`)

> **Módulo:** Camada de Aplicação e Casos de Uso (`Fin.Application`) | **Target:** `net10.0` | **Leitura AI-First**
> Voltar ao índice raiz: [../../CONTEXT.md](../../CONTEXT.md)

---

## 1. Propósito e Responsabilidade

`Fin.Application` orquestra todos os **casos de uso da Fin-API**, coordenando entidades de `Fin.Domain`, contratos de repositório (Ports), fronteiras transacionais (`IUnitOfWork`), validação de fluxo via Notification Pattern (`BaseService` + `INotificador`), cache de leitura (`IMemoryCache`) e projeção para DTOs consumidos pela `Fin.API`.

---

## 2. Fronteiras e Regras de Dependência

- **Referências de Projeto Permitidas:** Apenas `Fin.Domain`.
- **Proibido Depender De:** `Fin.Infra` (EF Core, Npgsql, DbContext) e `Fin.API` (Controllers, ASP.NET Core HTTP).
- **Pacotes NuGet Atuais (`Fin.Application.csproj`):** `AutoMapper` (`16.3.0`), `Microsoft.Extensions.Caching.Abstractions` (`10.0.0`). Usa transitivamente `FluentValidation` (via `Fin.Domain`).
- **Configuração de Compilação:** `ImplicitUsings=enable`, `Nullable=disable` (embora arquivos recentes usem `?`).

---

## 3. Mapa de Componentes e Lógicas Existentes

### 3.1 Base e Serviços Transversais SOLID (`Services/BaseService.cs` e `Services/Shared/`)

| Arquivo / Tipo | Responsabilidade e Lógicas | Dependências |
| :--- | :--- | :--- |
| `Services/BaseService.cs` | Base de todos os serviços. `ExecuteAsync` captura `DatabaseException`, loga e notifica via `INotificador`; helpers `RetornaErroProcessamento<T>`, `RetornaSerieErrosProcessamento<T>` e `ExecutarValidacao<TV, TE>` (FluentValidation). | `INotificador`, `ILogger` |
| `Services/Shared/CategoryValidator.cs` | Ponto único de validação de categoria: existência, posse (`!IsDefault && UserId != userId`), compatibilidade de `Type` e bloqueio de categoria oculta. | `ICategoriaRepository` |
| `Services/Shared/WalletResolver.cs` | Resolve carteira ativa informada ou provisiona/retorna a `"Carteira Principal"` padrão. | `IWalletRepository` |
| `Services/Shared/FallbackCategoryResolver.cs` | Retorna categoria preferencial ou faz fallback para a 1ª categoria de despesa (ou qualquer) do usuário. | `ICategoriaRepository` |
| `Services/Shared/InvoiceAllocationService.cs` | Valida cartão ativo, aloca parcelas sequenciais em `Invoice`s via `BillingCycle` (`GetOrCreateForCycleAsync`), garante faturas `Open`, recalcula totais e resolve fatura alvo para estornos. | `ICreditCardRepository`, `IInvoiceRepository` |
| `Services/Shared/CompetenceExpenseHelper.cs` | Helper `internal static`: resolve `YYYY-MM`, calcula limites UTC do mês, agrega despesas líquidas por competência (`Despesa - Refund`, piso `0`) e `RoundMoney` (`AwayFromZero`). | Nenhuma |

### 3.2 Serviços Principais de Aplicação (`Services/`)

| Serviço (Arquivo) | Responsabilidade e Principais Regras | Usa `IUnitOfWork`? |
| :--- | :--- | :--- |
| `TransactionService` (`TransacaoService.cs`, 947L) | Ciclo de vida completo de transações: saldos, listagem paginada/período/mensal, criação com `IdempotencyKey`, recorrência legada de receita (12m) e parcelamento legado com sincronia de `InstallmentPlan`, efetivação (`Settle`), estorno (`Refund` em carteira ou fatura), edição (bloqueia `InvoiceSettlement`/`Transfer`/`BalanceAdjustment` e fatura fechada), exclusão atômica de transferência e limpeza de plano vazio. | Sim (Create, Refund, Update, Delete). **Ausente** em `SettleTransactionAsync`. |
| `CategoriaService` (`CategoriaService.cs`, 398L) | CRUD de categorias, ocultar/reativar categorias padrão, overrides por usuário (ícone, cor, `AllocationBucket`), bloqueia exclusão/troca de tipo com transações vinculadas, cache de 1h (`IMemoryCache`) para ícones e cores. | Sim (apenas em `AtualizarCategoriaPadraoAsync`). |
| `UsuarioService` (`UsuarioService.cs`, 106L) | Criação de usuário, upsert JIT OIDC (`GarantirUsuarioAsync`) com truncamento de nome/email, provisionamento da carteira padrão e busca por ID. | **Não** |
| `WalletService` (`WalletService.cs`, 500L) | CRUD de carteiras, busca fuzzy (`TextNormalizer`), troca atômica da carteira padrão, arquivamento (bloqueia padrão, cartões ativos, reservas > 0 ou saldo real != 0), transferência idempotente entre carteiras (par débito/crédito checando saldo disponível) e ajuste idempotente de saldo (`BalanceAdjustment`, impede saldo < reservado). | Opcional (`IUnitOfWork?`): usado em `SetDefault` e `Transfer`; **não** em `AdjustBalance`. |
| `WalletReserveService` (`WalletReserveService.cs`, 176L) | CRUD e operações de aporte (`Allocate`) / resgate (`Redeem`) em caixinhas. Valida saldo disponível da carteira e exige saldo zero para exclusão. | **Não** |
| `InstallmentService` (`InstallmentService.cs`, 249L) | Listagem de planos por status/competência, criação via `InstallmentPlan.GenerateInstallments` + alocação sequencial em fatura (se cartão), exclusão atômica bloqueando se houver parcela em fatura fechada/paga. | Sim (Create, Delete). |
| `RecurrenceService` (`RecurrenceService.cs`, 467L) | CRUD de recorrências, painel de assinaturas (equivalente mensal/anual + próximo vencimento), projeção até 5 anos, reajuste com `RecurrenceAmountHistory`, pause/resume/cancel e materialização idempotente mensal (`GenerateDueTransactionsAsync`). | Sim (Create, UpdateAmount). **Ausente** em `GenerateDueTransactionsAsync`. |
| `CreditCardService` (`CreditCardService.cs`, 216L) | CRUD de cartões, busca fuzzy (`/resolve`), arquivamento, timeline de faturas com `SyncLifecycleStatus` e resumo (limite comprometido/disponível, melhor dia de compra, fatura atual). | **Não** |
| `InvoiceService` (`InvoiceService.cs`, 569L) | Consulta de fatura (gera fatura virtual vazia para competências futuras), pagamento/edição/cancelamento sincronizado com `InvoiceSettlement`, `carry-over`, estorno direto na fatura e antecipação de parcelas futuras com desconto opcional. | Sim (todas as escritas). |
| `MonthlySnapshotService` (`MonthlySnapshotService.cs`, 219L) | Garante histórico de até 24 meses de `MonthlySnapshot` (cache TTL 15 min no mês atual), recálculo manual e consolidação em lote para todos os usuários ativos (mês anterior + atual). | **Não** |
| `PatrimonyReportService` (`PatrimonyReportService.cs`, 249L) | Relatório de patrimônio líquido (carteiras, liquidez, passivos de cartão, histórico de snapshots) e previsão de fluxo de caixa (1–12 meses, incluindo faturas em aberto e recorrências não materializadas, com detecção de risco de saldo negativo). | **Não** (leitura) |
| `AnalyticsReportService` (`AnalyticsReportService.cs`, 415L) | Saúde financeira (score, despesas fixas vs. variáveis, taxa de poupança, insights), calendário financeiro mensal e relatório comparativo (série mensal, variações e DRE por categoria). | **Não** (leitura) |
| `BudgetService` (`BudgetService.cs`, 322L) | Resumo mensal de orçamentos por categoria (`Accrual`, uso %, contagens por status), CRUD (apenas despesas, único por categoria/competência) e cópia do mês anterior com `overwrite`. | Sim (`CopyFromPreviousMonthAsync`). |
| `AllocationRuleService` (`AllocationRuleService.cs`, 275L) | Get/Upsert da regra 50/30/20 (default virtual quando não customizada) e resumo mensal agrupando despesas líquidas em `Essential`/`Want`/`Savings`/`Unclassified` contra receita real ou meta. | **Não** |

### 3.3 Contratos, DTOs e Mapeamento

- **`Interfaces/`:** `INotificador` (namespace `Fin.Application.Notificacoes`), `IUnitOfWork`, 12 interfaces em `Interfaces/Repositories/` (`IReportQueryRepository` define 3 projection records de leitura) e 18 interfaces em `Interfaces/Services/` (14 principais + 4 compartilhados).
- **`DTOs/` (19 arquivos) e `http/` (3 arquivos):** Requests/Responses estão divididos entre `http/RequestDTO/` (`TransactionRequest`, `CreateRefundRequest`), `http/ResponseDTO/ApiResponse.cs` e `DTOs/` (todos os módulos das Fases 0–4 + `ResponseSuccessDTO`/`ResponseErrorDTO`).
- **`Mapper/` (6 arquivos):** `ApplicationAssemblyMarker` + 5 Profiles do AutoMapper (`CategoriaProfile`, `CorProfile`, `IconProfile`, `TransacaoProfile`, `UsuarioProfile`).

---

## 4. Invariantes, Contratos e Armadilhas Conhecidas (Gotchas)

1. **Notification Pattern Obrigatório:** nunca lance exceções para erros de negócio ou validação; use `RetornaErroProcessamento<T>(...)` para que `MainController.CustomResponse` retorne `400` padronizado e `UnitOfWork` execute rollback automático.
2. **Descasamento de Nome em `TransacaoService.cs`:** o arquivo chama-se `TransacaoService.cs`, a classe é `TransactionService` e a interface é `ITransacaoService`.
3. **Arredondamento Divergente:** `CompetenceExpenseHelper`, `PatrimonyReportService` e `AnalyticsReportService` usam `MidpointRounding.AwayFromZero`, mas `RecurrenceService` usa `Math.Round(..., 2)` (`ToEven` padrão). Ao adicionar cálculos monetários novos, use `AwayFromZero`.
4. **Mapeamento Misto:** AutoMapper é usado apenas nos serviços legados (`TransactionService`, `UsuarioService` e `CategoriaService.Update`); os 11 serviços das Fases 0–4 usam mapeamento manual.
5. **Reuso de `MonthlySnapshotService.TryParseCompetence`:** `AnalyticsReportService`, `BudgetService` e `AllocationRuleService` chamam diretamente o método estático de `MonthlySnapshotService` para validar `YYYY-MM`.
6. **Bypasses Conhecidos de Shared Services:** `RecurrenceService` e partes de `TransacaoService`/`InvoiceService` ainda acessam `ICreditCardRepository`/`IInvoiceRepository` diretamente em vez de passar por `IInvoiceAllocationService`.

---

## 5. Anti-Patterns ("O que NÃO pertence a este módulo")

- **Não** importar EF Core, `ApiDbContext`, Npgsql ou tipos HTTP (`HttpContext`, `ActionResult`).
- **Não** duplicar validações de categoria, resolução de carteira ou alocação de fatura — reutilize `Services/Shared/`.
- **Não** colocar cálculos puros de domínio (ciclos, rateios, fórmulas de status) diretamente nos serviços quando pertencerem a entidades/VOs de `Fin.Domain`.
- **Não** executar múltiplas escritas coordenadas fora de `IUnitOfWork.ExecuteInTransactionAsync`.

---

## 6. Pontos de Extensão

- **Novo caso de uso:** crie/atualize interface em `Interfaces/Services/`, implemente herdando de `BaseService`, injete `IUnitOfWork` se houver mais de uma escrita, reutilize `Services/Shared/` e registre no `DiConfig.cs` da `Fin.API`.
- **Nova consulta analítica complexa:** prefira adicionar um projection record e método dedicado em `IReportQueryRepository` (evitando carregar entidades completas).
- **Novo DTO:** concentre em `DTOs/` usando `record` (evite criar novos arquivos em `http/`).

---

## 7. Débitos Técnicos Mapeados

Itens específicos deste módulo registrados em [docs/issues/refactor-module-boundaries.md](../../docs/issues/refactor-module-boundaries.md):
- **P0:** Adicionar `IUnitOfWork` em `SettleTransactionAsync`, `GenerateDueTransactionsAsync`, `UsuarioService` e tornar obrigatório em `WalletService`.
- **P1:** Desmembrar `TransactionService` (947L / 13 dependências), eliminar bypass de `IInvoiceAllocationService` em `RecurrenceService`/`InvoiceService`, remover fallback `new ...()` nos construtores e mover lógica pura de domínio para `Fin.Domain` (incluindo unificação de `RoundMoney` e `Competence`).
- **P2:** Eliminar N+1 queries (`WalletService`, `CreditCardService`, `InvoiceAllocationService`, `MonthlySnapshotService`), unificar `http/` vs `DTOs/`, desacoplar repositórios de DTOs e remover `Notificador` de `Fin.Infra` para cá.
