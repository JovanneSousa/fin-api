# Issue: Saneamento de Fronteiras Arquiteturais e Lógicas Mal Posicionadas (`fin-api`)

> **Tipo:** `refactor` / `security` / `tech-debt`  
> **Origem:** Auditoria arquitetural realizada durante a criação da documentação modular AI-First (`CONTEXT.md` por camada).  
> **Referência de Arquitetura:** [CONTEXT.md](../../CONTEXT.md) | [Fin.Domain](../../Src/Fin.Domain/CONTEXT.md) | [Fin.Application](../../Src/Fin.Application/CONTEXT.md) | [Fin.Infra](../../Src/Fin.Infra/CONTEXT.md) | [Fin.API](../../Src/Fin.API/CONTEXT.md) | [Tests](../../Tests/Application.UnitTests/CONTEXT.md)

---

## Contexto e Motivação

Embora a **Fin-API** já possua uma separação saudável de projetos (`Fin.Domain`, `Fin.Application`, `Fin.Infra`, `Fin.API`) e controllers enxutas que delegam 100% para serviços de aplicação, a evolução acelerada das Fases 0 a 4 introduziu:

1. **Bugs funcionais e lacunas de segurança/atomicidade (P0)** — CORS bloqueando o header `Idempotency-Key`, permissão incorreta em edição de categoria, consultas de repositório sem filtro de tenant no predicado raiz e operações multi-escrita fora de `IUnitOfWork`.
2. **Lógicas mal posicionadas entre módulos (P1)** — configurações HTTP e exceções de banco em `Fin.Domain`, `Notificador` em `Fin.Infra`, regras puras de domínio e cálculos duplicados em `Fin.Application` (incluindo divergência de arredondamento `AwayFromZero` vs. `ToEven`), `SaveChangesAsync()` direto e lógica contábil em repositórios de `Fin.Infra`.
3. **Gargalos de performance e inconsistências de contrato (P2)** — loops N+1 em serviços, agregações em memória em repositórios, `BaseRepository` re-empacotando `DatabaseException` e descartando `CancellationToken`, mistura de AutoMapper com mapeamento manual.
4. **Higiene estrutural e organização de testes (P3)** — toda a suíte concentrada em `Tests/Application.UnitTests` com `Tests/API`, `Tests/Domain` e `Tests/Infra` vazios, `Nullable=disable` nos projetos `Src/*` e `HostedServices` sem lock distribuído.

---

## Resumo de Prioridades e Execução Sugerida

| Prioridade | Foco | Risco / Impacto | Estratégia de Entrega |
| :--- | :--- | :--- | :--- |
| **P0** | Bugs funcionais, isolamento de tenant e atomicidade | Alto (produção / segurança / consistência) | PR dedicado e imediato, sem quebra de contrato |
| **P1** | Fronteiras de módulo e movimentação de lógicas mal posicionadas | Alto (manutenibilidade e clareza arquitetural) | PRs incrementais por camada (Domain -> Infra -> Application -> API) |
| **P2** | Performance de queries, contratos HTTP e padronização de DTOs | Médio (latência, observabilidade e DX) | PRs focados com benchmarks/testes de regressão |
| **P3** | Segregação de testes, nullability e escala horizontal | Baixo/Médio (sustentabilidade de longo prazo) | PRs contínuos em paralelo às features |

---

## Plano Detalhado de Ações

### P0 — Bugs Funcionais, Segurança e Atomicidade

- [ ] **P0.1 — Liberar header `Idempotency-Key` no CORS**
  - **Onde:** `Src/Fin.API/Configuration/CorsConfig.cs:25`
  - **Problema:** `WithHeaders("Authorization", "Content-Type", "Accept", CorrelationIdMiddleware.CorrelationHeader)` omite `Idempotency-Key` (usado em `POST /api/transacoes/novo` e `POST /api/transacoes/refund`).
  - **Ação:** Adicionar `"Idempotency-Key"` em `WithHeaders`; atualizar `SecurityRegressionTests.cs`.

- [ ] **P0.2 — Corrigir permissão de edição em `CategoriesController`**
  - **Onde:** `Src/Fin.API/Controllers/CategoriesController.cs:99-100`
  - **Problema:** `PUT api/categories/atualizar/{id}` exige `FIN:CTG_CRIAR` em vez de `FIN:CTG_EDITAR`.
  - **Ação:** Alterar para `FIN:CTG_EDITAR` (validando compatibilidade com claims emitidas pelo `Identix / Auth.Api`).

- [ ] **P0.3 — Defense-in-depth: filtrar `userId` no predicado raiz dos repositórios**
  - **Onde:**
    - `Src/Fin.Infra/Repositories/TransacaoRepository.cs:146-153` (`GetRefundedAmountAsync`), `:160-185` (`GetByIdAsync`), `:294-298` (`GetByParentTransactionId`)
    - `Src/Fin.Infra/Repositories/CategoriaRepository.cs:16-38` (`GetByIdAsync`)
  - **Problema:** `GetByIdAsync(id, userId)` aplica `userId` apenas nos `.Include(...)`, deixando o predicado raiz sem filtro de tenant (`t.UserId == userId` / `c.UserId == userId || c.IsDefault`).
  - **Ação:** Incluir filtro explícito de `userId` no predicado raiz e cobrir com teste em `SecurityRegressionTests.cs`.

- [ ] **P0.4 — Garantir `IUnitOfWork` obrigatório em operações multi-escrita**
  - **Onde:**
    - `Src/Fin.Application/Services/TransacaoService.cs:339-354` (`SettleTransactionAsync` atualiza `Transacao` + `InstallmentPlan`)
    - `Src/Fin.Application/Services/RecurrenceService.cs:424-438` (`MaterializeCurrentMonthForRuleAsync` cria `Transacao` + atualiza `Invoice` + `RecurrenceRule`)
    - `Src/Fin.Application/Services/UsuarioService.cs:32-47,70-85` (cria/upsert `Usuario` + `EnsureDefaultWalletAsync`)
    - `Src/Fin.Application/Services/WalletService.cs:19,474-480` (`IUnitOfWork?` opcional — torna execução não-transacional se nulo; `AdjustBalanceAsync` fora de transação)
  - **Ação:** Tornar `IUnitOfWork` obrigatório via DI e envolver todas as operações multi-escrita em `ExecuteInTransactionAsync`.

---

### P1 — Fronteiras de Módulo e Lógicas Mal Posicionadas

- [ ] **P1.1 — Remover classes de infraestrutura/API de `Fin.Domain`**
  - **Onde:**
    - `Src/Fin.Domain/Models/SecuritySettings.cs` -> mover para `Src/Fin.API/Configuration/SecuritySettings.cs`.
    - `Src/Fin.Domain/Exceptions/DatabaseException.cs` -> mover para `Src/Fin.Application/Exceptions/DatabaseException.cs` (ou abstração de persistência na Application).
    - `Src/Fin.Infra/Notificacoes/Notificador.cs` -> mover para `Src/Fin.Application/Notificacoes/Notificador.cs` (não possui nenhuma dependência de infraestrutura).
    - `Src/Fin.Domain/Models/Categoria.cs:2-3,14,20,27,33` -> remover `[JsonIgnore]` e `[NotMapped]` do domínio (controlar via Fluent API e DTOs).

- [ ] **P1.2 — Desmembrar `TransactionService` e eliminar bypass de `Services/Shared/`**
  - **Onde:**
    - `Src/Fin.Application/Services/TransacaoService.cs` (947 linhas, 13 parâmetros no construtor; nome de arquivo difere de `TransactionService`).
    - `Src/Fin.Application/Services/RecurrenceService.cs:169,240,404-436` (acessa `ICreditCardRepository`/`IInvoiceRepository` diretamente em vez de `IInvoiceAllocationService`).
    - `Src/Fin.Application/Services/TransacaoService.cs:424-427,544-555` e `Src/Fin.Application/Services/InvoiceService.cs:376-378` (recalculam fatura diretamente via `_invoiceRepository`).
    - Construtores com fallback `new CategoryValidator(...)` / `new WalletResolver(...)` em `TransacaoService.cs:50-55`, `WalletService.cs:34-35`, `InstallmentService.cs:40-44`, `RecurrenceService.cs:43-44`, `CreditCardService.cs:31`, `InvoiceService.cs:42-45`.
  - **Ação:** Extrair serviços coesos (ex.: leitura/consulta de saldo e extrato vs. mutações/estornos/parcelamento legado), exigir dependências compartilhadas via DI sem `new` manual e rotear toda lógica de cartão/fatura por `IInvoiceAllocationService`.

- [ ] **P1.3 — Mover regras puras de domínio de `Fin.Application` para `Fin.Domain`**
  - **Onde:**
    - **Value Object `Competence` (`YYYY-MM`):** unificar parsing duplicado em `InvoiceService.cs:492-503` e `MonthlySnapshotService.cs:208-218` (hoje referenciado por `AnalyticsReportService`, `BudgetService` e `AllocationRuleService`).
    - **Arredondamento monetário único (`AwayFromZero`):** unificar `RoundMoney` duplicado em `CompetenceExpenseHelper.cs:52`, `PatrimonyReportService.cs:246`, `AnalyticsReportService.cs:412` e corrigir `Math.Round(..., 2)` (`ToEven`) em `RecurrenceService.cs:71,90,91,108`.
    - **`RecurrenceRule.NormalizeMonthlyAmount`:** mover de `RecurrenceService.cs:96-109` para `RecurrenceRule`.
    - **`Invoice.SyncLifecycleStatus`:** eliminar recomputação manual duplicada em `InvoiceService.cs:526-533`.
    - **`InstallmentPlan`:** mover cálculo de conclusão/parcelas pagas de `InstallmentService.cs:186-211` para `InstallmentPlan`.
    - **`AllocationRule.UpdateRule` (`Src/Fin.Domain/Models/AllocationRule.cs:54-63`):** aplicar validação de soma `== 100%` internamente (alinhando com `CategoryBudget.UpdateBudget`).
    - **`DTOs/TransacaoDTO.cs:104-106`:** remover `ParcelaValida` duplicado (já existe em `Transacao`).

- [ ] **P1.4 — Limpar repositórios de `Fin.Infra` (persistência pura)**
  - **Onde:**
    - Todos os 11 repositórios de escrita chamando `SaveChangesAsync()` diretamente em cada método -> migrar para persistência controlada por `IUnitOfWork.CommitAsync()` / `ExecuteInTransactionAsync`.
    - Lógica contábil duplicada (`IsCashInflow`, cálculo manual de `RemainingBalance` e filtro Accrual vs. Cash) em `ReportQueryRepository.cs:64-65,132,174,195-210,290-295`, `TransacaoRepository.cs:51-67,83,120-128`, `CreditCardRepository.cs:57`.
    - Criação/mutação de agregados dentro de repositórios (`InvoiceRepository.GetOrCreateForCycleAsync` sem proteção de concorrência em `UX_Invoices_CreditCardId_Competence`, `MonthlySnapshotRepository.UpsertAsync`).

- [ ] **P1.5 — Extrair endpoint `/health` de `TransacoesController`**
  - **Onde:** `Src/Fin.API/Controllers/TransacoesController.cs:186-190`
  - **Ação:** Migrar para ASP.NET Core Health Checks (`app.MapHealthChecks("/health")`) preservando compatibilidade temporária de rota caso `docker`/infra monitore `/api/transacoes/health`.

---

### P2 — Performance, Contratos HTTP e Consistência

- [ ] **P2.1 — Eliminar padrões N+1 em loops de serviços**
  - **Onde:**
    - `Src/Fin.Application/Services/WalletService.cs:424-457` (`GetBalanceSummaryAsync` por carteira)
    - `Src/Fin.Application/Services/CreditCardService.cs:182-212` (`GetCommittedLimitAsync` + `GetByCardAndCompetenceAsync` por cartão)
    - `Src/Fin.Application/Services/Shared/InvoiceAllocationService.cs:81-91,106-119`
    - `Src/Fin.Application/Services/MonthlySnapshotService.cs:109-118` (`ConsolidateAllUsersAsync` 3+ queries × 2 meses por usuário)

- [ ] **P2.2 — Migrar agregações em memória para SQL e completar `AsNoTracking()`**
  - **Onde:**
    - Agregação em memória: `ReportQueryRepository.cs:39-66,96-114,127-132`, `TransacaoRepository.cs:102-131`, `CreditCardRepository.cs:51-58`.
    - `AsNoTracking()` ausente: `CategoriaRepository.cs:84-87,286-292` (também substituir `.ToLower()` por comparação normalizada/sargable), `TransacaoRepository.cs:155-158`, `UsuarioRepository.cs:36-40`.

- [ ] **P2.3 — Corrigir `BaseRepository` e `UnitOfWork` (exceções e `CancellationToken`)**
  - **Onde:** `Src/Fin.Infra/Repositories/BaseRepository.cs:34-50`, `Src/Fin.Infra/Data/UnitOfWork.cs:45-48`.
  - **Ação:** Não capturar `OperationCanceledException` nem re-empacotar `DatabaseException` já lançada; aceitar e propagar `CancellationToken` em `BaseRepository.SaveChangesAsync(CancellationToken ct)`.

- [ ] **P2.4 — Unificar convenções de DTOs, Mapeamento e Contratos de Repositório**
  - **Onde:** `Src/Fin.Application/http/` vs. `Src/Fin.Application/DTOs/`; `ICategoriaRepository`/`ITransacaoRepository` retornando DTOs de Application; `IUsuarioService.CriarUsuarioAsync(Usuario)` expondo entidade; mistura AutoMapper vs. mapeamento manual.
  - **Trade-off:** Recomenda-se adotar **mapeamento manual/extension methods** (já padrão em 11 de 14 serviços) e descontinuar AutoMapper gradualmente, removendo a dependência externa.

- [ ] **P2.5 — Padronizar `GlobalExceptionHandler`, `MainController` e Status Codes HTTP**
  - **Onde:** `Src/Fin.API/Handlers/GlobalExceptionHandler.cs:21-65`, `Src/Fin.API/Controllers/MainController.cs:36-63`.
  - **Ação:** Alinhar `ContentType` (`application/json` para `ApiResponse` ou adotar RFC 7807 `ProblemDetails` de fato), evitar log duplicado de 500 com `UseSerilogRequestLogging`, remover `CustomResponse(ModelStateDictionary)` morto em `MainController`, e corrigir `AuthResponsesOperationFilter` para ignorar `[AllowAnonymous]`.

---

### P3 — Higiene Estrutural, Testes e Escala Horizontal

- [ ] **P3.1 — Segregar suíte de testes nas pastas existentes**
  - **Onde:** `Tests/Application.UnitTests` (12 arquivos) vs. pastas vazias `Tests/Domain`, `Tests/Infra`, `Tests/API`.
  - **Ação:** Criar projetos de teste dedicados por camada, renomear suítes `Phase0`–`Phase4` por domínio/feature, adicionar testes de integração de controllers com `WebApplicationFactory<Program>` e atualizar/aposentar `Tests/Application.UnitTests/docs/`.

- [ ] **P3.2 — Higiene de compilação, pacotes e escala horizontal**
  - Habilitar `<Nullable>enable</Nullable>` em `Fin.Domain`, `Fin.Application`, `Fin.Infra` e `Fin.API`.
  - Unificar namespace `Fin.Api.*` -> `Fin.API.*`.
  - Alinhar `Microsoft.EntityFrameworkCore.Design` (`10.0.9` -> `10.0.15`) em `Fin.Infra.csproj` e remover pacote não utilizado `Microsoft.AspNetCore.OpenApi` de `Fin.API.csproj`.
  - Propagar `CancellationToken` nas controllers legadas (`CategoriesController`, `TransacoesController`, `UsuarioController`).
  - Adicionar lock distribuído (ex.: PostgreSQL advisory lock) em `RecurrenceGenerationHostedService` e `MonthlySnapshotHostedService` para suportar múltiplas réplicas com segurança.

---

## Critérios de Aceite

1. Cada item concluído possui testes automatizados cobrindo o comportamento antes/depois (sem regressão nos 166 testes existentes).
2. Nenhuma alteração em P0–P2 quebra contratos públicos consumidos pelo `FinControl` (`fin`) ou `SmartApi` sem aviso/versionamento explícito.
3. Os arquivos `CONTEXT.md` de cada módulo alterado e o `CONTEXT.md` raiz são atualizados no mesmo PR de cada refatoração.
