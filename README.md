# Fin-API 💰

Fin-API é uma API RESTful desenvolvida em **.NET 10** (`net10.0`) para gestão de finanças pessoais, com suporte completo a **Múltiplas Carteiras (base), Tags, Recorrências & Assinaturas, Parcelamentos (`InstallmentPlan`), Cartões de Crédito, Motor de Faturas (`BillingCycle`) e Regime Contábil Anti-Dupla-Contagem (Competência vs. Caixa)**.

---

## 🏗️ Ecossistema e Integrações

1. **🔐 Identix / Auth.Api (OIDC + JWT Bearer):**
   - Emite tokens JWT assinados assimetricamente validados via **JWKS Discovery**.
   - **JIT Provisioning (`UserJitProvisioningMiddleware`):** na primeira requisição autenticada de um usuário, a `Fin-API` sincroniza automaticamente o perfil local em `Usuarios` e provisiona a `"Carteira Principal"` (`IsDefault = true`).
2. **💎 FinControl (`fin` — React 19 SPA):**
   - Frontend web que consome os módulos de transações, categorias, carteiras, tags, recorrências/assinaturas, parcelamentos, cartões e faturas.
3. **🤖 SmartApi (Java + Spring AI):**
   - Assistente financeiro integrado via OpenFeign, preparado com ganchos *AI-Ready* (`Idempotency-Key`, `EntryOrigin`, `/api/wallets/resolve`, `/api/cards/resolve`, `/api/tags?q=...`).

---

## 🚀 Tecnologias Utilizadas

- **.NET 10.0** + **ASP.NET Core Web API**
- **PostgreSQL** + **Entity Framework Core 10** (`Npgsql`)
- **JWT Bearer + JWKS Discovery** (`Jovanne.Jwks.Client`) + Claims-Based Authorization (`[ClaimsAuthorize]`)
- **FluentValidation**, **AutoMapper**, **Serilog + Grafana Loki**, **Swagger / OpenAPI**
- **xUnit + Moq + EF Core SQLite** (`Tests/Application.UnitTests`)

---

## 🏗️ Arquitetura e Padrões SOLID

- **`Fin.Domain`**: Entidades ricas (`Transacao`, `Categoria`, `Usuario`, `Wallet`, `Tag`, `InstallmentPlan`, `RecurrenceRule`, `CreditCard`, `Invoice`, `InvoicePayment`), Value Object `BillingCycle`, Enums (`TransactionNature`, `TransactionStatus`, `EntryOrigin`, `InvoiceStatus`, `CardBrand`, `WalletType`, `RecurrenceFrequency`) e Validations.
- **`Fin.Application`**: Serviços de domínio/aplicação herdados de `BaseService` com Notification Pattern (`INotificador`), `IUnitOfWork` e serviços transversais SOLID em `Services/Shared/` (`ICategoryValidator`, `IWalletResolver`, `IInvoiceAllocationService`).
- **`Fin.Infra`**: `ApiDbContext`, `IEntityTypeConfiguration<T>`, `UnitOfWork` transacional com rollback automático, Repositórios (`AsNoTracking`/`AsSplitQuery`) e Migrations com backfills idempotentes.
- **`Fin.API`**: Controllers enxutas herdando de `MainController` (`CustomResponse`), `UserJitProvisioningMiddleware`, `LogContextMiddleware`, `GlobalExceptionHandler` e `RecurrenceGenerationHostedService`.

---

## 🔌 Endpoints Principais

Todas as rotas protegidas reutilizam as claims financeiras (`FIN:CTG_*` e `FIN:TRN_*`).

### 👤 Usuários (`/api/usuarios`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/` | Retorna o perfil do usuário autenticado. | `FIN:TRN_LER` |

### 🏷️ Categorias (`/api/categories`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/`, `/{id}`, `/icones`, `/cores` | Lista categorias (com overrides e filtro de ocultas), ícones e cores (cache 1h). | `FIN:CTG_LER` |
| `POST` | `/` | Cria categoria ou reativa categoria padrão oculta. | `FIN:CTG_CRIAR` |
| `PUT` | `/atualizar/{id}` | Atualiza categoria do usuário ou cria/atualiza override de ícone/cor em padrão. | `FIN:CTG_CRIAR` |
| `DELETE` | `/{id}` | Oculta categoria padrão ou exclui categoria do usuário (sem transações). | `FIN:CTG_EXCLUIR` |

### 💸 Transações e Saldos (`/api/transacoes`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/` | Listagem paginada (`page`, `pageSize`). | `FIN:TRN_LER` |
| `GET` | `/saldo`, `/saldo-resumo` | Saldo em caixa real e resumo real vs. previsto (exclui compras em fatura e `Transfer`). | `FIN:TRN_LER` |
| `GET` | `/periodo`, `/saldo-mes`, `/{id}` | Consultas por período, comparativo mensal anti-dupla-contagem e detalhe. | `FIN:TRN_LER` |
| `POST` | `/novo` | Cria transação à vista, parcelada ou recorrente (carteira ou `creditCardId`; suporta `Idempotency-Key`). | `FIN:TRN_CRIAR` |
| `PATCH` | `/{id}/settle` | Efetiva (`Pending -> Settled`) e atualiza conclusão de `InstallmentPlan`. | `FIN:TRN_EDITAR` |
| `POST` | `/refund` | Registra estorno parcial/total em carteira ou na fatura do cartão (`Idempotency-Key`). | `FIN:TRN_CRIAR` |
| `PUT` / `DELETE` | `/{id}` | Edição (com tags/competência/recálculo de fatura) e exclusão segura. | `FIN:TRN_EDITAR` / `EXCLUIR` |

### 👛 Carteiras (`/api/wallets`) & 🔖 Tags (`/api/tags`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/wallets`, `/api/wallets/resolve?q=` | Lista carteiras ativas com saldo real/previsto e busca case/accent-insensitive. | `FIN:TRN_LER` |
| `GET` / `POST` / `PUT` / `DELETE` | `/api/tags`, `/api/tags/{id}` | CRUD completo de tags com busca normalizada `?q=`. | `FIN:TRN_*` |

### 📆 Parcelamentos (`/api/installments`) & 🔁 Recorrências/Assinaturas (`/api/recurrences`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` / `POST` / `DELETE` | `/api/installments` | Listagem (`status`, `competence`), criação (Carteira ou Cartão) e exclusão com recálculo de faturas. | `FIN:TRN_*` |
| `GET` | `/api/recurrences`, `/projection`, `/subscriptions-summary` | Regras, projeção futura e painel consolidado de assinaturas (mensal/anualizado). | `FIN:TRN_LER` |
| `POST` / `PUT` / `PATCH` / `DELETE` | `/api/recurrences` | CRUD, reajuste com histórico (`/amount`), `/pause`, `/resume` e `/cancel`. | `FIN:TRN_*` |

### 💳 Cartões de Crédito (`/api/cards`) & 🧾 Faturas (`/api/invoices`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` / `POST` / `PUT` / `DELETE` | `/api/cards`, `/resolve`, `/{id}/invoices/timeline` | CRUD de cartões com limite comprometido/disponível, melhor dia de compra e timeline de faturas. | `FIN:TRN_*` |
| `GET` | `/api/invoices/{id}`, `/card/{cardId}/competence/{yyyy-MM}` | Detalhe da fatura com itens, breakdown por categoria, pagamentos e status efetivo. | `FIN:TRN_LER` |
| `POST` | `/api/invoices/{id}/pay`, `/carry-over`, `/refund`, `/anticipate` | Pagamento total/parcial (`InvoiceSettlement`), transporte de saldo, estorno e antecipação com desconto. | `FIN:TRN_EDITAR` / `CRIAR` |

---

## 🛠️ Como Executar

```powershell
dotnet tool restore
dotnet build
dotnet test --verbosity minimal
dotnet tool run dotnet-ef database update --project Src/Fin.Infra --startup-project Src/Fin.API
dotnet run --project Src/Fin.API/Fin.API.csproj
```

Consulte **[CONTEXT.md](CONTEXT.md)** e **[docs/flows.md](docs/flows.md)** para arquitetura detalhada e diagramas de fluxo.
