# CONTEXT.md — Tests (`Tests/Application.UnitTests`)

> **Módulo:** Suíte de Testes Automatizados (`Application.UnitTests`) | **Target:** `net10.0` | **Leitura AI-First**
> Voltar ao índice raiz: [../../CONTEXT.md](../../CONTEXT.md)

---

## 1. Propósito e Responsabilidade

`Tests/Application.UnitTests` é atualmente o **único projeto de testes compilável da solution** (`fin-api.sln`), reunindo **12 suítes (166 casos de teste executados: 148 `[Fact]` + 5 `[Theory]`)** que validam regras de domínio, serviços de aplicação, atomicidade de `UnitOfWork`, mapeamento EF Core, autenticação OIDC/JIT e regressões de segurança HTTP.

> **Nota Estrutural:** As pastas `Tests/API`, `Tests/Domain` e `Tests/Infra` existem vazias no repositório e na solution, reservadas para futura segregação da suíte.

---

## 2. Fronteiras e Regras de Dependência

- **Referências de Projeto (`Application.UnitTests.csproj`):** `Fin.API`, `Fin.Application`, `Fin.Infra` (e transitivamente `Fin.Domain`).
- **Pacotes NuGet:** `xunit` (`2.9.3`), `xunit.runner.visualstudio` (`3.1.4`), `Microsoft.NET.Test.Sdk` (`17.14.1`), `Moq` (`4.20.72`), `Microsoft.EntityFrameworkCore.Sqlite` (`10.0.15`) + `SQLitePCLRaw.lib.e_sqlite3`, `Microsoft.AspNetCore.TestHost` (`10.0.9`), `coverlet.collector` (`6.0.4`).
- **Configuração de Compilação:** `Nullable=enable`, `IsPackable=false`.

---

## 3. Mapa das 12 Suítes de Teste

| Arquivo | Casos (`Fact`/`Theory`) | Estratégia | Cobertura Real |
| :--- | :---: | :--- | :--- |
| `CategoriesServiceTest.cs` | 36 / 0 | `Moq` (Unit) | `CategoriaService`: CRUD, posse/permissões, ocultação/reativação de padrão, overrides atômicos de ícone/cor, `IMemoryCache` e erros de banco. |
| `TransacaoServiceTest.cs` | 40 / 5 (15) | `Moq` (Unit) | `TransactionService`: rateio de centavos, formatação de título, recorrência de receita (12m), validações CRUD, guarda de parcelas filhas, UTC e paginação. |
| `UserServiceTest.cs` | 9 / 0 | `Moq` (Unit) | `UsuarioService`: criação, busca por ID e `GarantirUsuarioAsync` (OIDC JIT upsert + fallback de nome). |
| `OidcAuthAndJitTests.cs` | 9 / 0 | `Moq` (Unit) | `UserJitProvisioningMiddleware` (cache, atualização de perfil, 503 em falha, bypass M2M), `AddOidcAuthConfig` (`at+jwt` + `RS256`) e `RequisitoClaimFilter`. |
| `SecurityRegressionTests.cs` | 9 / 0 | `TestHost` + `Moq` | Security headers (API `no-store`/CSP vs Swagger), CORS (origem/credenciais e bloqueio preflight), rate limiting (`429` + isenção `/health`), `ForwardedHeaders` anti-spoofing, regressões IDOR/mass-assignment. |
| `DbContextModelMappingTests.cs` | 6 / 0 | EF Core Npgsql `IModel` | Valida Fluent API do `ApiDbContext`: ausência de shadow `UsuarioId`, FKs/delete behaviors, `decimal(18,2)`, índices compostos/covering, chaves compostas e índices da Fase 4. |
| `UnitOfWorkTests.cs` | 5 / 0 | EF Core SQLite `:memory:` | Commit limpo, rollback automático via `INotificador` ou `DatabaseException`, reentrância de transação e upsert de chave composta. |
| `Phase0DomainAndServicesTests.cs` | 8 / 0 | EF Core SQLite `:memory:` | `BusinessDayCalculator`, saldo real vs. previsto, estornos e teto, `IdempotencyKey`, `RecurrenceService` (idempotência, histórico, projeção 5 anos), `InstallmentService`. |
| `Phase1CreditCardAndInvoiceTests.cs` | 10 / 0 | EF Core SQLite `:memory:` | `BillingCycle`, melhor dia de compra, alocação de parcelas, pagamento/parcial/carry-over/estorno/antecipação com desconto, anti-dupla-contagem, assinaturas e edição/cancelamento de pagamento. |
| `Phase2WalletsAndReservesTests.cs` | 8 / 0 | SQLite `:memory:` + `Moq` | Troca atômica de carteira padrão, transferências (neutras no consolidado), ajuste de saldo, reservas/caixinhas e saldo disponível, guardas de arquivamento, idempotência e exclusão em par. |
| `Phase3ReportsAndSnapshotsTests.cs` | 4 / 0 | EF Core SQLite `:memory:` | Patrimônio líquido e backfill de snapshots, previsão de fluxo de caixa (sem dupla contagem + risco negativo), saúde financeira, comparativo e calendário. |
| `Phase4PlanningBudgetsTests.cs` | 4 / 0 | EF Core SQLite `:memory:` | `CategoryBudget` (accrual, thresholds, cópia com `overwrite`), `AllocationRule` 50/30/20 (`Unclassified`, fallback sem poupança falsa) e isolamento de `UserCategoryAllocation`. |
| `EnglishContractsAndDeprecationTests.cs` | 7 / 0 | `Moq` + `DefaultHttpContext` | Fase 5 (Expand): `TransactionsController`, `UsersController`, `CategoriesController` (`FIN:CTG_EDITAR` + dual-field `colorId`/`corId`), `DeprecatedEndpointAttribute` (`Deprecation: true`, `Link` e log `Warning`). |

---

## 4. Invariantes, Contratos e Armadilhas Conhecidas (Gotchas)

1. **Dois Padrões de Teste Coexistem:** serviços legados (`Categories`, `Transacao`, `User`) usam `Moq`; fluxos completos das Fases 0–4 e `UnitOfWork` usam **EF Core SQLite `:memory:`** com conexão aberta durante o teste (mantém constraints reais e transações).
2. **Mapeamento Npgsql Sem Banco Real:** `DbContextModelMappingTests` constrói o `IModel` de design-time do Npgsql — sempre atualize esta suíte ao adicionar índices, FKs ou `decimal(18,2)` em `Fin.Infra`.
3. **Documentação Legada em `Tests/Application.UnitTests/docs/`:** Os 3 arquivos existentes (`categories-service-tests.md`, `transacao-service-tests.md`, `user-service-tests.md`) foram mantidos apenas como referência histórica e estão **desatualizados** em relação aos nomes e quantidades atuais de testes (além de conterem links locais antigos). Confie sempre no código das suítes e neste `CONTEXT.md`.
4. **Ausência de Testes de Controller E2E:** ainda não há suíte com `WebApplicationFactory<Program>` validando routing, model binding e envelope de todas as controllers ponta a ponta.

---

## 5. Anti-Patterns ("O que NÃO fazer nesta suíte")

- **Não** usar `UseInMemoryDatabase` do EF Core para fluxos transacionais (ele não suporta transações nem constraints relacionais) — use **SQLite `:memory:`** como nos testes `Phase0`–`Phase4` e `UnitOfWorkTests`.
- **Não** depender de PostgreSQL externo, relógio local variável ou variáveis de ambiente de máquina para testes unitários/integração.
- **Não** criar novos arquivos genéricos `Phase5*` — prefira nomear novas suítes pelo domínio ou serviço testado (ex.: `BudgetServiceTests.cs`).

---

## 6. Comandos de Execução e Pontos de Extensão

```powershell
# Rodar toda a suíte
dotnet test fin-api.sln --verbosity minimal

# Rodar uma suíte específica
dotnet test Tests/Application.UnitTests/Application.UnitTests.csproj --filter "FullyQualifiedName~Phase4PlanningBudgetsTests"

# Coletar cobertura de código
dotnet test fin-api.sln --collect:"XPlat Code Coverage"
```

- **Nova regra pura de domínio ou fluxo multi-serviço:** prefira teste com `SQLite :memory:` validando também `UnitOfWork` e constraints de banco.
- **Nova `IEntityTypeConfiguration<T>`:** adicione asserção em `DbContextModelMappingTests.cs`.
- **Nova regra de segurança/middleware:** adicione teste em `SecurityRegressionTests.cs` ou `OidcAuthAndJitTests.cs`.

---

## 7. Débitos Técnicos Mapeados

Itens específicos deste módulo registrados em [docs/issues/refactor-module-boundaries.md](../../docs/issues/refactor-module-boundaries.md):
- **P3:** Segregar testes entre `Tests/Domain`, `Tests/Infra`, `Tests/API` e `Tests/Application.UnitTests`; renomear suítes `Phase0`–`Phase4` por feature/domínio; padronizar idioma dos nomes de teste; adicionar testes de integração de controllers com `WebApplicationFactory<Program>` e aposentar/atualizar `Tests/Application.UnitTests/docs/`.
