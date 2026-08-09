# Ledger & Payout Service

## Bounded context

Финансовая книга платформы, creator balances, reserve/hold и payout lifecycle. Billing говорит, что произошло у провайдера; Ledger отражает экономический смысл двойными проводками. Posted journal не редактируется и не удаляется — исправление только reversal + new journal.

Агрегаты: `JournalTransaction`, `Payout`, `CreatorBalancePolicy`. Каждая transaction имеет debit total = credit total в одной currency; multi-currency conversion — отдельные связанные transactions с зафиксированным rate source.

Пример capture 100.00: debit PSP clearing 100; credit creator payable 85, platform revenue 10, tax/fee payable 5. Реальная схема зависит от merchant/tax model и утверждается бухгалтером.

## HTTP API

| Method/path | Назначение |
|---|---|
| `GET /api/v1/creator-finance/balances` | Available/pending/reserved by currency |
| `GET /api/v1/creator-finance/transactions?cursor=` | Понятная автору выписка поверх ledger |
| `GET /api/v1/creator-finance/earnings-summary?from=&to=` | Aggregated earnings/fees/refunds |
| `POST /api/v1/payouts` | Запросить payout; idempotency key |
| `GET /api/v1/payouts/{id}` | State/estimated arrival/failure reason |
| `POST /internal/v1/journals` | Только trusted Billing/reconciliation command |
| `POST /webhooks/v1/payouts/{provider}` | Signed payout callback |
| `POST /internal/v1/payouts/{id}/approve` | Maker-checker/admin policy, audited |
| `POST /internal/v1/ledger-periods/{period}/close` | Controlled close/reconciliation |

API никогда не отдаёт внутренние sensitive bank details. Payout method token/reference принадлежит provider vault; локально только masked metadata и encrypted reference при необходимости.

## События и интеграции

Публикует `ledger.lifecycle.v1`: `JournalPosted/Reversed`, `CreatorBalanceChanged`, `FundsHeld/Released`, `PayoutRequested/Submitted/Completed/Failed`, `LedgerMismatchDetected`.

Потребляет captured/refund/chargeback/settlement events из `billing.lifecycle.v1` через idempotent mapping `(sourceEventId, postingRuleVersion)`. Trust/KYC даёт payout eligibility/hold; Account — legal owner reference. Синхронно вызывает payout provider только worker процесса payout.

Analytics и Notification потребляют sanitized events; они не пересчитывают authoritative balance.

## Хранилище и CQRS

- PostgreSQL отдельного money cluster в production: ledger accounts, journal headers/lines, source mappings, balance projections, payout state, inbox/outbox/audit.
- Таблицы append-only защищены DB permissions/triggers; application role не имеет UPDATE/DELETE posted lines.
- Balance — projection для скорости; authoritative amount проверяется суммой journal и регулярно reconcile.
- Event history и audit retention следуют финансовому законодательству целевой страны.

## Оценка данных

Одна бизнес-операция создаёт 4–10 journal lines; ~0.5–1.5 KB/line с индексами и audit.

| Профиль | Journal/storage | API/provider traffic | Kafka/network |
|---|---:|---:|---:|
| Local | 10k lines, <100 MB | <1 RPS | <10 MB/day |
| Launch | 0.5m lines/year, 0.5–2 GB/year | <5 RPS | 0.2–1 GB/day |
| Scale | 40m lines/year, 40–120 GB/year | 50 RPS; payout bursts | 10–50 GB/day |

Partition journal by accounting period только при необходимости; unique source mapping глобально предотвращает duplicate posting. Read replica обслуживает statements/analytics, primary — postings.

## Критические тесты

Property test debit=credit, duplicate source event, rounding residual, refund/chargeback after payout, negative balance/hold, payout callback reorder, reversal linkage, closed period, concurrent payouts и full provider↔billing↔ledger reconciliation.

