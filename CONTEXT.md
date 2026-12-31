# CONTEXT.md — Fin-API (.NET 10)

> **Propósito:** Hub e índice roteador **AI-First** da **Fin-API**. Leia este arquivo primeiro e, em seguida, abra **apenas o `CONTEXT.md` do(s) módulo(s) relevantes** para sua tarefa, evitando a leitura integral do repositório.

---

## 1. Visão Geral do Projeto

API RESTful de gestão de finanças pessoais em **.NET 10** (`net10.0`) + **PostgreSQL (EF Core 10)**, cobrindo **Fases 0, 1, 2A, 3 e 4**: usuários (JIT Provisioning via OIDC), múltiplas carteiras e caixinhas/reservas (`Wallet`, `WalletReserve`), categorias com overrides por usuário, ledger de transações (`Transacao` com `Nature`, `Status`, `Origin`, `Competence` e `IdempotencyKey`), parcelamentos (`InstallmentPlan`), recorrências/assinaturas (`RecurrenceRule` + `RecurrenceGenerationHostedService`), cartões de crédito e motor de faturas (`CreditCard`, `Invoice`, `BillingCycle`), snapshots patrimoniais e relatórios analíticos (`MonthlySnapshot`, `Reports`, `MonthlySnapshotHostedService`), e planejamento ativo (`CategoryBudget`, `AllocationRule` 50/30/20).

### Integrações no Ecossistema
- **`Identix / Auth.Api` (OIDC + JWT):** Validação via **JWKS Discovery** (`at+jwt`, `RS256`) e provisionamento JIT em `UserJitProvisioningMiddleware` -> `UsuarioService.GarantirUsuarioAsync`.
- **`FinControl` (`fin` — React 19 SPA):** Frontend web que consome todas as rotas das Fases 0 a 4.
- **`SmartApi` (Java + Spring AI):** Assistente financeiro via voz/texto que consome endpoints *AI-Ready* (`/api/wallets/resolve`, `/api/cards/resolve`, `/api/transacoes/novo` com `Idempotency-Key`).

---

## 2. Roteador de Leitura para Modelos de IA

Use a tabela abaixo para carregar apenas o contexto mínimo necessário:

| Se a tarefa envolve... | Leia primeiro | Complemento (se precisar) |
| :--- | :--- | :--- |
| Regras puras de negócio, entidades, enums, Value Objects, validações | [Src/Fin.Domain/CONTEXT.md](Src/Fin.Domain/CONTEXT.md) | [docs/flows.md](docs/flows.md) |
| Casos de uso, Services, Shared SOLID, DTOs, `IUnitOfWork`, `INotificador` | [Src/Fin.Application/CONTEXT.md](Src/Fin.Application/CONTEXT.md) | [Src/Fin.Domain/CONTEXT.md](Src/Fin.Domain/CONTEXT.md) |
| EF Core, `ApiDbContext`, Configurations, índices, Migrations, Repositórios | [Src/Fin.Infra/CONTEXT.md](Src/Fin.Infra/CONTEXT.md) | [Src/Fin.Application/CONTEXT.md](Src/Fin.Application/CONTEXT.md) |
| Controllers, rotas HTTP, Auth/Claims, CORS, Middlewares, Serilog, HostedServices | [Src/Fin.API/CONTEXT.md](Src/Fin.API/CONTEXT.md) | [Src/Fin.Application/CONTEXT.md](Src/Fin.Application/CONTEXT.md) |
| Testes unitários, SQLite `:memory:`, mapeamento EF Core, regressão de segurança | [Tests/Application.UnitTests/CONTEXT.md](Tests/Application.UnitTests/CONTEXT.md) | Módulo alvo da mudança |
| Fluxos end-to-end (diagramas Mermaid e invariantes de negócio) | [docs/flows.md](docs/flows.md) | `CONTEXT.md` do módulo |
| Refatoração arquitetural / débitos técnicos mapeados (P0–P3) | [docs/issues/refactor-module-boundaries.md](docs/issues/refactor-module-boundaries.md) | `CONTEXT.md` do módulo |

### Direção de Dependências entre Módulos

```mermaid
flowchart LR
    API["Fin.API<br/>(Host, Controllers, DI)"] --> App["Fin.Application<br/>(Use Cases, Ports, DTOs)"]
    API -.->|Composition Root| Infra["Fin.Infra<br/>(EF Core, Repos, UoW)"]
    Infra --> App
    App --> Domain["Fin.Domain<br/>(Entidades, VOs, Enums)"]
    Infra --> Domain
```

---

## 3. Invariantes Globais Obrigatórios

1. **Envelope HTTP (`MainController.CustomResponse`):** `200 OK` -> `{ "success": true, "data": ... }` | `400 Bad Request` -> `{ "success": false, "errors": [...] }`.
2. **Notification Pattern (`INotificador` + `BaseService`):** nunca lançar exceção para erro de negócio; usar `RetornaErroProcessamento<T>(...)`.
3. **Serviços Compartilhados SOLID (`Src/Fin.Application/Services/Shared/`):** reutilizar `ICategoryValidator`, `IWalletResolver`, `IFallbackCategoryResolver`, `IInvoiceAllocationService` e `CompetenceExpenseHelper` — não duplicar validações.
4. **Atomicidade (`IUnitOfWork.ExecuteInTransactionAsync`):** obrigatório em toda operação multi-etapa (parcelamentos, recorrências, pagamento/carry-over/estorno/antecipação de fatura, transferências, mutações vinculadas a faturas, cópia de orçamentos).
5. **Regra Anti-Dupla-Contagem (Competência vs. Caixa):**
   - **Caixa (`GetBalanceSummaryAsync` / `GetSaldoTotal`):** `InitialBalance` das carteiras + transações com `InvoiceId == null`, `Status != Cancelled` e `DataMovimentacao < inicioProximoMes`. No consolidado (`walletId == null`), `Transfer` é neutro; por carteira, soma na destino e subtrai na origem. Compras no cartão (`InvoiceId != null`) **não** reduzem caixa; pagamentos de fatura (`Nature == InvoiceSettlement`, `InvoiceId == null`) **reduzem** caixa.
   - **Competência (`GetValuesByMonth` / Orçamentos / 50-30-20):** contabiliza despesas pela competência/compra (incluindo cartão) e **exclui** `InvoiceSettlement`, `Transfer`, `BalanceAdjustment` e `Cancelled`, abatendo `Refund`.
6. **Autorização (`[ClaimsAuthorize]`):** claims `FIN:CTG_*` (categorias) e `FIN:TRN_*` (demais módulos financeiros); `GET /api/usuarios` exige apenas `[Authorize]`.

---

## 4. Governança de Manutenção da Documentação

> **Regra Obrigatória em PRs:** Toda alteração que adicione, remova ou modifique entidades, serviços, repositórios, índices, rotas HTTP, middlewares, HostedServices ou suítes de teste **deve atualizar o `CONTEXT.md` do(s) módulo(s) impactado(s)** no mesmo PR (ver checklist em `.github/pull_request_template.md`). Atualize este `CONTEXT.md` raiz apenas se mudar a estrutura de módulos, integrações ou invariantes globais.

---

## 5. Comandos Úteis

```powershell
dotnet tool restore
dotnet build fin-api.sln
dotnet test fin-api.sln --verbosity minimal
dotnet tool run dotnet-ef database update --project Src/Fin.Infra --startup-project Src/Fin.API
```

Consulte **[docs/flows.md](docs/flows.md)** (fluxos ponta a ponta), **[docs/git-workflow.md](docs/git-workflow.md)** (branches `branch -> preview -> main`) e **[docs/security-gate-guide.md](docs/security-gate-guide.md)** (pipeline de segurança).
