# Checklist de Migração da `SmartApi` — Fase 5 (Expand & Contract)

Este documento guia a atualização da **`SmartApi`** (Java + Spring AI) para os contratos 100% em inglês da `fin-api`, pré-requisito para executar a etapa **Contract** da Issue #16 (remoção das rotas legadas e *drop* das colunas `IsRecurring` e `ParentTransactionId`).

---

## 1. Mapa de Rotas (Legado → Canônico EN)

| Operação | Rota Legada (Deprecada) | Rota Canônica EN | Observações |
| :--- | :--- | :--- | :--- |
| Health Check | `GET /api/transacoes/health` | `GET /health` | Anônimo, fora de controller de domínio |
| Perfil do Usuário | `GET /api/usuarios` | `GET /api/users/me` | Campo `nome` → `name` |
| Listar Categorias | `GET /api/categories` | `GET /api/categories` | Usar `icon`, `colorId`, `color` (aliases PT serão removidos no Contract) |
| Ícones / Cores | `GET /api/categories/icones` \| `cores` | `GET /api/categories/icons` \| `colors` | Mesmo payload `{ id, name?, url }` |
| Atualizar Categoria | `PUT /api/categories/atualizar/{id}` | `PUT /api/categories/{id}` | Exige `FIN:CTG_EDITAR` e aceita `colorId` |
| Saldo Total | `GET /api/transacoes/saldo` | `GET /api/transactions/balance` | Retorna `decimal` |
| Saldo Resumo | `GET /api/transacoes/saldo-resumo` | `GET /api/transactions/balance-summary` | Query `?walletId=` |
| Listar Paginado | `GET /api/transacoes` | `GET /api/transactions` | Query `?page=&pageSize=&walletId=` |
| Listar por Período | `GET /api/transacoes/periodo` | `GET /api/transactions/period` | Query `?startDate=&endDate=&walletId=` |
| Resumo Mensal | `GET /api/transacoes/saldo-mes` | `GET /api/transactions/monthly-summary` | Campos `mes/receita/despesa` → `month/income/expense` |
| Buscar por ID | `GET /api/transacoes/{id}` | `GET /api/transactions/{id}` | Response em inglês (`TransactionResponse`) |
| Criar Lançamento Avulso | `POST /api/transacoes/novo` | `POST /api/transactions` | Sem `isRecurring`/`parcelas` (use `/api/recurrences` e `/api/installments`) + header `Idempotency-Key` |
| Atualizar Lançamento | `PUT /api/transacoes/{id}` | `PUT /api/transactions/{id}` | Request em inglês (`type`, `title`, `amount`, `categoryId`, `transactionDate`, `walletId`) |
| Excluir Lançamento | `DELETE /api/transacoes/{id}` | `DELETE /api/transactions/{id}` | Retorna `bool` |
| Efetivar Lançamento | `PATCH /api/transacoes/{id}/settle` | `PATCH /api/transactions/{id}/settle` | Response em inglês |
| Criar Estorno | `POST /api/transacoes/refund` | `POST /api/transactions/refund` | Header `Idempotency-Key` |

---

## 2. Mapeamento de Campos JSON (`TransactionResponse`)

| Legado (`TransacaoDTO`) | Canônico EN (`TransactionResponse`) |
| :--- | :--- |
| `titulo` | `title` |
| `valor` | `amount` |
| `categoriaId` | `categoryId` |
| `categoria` | `category` (`icon`, `colorId`, `color`) |
| `dataMovimentacao` | `transactionDate` |
| `parcelas` | `installments` |
| `parcelaAtual` | `currentInstallment` |
| `isRecurring`, `recorrenciaType`, `recorrenciaEndDate`, `parentTransactionId` | Removidos (usar `recurrenceRuleId` / `installmentPlanId`) |

---

## 3. Verificação no Grafana / Loki antes do PR de **Contract**

Todas as rotas legadas emitem `Deprecation: true`, `Link: <successor>; rel="successor-version"` e um log `Warning` estruturado com `LegacyEndpoint=True`.

Consulte no Loki durante uma janela mínima de **7 dias** após o deploy da `SmartApi` e do `fin`:

```logql
{app="fin-api"} |= "Endpoint legado utilizado" | json | LegacyEndpoint="true"
```

### Critérios de Entrada para o PR de **Contract**
- [ ] `fin` (produção) com 0 chamadas legadas no Loki.
- [ ] `SmartApi` (produção) migrada para todas as rotas acima e com 0 chamadas legadas no Loki.
- [ ] Remover `TransacoesController`, `UsuarioController`, rotas legadas em `CategoriesController` (`icones`, `cores`, `atualizar/{id}`), aliases `Icone`/`CorId`/`Cor` em `CategoriaDTO`/`CategoriaUpdateDTO` e criar migration removendo colunas `IsRecurring` e `ParentTransactionId` de `Transactions`.
