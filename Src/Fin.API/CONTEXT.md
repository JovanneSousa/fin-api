# CONTEXT.md — Fin.API (`Src/Fin.API`)

> **Módulo:** Host HTTP, Composition Root, Segurança e Jobs (`Fin.API`) | **Target:** `net10.0` | **Leitura AI-First**
> Voltar ao índice raiz: [../../CONTEXT.md](../../CONTEXT.md)

---

## 1. Propósito e Responsabilidade

`Fin.API` é o **ponto de entrada HTTP (ASP.NET Core Web API)** e **Composition Root** da solução. Responsável por configurar DI, autenticação OIDC/JWT (JWKS Discovery), autorização por claims, headers de segurança, CORS, rate limiting, observabilidade (Serilog + Loki + Correlation ID), tratamento global de exceções, provisionamento JIT de usuários, agendamento de `HostedServices` e exposição das 10 Controllers REST.

---

## 2. Fronteiras e Regras de Dependência

- **Referências de Projeto Permitidas:** `Fin.Application` e `Fin.Infra` (exclusivamente para wiring de DI e `ApiDbContext` em `Configuration/`).
- **Regra de Ouro nas Controllers:** Controllers **nunca** injetam `ApiDbContext` ou `I*Repository` — delegam 100% para interfaces `I*Service` de `Fin.Application` (regra hoje respeitada pelas 10 controllers).
- **Pacotes NuGet Atuais (`Fin.API.csproj`):** `Microsoft.AspNetCore.Authentication.JwtBearer` (`10.0.9`), `Swashbuckle.AspNetCore` (`10.2.2`), `Serilog.*` + `Serilog.Sinks.Grafana.Loki`, `Microsoft.AspNetCore.OpenApi` (`10.0.5`, sem uso).

---

## 3. Mapa de Componentes e Lógicas Existentes

### 3.1 Ordem Exata do Pipeline HTTP (`Program.cs`)

1. `UseForwardedHeaders()` — resolve IP/esquema apenas de `TrustedProxies`/`TrustedNetworks` (`SecurityConfig.cs`).
2. `UseSecurityHeaders()` — `nosniff`, `DENY`, `no-referrer`, `Permissions-Policy`, remove `X-Powered-By`, aplica CSP estrito (exceto `/swagger`) e `Cache-Control: no-store` em `/api/*`.
3. `CorrelationIdMiddleware` (`Middlewares/LogContextMiddleware.cs`) — valida `X-Correlation-Id` (`^[a-zA-Z0-9._-]{1,64}$`), define `TraceIdentifier`, devolve header e injeta `TraceId` no Serilog.
4. `UseSerilogRequestLogging` — log estruturado com `TraceId`, `RequestHost`, `UserId` (5xx=Error, 4xx=Warning, `/swagger`=Debug).
5. `UseSwagger()` / `UseSwaggerUI()` — habilitado somente em `IsDevelopment()`.
6. `UseExceptionHandler()` -> `GlobalExceptionHandler` (`Handlers/GlobalExceptionHandler.cs`) — mapeia `ArgumentException` -> `400`, demais -> `500`, retornando `ApiResponse` JSON.
7. `UseRouting()` -> 8. `UseCors("Production")` -> 9. `UseAuthentication()` (OIDC JWT `at+jwt` + `RS256`, `ClockSkew=30s`).
10. `UserLogContextMiddleware` — injeta `UserId` autenticado no `LogContext`.
11. `UseRateLimiter()` — `SlidingWindow` (padrão 120 req/60s, 4 segmentos, `QueueLimit=0`) particionado por `user:{id}` ou `ip:{ip}`; ignora rotas terminadas em `/health`; retorna `429` JSON + `Retry-After`.
12. `UseAuthorization()`.
13. `UserJitProvisioningMiddleware` — ignora tokens M2M (sem `email`/`preferred_username`); cacheia fingerprint `name|email` no `IMemoryCache` (30m sliding / 6h absolute); em miss/mudança chama `IUsuarioService.GarantirUsuarioAsync`; retorna `503` JSON se falhar.
14. `MapControllers()`.

### 3.2 Configurações (`Configuration/`) e HostedServices (`Handlers/`)

| Componente | Responsabilidade |
| :--- | :--- |
| `ApiConfig.cs` | `AddControllers()` + `InvalidModelStateResponseFactory` padronizado (`400` com `{ Success = false, Errors = [...] }`). |
| `AuthConfig.cs` | Validação OIDC via `Auth:Authority` (obrigatório) e `Auth:Audience` (default `"FIN"`), `RequireHttpsMetadata = !IsDevelopment()`, `MapInboundClaims = false`, `OnChallenge` (401) e `OnForbidden` (403) em JSON. |
| `CorsConfig.cs` | Policy `"Production"` lendo origens de `MEU_APP`, com `AllowCredentials()` e `WithExposedHeaders("X-Correlation-Id")`. |
| `DbContextConfig.cs` / `DiConfig.cs` | Registra `ApiDbContext` (Npgsql `DefaultConnection`), `IMemoryCache`, `IUser -> AspNetUser`, `INotificador`, `IUnitOfWork`, 11 repositórios, 18 serviços e 2 `HostedServices`. |
| `SecurityConfig.cs` | Kestrel (`AddServerHeader = false`, `MaxRequestBodySize = 1MB`), `ForwardedHeaders`, Security Headers e Rate Limiter global. |
| `SerilogConfig.cs` / `Swagger/` | Console + Grafana Loki (`Loki:Url` obrigatório fora de Dev); Swagger v1 + XML docs + `AuthResponsesOperationFilter`. |
| `RecurrenceGenerationHostedService.cs` | Delay inicial 15s, ciclo a cada **6h**; cria escopo DI e chama `IRecurrenceService.GenerateDueTransactionsAsync`. |
| `MonthlySnapshotHostedService.cs` | Delay inicial 30s, ciclo a cada **12h**; cria escopo DI e chama `IMonthlySnapshotService.ConsolidateAllUsersAsync`. |

### 3.3 Mapa de Controllers e Autorização (`Controllers/`)

Todas herdam de `MainController` (`CustomResponse<T>` -> `200` ou `400`) e exigem `[Authorize]`. `ClaimsAuthorizeAttribute` (`Extensions/ClaimsAuthorizeAttribute.cs`) valida claim `type = "permission"`.

| Controller | Rota Base | Principais Ações | Claims |
| :--- | :--- | :--- | :--- |
| `UsersController` | `api/users` | `GET me` (perfil do usuário em inglês) | Apenas `[Authorize]` |
| `UsuarioController` *(legado)* | `api/usuarios` | `GET ""` (`[DeprecatedEndpoint("/api/users/me")]`) | Apenas `[Authorize]` |
| `CategoriesController` | `api/categories` | `GET ""`, `{id}`, `icons`, `colors` (+ `icones`, `cores` deprecados); `POST ""`; `PUT {id}` (`FIN:CTG_EDITAR`) + `PUT atualizar/{id}` (deprecado, `FIN:CTG_CRIAR`); `DELETE {id}` | `FIN:CTG_LER`, `CRIAR`, `EDITAR`, `EXCLUIR` |
| `TransactionsController` | `api/transactions` | `GET ""`, `balance`, `balance-summary`, `period`, `monthly-summary`, `{id}`; `POST ""`, `refund`; `PATCH {id}/settle`; `PUT {id}`; `DELETE {id}` | `FIN:TRN_LER`, `CRIAR`, `EDITAR`, `EXCLUIR` |
| `TransacoesController` *(legado)* | `api/transacoes` | Todas as ações legadas marcadas com `[DeprecatedEndpoint]` (incluindo `health` -> `/health`) | `FIN:TRN_LER`, `CRIAR`, `EDITAR`, `EXCLUIR` |
| `WalletsController` | `api/wallets` | CRUD, `resolve`, `{id}/set-default`, `transfer`, `{id}/adjust-balance`, CRUD + `allocate`/`redeem` em `{id}/reserves` | `FIN:TRN_*` |
| `InstallmentsController` | `api/installments` | `GET ""`, `POST ""`, `DELETE {id}` | `FIN:TRN_*` |
| `RecurrencesController` | `api/recurrences` | CRUD, `subscriptions-summary`, `projection`, `PATCH {id}/amount`, `pause`, `resume`, `cancel` | `FIN:TRN_*` |
| `CreditCardsController` | `api/cards` | CRUD, `resolve`, `{id}/invoices/timeline` | `FIN:TRN_*` |
| `InvoicesController` | `api/invoices` | `GET {id}`, `card/{cardId}/competence/{competence}`; `POST pay`, `carry-over`, `refund`, `anticipate`; `PUT`/`DELETE` em `{id}/payments/{paymentId}` | `FIN:TRN_*` |
| `ReportsController` | `api/reports` | `GET net-worth`, `cash-flow-forecast`, `financial-health`, `calendar`, `comparative`; `POST snapshots/recalculate` | `FIN:TRN_LER`, `EDITAR` |
| `BudgetsController` | `api/budgets` | CRUD, `POST copy-previous`, `GET`/`PUT allocation-rule`, `GET allocation-rule/summary` | `FIN:TRN_*` |

---

## 4. Invariantes, Contratos e Armadilhas Conhecidas (Gotchas)

1. **Expand & Contract (Fase 5):** `TransactionsController`, `UsersController`, `CategoriesController` (`icons`, `colors`, `PUT {id}`) e `GET /health` são os contratos canônicos em inglês. Rotas legadas permanecem ativas com `[DeprecatedEndpoint]` (`Deprecation: true`, `Link` e log `Warning` estruturado no Serilog/Loki) até o *Contract* (ver `docs/smart-api-migration-checklist.md`).
2. **CORS (`CorsConfig.cs`):** libera `Idempotency-Key` em `WithHeaders` e expõe `X-Correlation-Id`, `Deprecation` e `Link` em `WithExposedHeaders`.
3. **Envelope Único em `MainController`:** `CustomResponse<T>` retorna exclusivamente `200 OK` ou `400 BadRequest` (nunca `201`/`204`/`404`, mesmo onde `[ProducesResponseType(404)]` está declarado).
4. **HostedServices sem Lock Distribuído:** rodar mais de uma réplica da API disparará `RecurrenceGenerationHostedService` e `MonthlySnapshotHostedService` simultaneamente (atualmente mitigado apenas pelos índices únicos de banco).
5. **Namespace Duplo:** mistura `Fin.Api.*` e `Fin.API.*` entre pastas (`Program.cs` importa ambos).

---

## 5. Anti-Patterns ("O que NÃO pertence a este módulo")

- **Não** injetar `ApiDbContext` ou repositórios em Controllers ou HostedServices — sempre delegar a `I*Service`.
- **Não** colocar regras de negócio, cálculos financeiros ou controle transacional nas Controllers.
- **Não** adicionar novos endpoints com verbos em PT-BR na URI (`novo`, `atualizar`) nem novos endpoints de infraestrutura dentro de controllers de domínio (como `/api/transacoes/health`).
- **Não** esquecer de propagar `CancellationToken` em novas actions.

---

## 6. Pontos de Extensão

- **Nova Controller / Endpoint:** herde de `MainController`, aplique `[Authorize]` + `[ClaimsAuthorize("permission", "...")]`, propague `CancellationToken`, delegue para `I*Service` e retorne `CustomResponse(...)`.
- **Novo Serviço ou Repositório no DI:** registre em `Configuration/DiConfig.cs` com escopo `AddScoped`.
- **Novo Middleware:** posicione na ordem correta em `Program.cs` (ex.: qualquer middleware que leia `User` precisa vir após `UseAuthentication()`).

---

## 7. Débitos Técnicos Mapeados

Itens específicos deste módulo registrados em [docs/issues/refactor-module-boundaries.md](../../docs/issues/refactor-module-boundaries.md):
- **P0:** Liberar `Idempotency-Key` no `CorsConfig.cs`; corrigir permissão `FIN:CTG_EDITAR` em `CategoriesController`.
- **P1:** Extrair `/api/transacoes/health` para ASP.NET Core Health Checks em `/health`.
- **P2:** Corrigir `GlobalExceptionHandler` (`application/problem+json` vs `ApiResponse` e log 500 duplicado), limpar código morto em `MainController` e padronizar status codes HTTP.
- **P3:** Unificar namespace `Fin.API`, habilitar `<Nullable>enable</Nullable>`, propagar `CancellationToken` nas 3 controllers legadas e adicionar lock distribuído nos HostedServices.
