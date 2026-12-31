# Fin-API 💰

Fin-API é uma API RESTful desenvolvida em **.NET 10** (`net10.0`) para gestão de finanças pessoais, cobrindo **Múltiplas Carteiras & Caixinhas (Reservas), Categorias customizáveis, Ledger de Transações, Recorrências & Assinaturas, Parcelamentos (`InstallmentPlan`), Cartões de Crédito & Motor de Faturas (`BillingCycle`), Snapshots Patrimoniais & Relatórios Analíticos, e Planejamento Ativo (Orçamentos + Regra 50/30/20)** sob **Regime Contábil Anti-Dupla-Contagem (Competência vs. Caixa)**.

---

## 🏗️ Ecossistema e Integrações

1. **🔐 Identix / Auth.Api (OIDC + JWT Bearer):**
   - Validação de tokens JWT (`at+jwt`, `RS256`) via **JWKS Discovery**.
   - **JIT Provisioning (`UserJitProvisioningMiddleware`):** na primeira requisição autenticada de um usuário humano, sincroniza o perfil local em `Usuarios` e provisiona automaticamente a `"Carteira Principal"` (`IsDefault = true`).
2. **💎 FinControl (`fin` — React 19 SPA):**
   - Frontend web que consome todos os módulos das Fases 0 a 4.
3. **🤖 SmartApi (Java + Spring AI):**
   - Assistente financeiro integrado via OpenFeign, com ganchos *AI-Ready* (`Idempotency-Key`, `EntryOrigin`, `/api/wallets/resolve`, `/api/cards/resolve`).

---

## 🚀 Tecnologias Utilizadas

- **.NET 10.0** + **ASP.NET Core Web API**
- **PostgreSQL** + **Entity Framework Core 10** (`Npgsql`)
- **JWT Bearer + JWKS Discovery** + Claims-Based Authorization (`[ClaimsAuthorize]`)
- **FluentValidation**, **AutoMapper**, **Serilog + Grafana Loki**, **Swagger / OpenAPI**
- **xUnit + Moq + EF Core SQLite + TestHost** (`Tests/Application.UnitTests`, 166 testes)

---

## 📚 Documentação Modular (AI-First & Onboarding)

A documentação técnica detalhada está distribuída por módulo para facilitar manutenção e consumo eficiente por agentes de IA:

- **Índice Roteador:** [CONTEXT.md](CONTEXT.md)
- **Fluxos e Diagramas End-to-End:** [docs/flows.md](docs/flows.md)
- **Backlog de Refatoração Arquitetural (Issue):** [docs/issues/refactor-module-boundaries.md](docs/issues/refactor-module-boundaries.md)
- **Módulos:**
  - [Src/Fin.Domain/CONTEXT.md](Src/Fin.Domain/CONTEXT.md) — Entidades, Value Object `BillingCycle`, Domain Services, Enums e Validations.
  - [Src/Fin.Application/CONTEXT.md](Src/Fin.Application/CONTEXT.md) — 14 Services, 5 Shared SOLID Services, DTOs, `IUnitOfWork` e Ports.
  - [Src/Fin.Infra/CONTEXT.md](Src/Fin.Infra/CONTEXT.md) — `ApiDbContext`, 20 `IEntityTypeConfiguration<T>`, índices únicos, `UnitOfWork`, 13 Repositórios e Migrations.
  - [Src/Fin.API/CONTEXT.md](Src/Fin.API/CONTEXT.md) — Pipeline HTTP, Auth/CORS/Security, 10 Controllers e 2 `HostedServices`.
  - [Tests/Application.UnitTests/CONTEXT.md](Tests/Application.UnitTests/CONTEXT.md) — Mapa das 12 suítes de teste e convenções.

---

## 🔌 Endpoints Principais

Todas as rotas protegidas exigem JWT válido e, salvo indicação contrária, claims financeiras (`FIN:CTG_*` ou `FIN:TRN_*`).

### 👤 Usuários (`/api/usuarios`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/` | Retorna o perfil do usuário autenticado. | `[Authorize]` |

### 🏷️ Categorias (`/api/categories`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/`, `/{id}`, `/icones`, `/cores` | Lista categorias (com overrides e filtro de ocultas), ícones e cores (cache 1h). | `FIN:CTG_LER` |
| `POST` | `/` | Cria categoria ou reativa categoria padrão oculta. | `FIN:CTG_CRIAR` |
| `PUT` | `/atualizar/{id}` | Atualiza categoria do usuário ou cria/atualiza override de ícone/cor/alocação em padrão. | `FIN:CTG_CRIAR` |
| `DELETE` | `/{id}` | Oculta categoria padrão ou exclui categoria do usuário (sem transações). | `FIN:CTG_EXCLUIR` |

### 💸 Transações e Saldos (`/api/transacoes`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/` | Listagem paginada (`page`, `pageSize`). | `FIN:TRN_LER` |
| `GET` | `/saldo`, `/saldo-resumo` | Saldo em caixa real e resumo real vs. previsto (exclui compras em fatura e `Transfer` no consolidado). | `FIN:TRN_LER` |
| `GET` | `/periodo`, `/saldo-mes`, `/{id}` | Consultas por período, comparativo mensal anti-dupla-contagem e detalhe. | `FIN:TRN_LER` |
| `POST` | `/novo` | Cria transação à vista, parcelada ou recorrente (carteira ou `creditCardId`; suporta `Idempotency-Key`). | `FIN:TRN_CRIAR` |
| `PATCH` | `/{id}/settle` | Efetiva (`Pending -> Settled`) e atualiza conclusão de `InstallmentPlan`. | `FIN:TRN_EDITAR` |
| `POST` | `/refund` | Registra estorno parcial/total em carteira ou na fatura do cartão (`Idempotency-Key`). | `FIN:TRN_CRIAR` |
| `PUT` / `DELETE` | `/{id}` | Edição (competência/recálculo de fatura) e exclusão segura (incluindo exclusão em par de transferências). | `FIN:TRN_EDITAR` / `EXCLUIR` |
| `GET` | `/health` | Health check da API. | `[AllowAnonymous]` |

### 👛 Carteiras e Caixinhas/Reservas (`/api/wallets`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/`, `/resolve?q=`, `/{id}` | Lista carteiras ativas com saldo real/previsto/disponível, reservas e busca normalizada. | `FIN:TRN_LER` |
| `POST` / `PUT` / `DELETE` | `/`, `/{id}`, `/{id}/set-default` | CRUD, troca atômica da carteira padrão e arquivamento com guardas. | `FIN:TRN_*` |
| `POST` | `/transfer`, `/{id}/adjust-balance` | Transferência idempotente entre carteiras e ajuste de saldo (`BalanceAdjustment`). | `FIN:TRN_CRIAR` / `EDITAR` |
| `POST` / `PUT` / `DELETE` | `/{id}/reserves`, `/{id}/reserves/{reserveId}` | CRUD de caixinhas/reservas lógicas dentro da carteira. | `FIN:TRN_*` |
| `POST` | `/{id}/reserves/{reserveId}/allocate`, `/redeem` | Aporte e resgate de valores em reservas respeitando saldo disponível. | `FIN:TRN_EDITAR` |

### 📆 Parcelamentos (`/api/installments`) & 🔁 Recorrências/Assinaturas (`/api/recurrences`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` / `POST` / `DELETE` | `/api/installments` | Listagem (`status`, `competence`), criação (Carteira ou Cartão) e exclusão com recálculo de faturas. | `FIN:TRN_*` |
| `GET` | `/api/recurrences`, `/projection`, `/subscriptions-summary` | Regras, projeção futura (até 5 anos) e painel consolidado de assinaturas (mensal/anualizado). | `FIN:TRN_LER` |
| `POST` / `PUT` / `PATCH` / `DELETE` | `/api/recurrences` | CRUD, reajuste com histórico (`/amount`), `/pause`, `/resume` e `/cancel`. | `FIN:TRN_*` |

### 💳 Cartões de Crédito (`/api/cards`) & 🧾 Faturas (`/api/invoices`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` / `POST` / `PUT` / `DELETE` | `/api/cards`, `/resolve`, `/{id}/invoices/timeline` | CRUD de cartões com limite comprometido/disponível, melhor dia de compra e timeline de faturas. | `FIN:TRN_*` |
| `GET` | `/api/invoices/{id}`, `/card/{cardId}/competence/{yyyy-MM}` | Detalhe da fatura com itens, breakdown por categoria, pagamentos e status efetivo. | `FIN:TRN_LER` |
| `POST` | `/api/invoices/{id}/pay`, `/carry-over`, `/refund`, `/anticipate` | Pagamento total/parcial (`InvoiceSettlement`), transporte de saldo, estorno e antecipação com desconto. | `FIN:TRN_EDITAR` / `CRIAR` |
| `PUT` / `DELETE` | `/api/invoices/{id}/payments/{paymentId}` | Edição e cancelamento de pagamento de fatura sincronizado com o ledger. | `FIN:TRN_EDITAR` / `EXCLUIR` |

### 📊 Relatórios e Snapshots (`/api/reports`) & 🎯 Planejamento Ativo (`/api/budgets`)
| Método | Rota | Descrição | Permissão |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/reports/net-worth`, `/cash-flow-forecast`, `/financial-health`, `/calendar`, `/comparative` | Patrimônio líquido, previsão de caixa (1–12m), saúde financeira, calendário e comparativo/DRE. | `FIN:TRN_LER` |
| `POST` | `/api/reports/snapshots/recalculate` | Recálculo manual de snapshot mensal (`MonthlySnapshot`). | `FIN:TRN_EDITAR` |
| `GET` / `POST` / `PUT` / `DELETE` | `/api/budgets`, `/{id}`, `/copy-previous` | Orçamentos mensais por categoria (`Accrual`, limiar `Warning`) e cópia do mês anterior. | `FIN:TRN_*` |
| `GET` / `PUT` | `/api/budgets/allocation-rule`, `/allocation-rule/summary` | Regra 50/30/20 customizável e resumo mensal por balde (`Essential`, `Want`, `Savings`, `Unclassified`). | `FIN:TRN_LER` / `EDITAR` |

---

## 🛠️ Como Executar

```powershell
dotnet tool restore
dotnet build fin-api.sln
dotnet test fin-api.sln --verbosity minimal
dotnet tool run dotnet-ef database update --project Src/Fin.Infra --startup-project Src/Fin.API
dotnet run --project Src/Fin.API/Fin.API.csproj
```

Consulte **[CONTEXT.md](CONTEXT.md)**, **[docs/flows.md](docs/flows.md)** e **[docs/git-workflow.md](docs/git-workflow.md)** para detalhes arquiteturais e fluxo de contribuição.
