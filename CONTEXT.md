# CONTEXT.md — Fin-API (.NET 10)

> **Propósito:** Fonte única de verdade (AI-First) para agentes de IA e desenvolvedores entenderem rapidamente a arquitetura, padrões de código, fluxos existentes, armadilhas conhecidas, diferenças entre branches e regras de contribuição da **Fin-API**.

---

## 1. Visão Geral do Projeto

API RESTful de gestão de finanças pessoais em **.NET 10** (`net10.0`), responsável por gerenciar usuários financeiros, categorias (padrão e personalizadas), ícones, cores, transações (únicas, recorrentes de receita e parceladas de despesa), saldos e agregações mensais.

### Integrações no Ecossistema
- **`Auth.Api` (.NET 10):** Serviço central de Identidade (IdP). Emite tokens JWT assinados assimetricamente validados pela `Fin-API` via **JWKS Discovery** (`/jwks`) e publica eventos de registro de usuário.
- **`RabbitMQ` (`Jovane.MessageBus` v1.0.7):** Comunicação assíncrona via padrão **Request/Response** (`UsuarioRegistradoIntegrationEvent` -> `ResponseMessage`) consumida pelo background worker `RegistroUsuarioIntegrationHandler`.
- **`FinControl` (`fin` - React 19 SPA):** Frontend web que consome os endpoints de transações, categorias e perfil do usuário.
- **`SmartApi` (Java 25 + Spring Boot 4 + Spring AI):** Assistente financeiro via voz/texto e Bot do Telegram que consome `GET /api/categories` e `POST /api/transacoes/novo` via OpenFeign.

---

## 2. Estrutura da Solution (`fin-api.sln`)

> **Atenção ao estado das branches (`main` vs `preview-prod`):**
> A branch `main` contém a evolução mais recente da arquitetura limpa/DDD (com `Tests/Application.UnitTests`, `TransactionRequest` em inglês, `Jovanne.Jwks.Client`, `GlobalExceptionHandler` e inversão de dependência completa onde `Fin.Application` referencia apenas `Fin.Domain`). Já a branch `preview-prod` contém um snapshot anterior de deploy onde `DTOs`, `INotificador` e interfaces de repositórios ainda residiam em `Fin.Infra`. **Sempre verifique em qual branch você está trabalhando (`git branch --show-current`) antes de editar namespaces.**

| Projeto | Responsabilidade | Observações |
| :--- | :--- | :--- |
| `Src/Fin.API` | Entry point (`Program.cs`), Controllers (`MainController`, `TransacoesController`, `CategoriesController`, `UsuarioController`), `LogContextMiddleware`, DI (`IMemoryCache`, `IUnitOfWork`), CORS, Auth/JWKS, Swagger, Serilog + Grafana Loki e `GlobalExceptionHandler` | `net10.0`. Valida configurações obrigatórias no startup (`DefaultConnection`, `MEU_APP`, `JwtSettings:AutenticacaoJwksUrl`). `EnableSensitiveDataLogging` ativo apenas em `Development`. |
| `Src/Fin.Application` | Regras de negócio (`TransactionService`, `CategoriaService`, `UsuarioService`), Background Consumer (`RegistroUsuarioIntegrationHandler`), AutoMapper Profiles, DTOs (`PagedResultDTO`), `IUnitOfWork` e Contratos | Herda de `BaseService` com Notification Pattern (`INotificador`), logs estruturados (`ILogger<T>`) e tratamento de `DatabaseException`. |
| `Src/Fin.Domain` | Entidades (`Transacao` com rateio determinístico de centavos, `Categoria`, `Usuario`, `Icon`, `Cor`, `UserHiddenCategory`, `IconeCategoriaUsuario`, `CorCategoriaUsuario`), Enums (`TransacaoType`, `RecorrenciaType`), Validations (`UsuarioValidation`, `TransacaoValidation`) e `DatabaseException` | Sem dependências de infraestrutura. |
| `Src/Fin.Infra` | `ApiDbContext` (EF Core 10 + PostgreSQL/Npgsql), `ApiDbContextFactory` (com User Secrets), 8 `IEntityTypeConfiguration<T>`, `UnitOfWork`, Repositórios (`AsNoTracking`/`AsSplitQuery`), `Notificador` e Migrations | Repositórios herdam de `BaseRepository`. Índices compostos (`IX_Transactions_UserId_DataMovimentacao` com `INCLUDE ("Type", "Valor")`, `IX_Transactions_UserId_CategoriaId`, `IX_Categories_UserId_IsDefault`). |
| `Tests/Application.UnitTests` | Testes unitários e relacionais (`xUnit` + `Moq` + `EF Core SQLite`) cobrindo `TransactionService`, `CategoriaService`, `UsuarioService`, `UnitOfWork` e `DbContextModelMappingTests` | 107 testes automatizados validando regras financeiras, rollback transacional, cache, paginação e mapeamento EF Core. |

---

## 3. Padrões Arquiteturais Implementados (A Serem Seguidos)

Ao criar ou alterar funcionalidades na `Fin-API`, siga rigorosamente os padrões já estabelecidos:

1. **Envelope HTTP Padronizado (`MainController.CustomResponse`):**
   - Todas as controllers herdam de `MainController` e retornam `CustomResponse(result)`.
   - **Sucesso (`200 OK`):** `ResponseSuccessDTO<T>` -> `{ "success": true, "data": <payload> }`.
   - **Erro de Negócio / Validação (`400 Bad Request`):** `ResponseErrorDTO` -> `{ "success": false, "errors": ["mensagem 1", ...] }`.
2. **Notification Pattern (`INotificador` + `BaseService`):**
   - **Nunca** lance exceções para controle de fluxo de negócio nas camadas de `Application`.
   - Registre erros via `_notificador.Handle(...)` (ou `RetornaErroProcessamento<T>("mensagem")` em `BaseService`) e retorne `null` / `default` / `false`.
   - A `MainController` verifica `OperacaoValida()` (`!_notificador.TemNotificacao()`) automaticamente para decidir entre `200 OK` e `400 Bad Request`.
3. **Resiliência de Dados (`BaseRepository.ExecuteAsync` -> `DatabaseException` -> `BaseService.ExecuteAsync`):**
   - Todo método de repositório em `Fin.Infra` deve envolver consultas/comandos do EF Core em `await ExecuteAsync(async () => ...)`.
   - `BaseRepository` captura `PostgresException`, `NpgsqlException`, `DbUpdateException` e `Exception`, relançando como `DatabaseException`.
   - Na camada de serviço, `BaseService.ExecuteAsync` captura `DatabaseException`, notifica `"Erro no banco: {ex.Message}"` no `INotificador` e evita que exceções cruas vazem sem envelope padronizado.
4. **Identidade Contextual e Isolamento Multi-Tenant por Usuário (`IUser`):**
   - O ID do usuário autenticado vem sempre do token JWT (`ClaimTypes.NameIdentifier` / `sub`) injetado via `IUser` (`UsuarioId` na `MainController`).
   - **Nunca** confie em `UserId` vindo do body da requisição para autorizar leitura, edição ou exclusão; valide sempre `entidade.UserId == userId`.
5. **Autorização Baseada em Claims (`[ClaimsAuthorize]`):**
   - Endpoints protegidos validam claims do tipo `"permission"` com valores granulares do sistema `FIN`:
     - Categorias: `FIN:CTG_LER`, `FIN:CTG_CRIAR`, `FIN:CTG_EXCLUIR`
     - Transações e Usuário: `FIN:TRN_LER`, `FIN:TRN_CRIAR`, `FIN:TRN_EDITAR`, `FIN:TRN_EXCLUIR`
6. **Categorias Padrão (`IsDefault`) vs Personalizadas por Usuário:**
   - Categorias globais (`IsDefault = true`) não são deletadas nem alteradas diretamente na tabela `Categories`.
   - Quando um usuário "deleta" uma categoria padrão, cria-se um registro em `UserHiddenCategories`. Se ele criar uma categoria com o mesmo nome de uma padrão oculta, o registro em `UserHiddenCategories` é removido (`ShowHiddenCategory`).
   - Quando um usuário altera ícone ou cor de uma categoria padrão, executa-se um **Upsert atômico** (`IUnitOfWork`) em `IconeCategoriaUsuarios` / `CorCategoriaUsuarios` (PK `(UserId, CategoriaId)`), removendo o override caso volte ao ícone/cor padrão original. A entidade `Categoria` resolve `[NotMapped] Icone`/`Cor` e `CategoriaDTO.ToDto` expõe `IsDefault` e os IDs efetivos.
7. **Atomicidade Transacional (`IUnitOfWork` / `UnitOfWork`):**
   - Operações multi-etapa (criação/atualização/exclusão de transações recorrentes e parceladas; overrides de ícone/cor em categorias padrão) rodam em `_unitOfWork.ExecuteInTransactionAsync(...)` sobre a `IExecutionStrategy` do Npgsql, com `RollbackAsync()` e `ChangeTracker.Clear()` automáticos se houver notificação em `INotificador` ou `DatabaseException`.
8. **Observabilidade Estruturada (`Serilog` + `Grafana Loki` + `LogContextMiddleware`):**
   - Requests HTTP são correlacionados com `TraceId` e `UserId` via `LogContextMiddleware`, enviados ao Grafana Loki com label `env` normalizada (`prd`, `hml`, `dev`), e exceções não tratadas são padronizadas em `GlobalExceptionHandler`.

---

## 4. Arquivos Essenciais para Leitura (Antes de Alterar Código)

1. **Bootstrap & Configurações:**
   - `Src/Fin.API/Program.cs` — Pipeline HTTP, JWKS, RabbitMQ (`AddRabbitConfiguration`), AutoMapper e CORS.
   - `Src/Fin.API/Configuration/DiConfig.cs`, `DbContextConfig.cs`, `CorsConfig.cs`, `IdentityConfig.cs` (ou `ApiConfig.cs` na `main`).
2. **Controllers:**
   - `Src/Fin.API/Controllers/MainController.cs` — Envelope `CustomResponse` e resolução de `UsuarioId`.
   - `Src/Fin.API/Controllers/TransacoesController.cs` — Endpoints `/api/transacoes`.
   - `Src/Fin.API/Controllers/CategoriesController.cs` — Endpoints `/api/categories`.
   - `Src/Fin.API/Controllers/UsuarioController.cs` — Endpoint `/api/usuarios`.
3. **Serviços & Mensageria:**
   - `Src/Fin.Application/Services/TransacaoService.cs` — Regras de saldo, período, recorrência mensal de receita (12 meses) e parcelamento de despesa (`1/N .. N/N`).
   - `Src/Fin.Application/Services/CategoriaService.cs` — CRUD de categorias, ocultação de categorias padrão e personalização de ícones/cores.
   - `Src/Fin.Application/Services/RegistroUsuarioIntegrationHandler.cs` — Consumer RabbitMQ para `UsuarioRegistradoIntegrationEvent`.
4. **Persistência:**
   - `Src/Fin.Infra/Data/ApiDbContext.cs` — Mapeamento Fluent API e relacionamentos.
   - `Src/Fin.Infra/Repositories/TransacaoRepository.cs`, `CategoriaRepository.cs`, `UsuarioRepository.cs`.

---

## 5. Mapa Resumido dos Fluxos Existentes

> Detalhamento completo com diagramas e regras de negócio em **[docs/flows.md](docs/flows.md)**.

- **Sincronização de Registro de Usuário (RabbitMQ):** `RegistroUsuarioIntegrationHandler` escuta `UsuarioRegistradoIntegrationEvent` enviado pela `Auth.Api`, valida `Usuario` via `UsuarioValidation` e persiste em `Usuarios`, respondendo `ResponseMessage` com `ValidationResult`.
- **Consulta de Perfil (`GET /api/usuarios`):** Retorna `UsuarioDTO` do `UsuarioId` extraído do JWT.
- **Gestão de Categorias (`/api/categories`):** Listagem (`AsNoTracking` + `AsSplitQuery`, filtrando `UserHiddenCategories`), busca por ID (`AsNoTracking`), listagem de ícones (`/icones`) e cores (`/cores`) com `IMemoryCache` (TTL 1h), criação (com reativação automática de categoria padrão oculta e reload de `Icone`/`Cor`), atualização (isolamento multi-tenant, bloqueio de troca de `Type` com transações associadas, unicidade na renomeação, Upsert atômico de overrides para categorias padrão e reload de `Icone`/`Cor`/`IsDefault`) e exclusão (bloqueada se houver transações vinculadas; soft-hide para `IsDefault` e hard-delete para categorias do usuário).
- **Gestão de Transações (`/api/transacoes`):**
  - `GET /`: Listagem paginada (`PagedResultDTO<TransacaoDTO>`, padrão `page=1, pageSize=50`, máx. `200`), protegida por `FIN:TRN_LER`, com `AsNoTracking`, `AsSplitQuery` e hidratação completa de categoria/ícone/cor.
  - `GET /saldo`: Soma receitas (`+Valor`) e subtrai despesas (`-Valor`) até o início do próximo mês em UTC (otimizada por Covering Index `INCLUDE ("Type", "Valor")`).
  - `GET /periodo` e `GET /saldo-mes`: Filtro por `startDate` e `endDate` (obrigatórios, `start <= end`, limites UTC determinísticos via `DateTime.SpecifyKind(..., Utc)`).
  - `POST /novo`: Valida entrada (`TransacaoValidation`: `Valor > 0`, `Titulo`, `Parcelas` `2..120`), valida existência/posse/tipo da `CategoriaId` e executa atomicamente via `IUnitOfWork`. Recorrências de receita geram 12 lançamentos totais (base + 11 meses); parcelamentos de despesa aplicam rateio determinístico de centavos (1ª parcela absorve o resto exato) sem duplicar sufixos `(1/N)`.
  - `PUT /{id}` e `DELETE /{id}`: Atômicos via `IUnitOfWork`, atualizam `UpdatedAt`, protegem transações filhas (`ParentTransactionId != null`) contra geração de "netas" ou exclusão indevida de parcelas de despesa, e recompõem o valor exato na conversão para transação única.

---

## 6. Pontos de Atenção e Armadilhas Conhecidas

- **Divergência entre `main`/`preview` e `preview-prod` no contrato de `POST /api/transacoes/novo`:**
  - Nas branches `main`/`preview` (esperado pelo frontend `fin` e pela `smartApi`), o endpoint `POST /api/transacoes/novo` recebe `TransactionRequest` com propriedades em inglês (`type`, `description`, `amount`, `categoryId`, `transactionDate`, `isRecurring`, `parcelas`).
  - Na `preview-prod` antiga, a action recebia diretamente a entidade `Transacao` (propriedades em português).
- **Hard-fail no Startup:**
  - A aplicação lança `InvalidOperationException` ao iniciar caso não encontre:
    - `ConnectionStrings:DefaultConnection`
    - `MEU_APP` (array/seção com origens permitidas no CORS)
    - `JwtSettings:AutenticacaoJwksUrl`
    - Configuração do RabbitMQ exigida por `AddRabbitConfiguration`.
  - Para comandos EF Core CLI (`migrations` / `database update`), a `ApiDbContextFactory` contorna o startup da API e lê `appsettings.json`, `appsettings.{ENV}.json`, **User Secrets (`c0851c9e-7aa5-45de-86bb-f9d2876d85bf`)** e variáveis de ambiente.

---

## 7. Comandos Úteis

```powershell
# Restaurar ferramentas locais (dotnet-ef 10.0.9) e compilar a solution
dotnet tool restore
dotnet restore fin-api.sln
dotnet build fin-api.sln

# Executar a API (Swagger em /swagger no ambiente Development - porta padrão HTTP 5290 / HTTPS 7176)
dotnet run --project Src/Fin.API/Fin.API.csproj

# Executar testes unitários e de modelo/UnitOfWork
dotnet test fin-api.sln

# Aplicar migrations do EF Core no PostgreSQL (lê User Secrets automaticamente)
dotnet tool run dotnet-ef database update --project Src/Fin.Infra --startup-project Src/Fin.API

# Build da imagem Docker (porta 8080)
docker build -f Dockerfile -t fin-api .
```

---

## 8. Fluxo Git, Branches, Commits e PRs

Este repositório segue a padronização de branches intermediárias, Conventional Commits e Pull Requests estruturados do ecossistema. Consulte o guia completo em **[docs/git-workflow.md](docs/git-workflow.md)** e o template de PR em **[.github/pull_request_template.md](.github/pull_request_template.md)**.
