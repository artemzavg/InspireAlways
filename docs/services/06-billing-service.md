# Billing Service

## Bounded context

Оркестрирует коммерческую операцию и интеграцию с payment provider: `Order`, `Checkout`, `Invoice`, `PaymentAttempt`, recurring schedule, refund/chargeback. Не хранит карточные данные, creator balance или право доступа.

Агрегаты: `Order`, `Invoice`, `Payment`. Любой order содержит immutable snapshot: buyer, creator, item/offer version, gross amount in minor units, currency, tax/fee rule version. Provider-specific поля изолированы в adapter и mapping tables.

## HTTP API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/orders/ppv-checkouts` | Checkout для post/collection one-time purchase |
| `POST /api/v1/orders/tips-checkouts` | Checkout для tip; optional goal/message |
| `GET /api/v1/orders/{orderId}` | Sanitized order/payment state buyer/creator |
| `GET /api/v1/billing/me/invoices?cursor=` | История invoices/receipts |
| `POST /api/v1/orders/{orderId}/refund-requests` | Запрос refund по policy |
| `POST /internal/v1/subscription-checkouts` | Membership: создать provider checkout |
| `POST /internal/v1/invoices/{id}/refunds` | Trust/support approved refund |
| `POST /webhooks/v1/payments/{provider}` | Raw signed provider callback |
| `POST /internal/v1/reconciliation-runs` | Scheduled/manual reconcile range |
| `GET /internal/v1/payments/{provider}/{externalId}` | Support diagnostics, restricted/audited |

Webhook endpoint сначала ограниченно сохраняет raw body/hash/headers needed for signature, отвечает быстро, затем worker обрабатывает inbox. Raw payload шифруется и имеет короткий retention; секреты и PII не логируются.

## События и интеграции

Публикует `billing.lifecycle.v1`: `OrderCreated`, `CheckoutCreated/Expired`, `InvoiceIssued`, `PaymentAuthorized/Captured/Succeeded/Failed`, `RefundRequested/Succeeded/Failed`, `ChargebackOpened/Won/Lost`, `ReconciliationMismatchDetected`.

Потребляет `membership.lifecycle.v1` для cancel/renew coordination, `creator.catalog.v1` для offer projection, `account.lifecycle.v1`/`moderation.lifecycle.v1` для payment blocks. Синхронно вызывает payment provider и только при необходимости Creator fallback для текущего offer; source command обычно уже передаёт signed/versioned offer snapshot.

Membership реагирует на payment outcomes; Ledger — на captured/refund/chargeback; Notification — на customer-visible results; Trust — на suspicious velocity/chargebacks.

## Надёжность provider integration

- Idempotency key provider call = internal operation UUID, сохраняется до вызова.
- Provider event ID уникален в inbox; signature + timestamp проверяются до parse/domain mapping.
- Polling fallback восстанавливает потерянный webhook.
- Reconciliation ежедневно сравнивает provider settlement data и internal operations.
- Retry выполняется только для классифицированных transient errors; неизвестный result сначала запрашивается у provider.
- Recurring scheduler использует durable due table и `SKIP LOCKED`; реальное расписание зависит от PSP capabilities.

## Хранилище и Event Sourcing

- PostgreSQL event streams/current projections для orders/invoices/payments; provider inbox, schedules, outbox, encrypted raw webhook archive reference.
- S3 private: reconciliation files и краткоживущие encrypted raw payloads.
- Redis: rate/velocity counters и short query cache, не payment state.

## Оценка данных

Один commercial cycle создаёт примерно 1 order, 1 invoice, 1–3 attempts, 5–20 events; 10–30 KB с индексами/audit.

| Профиль | Transactions/storage | API/provider traffic | Kafka/network |
|---|---:|---:|---:|
| Local | 1k fake tx, <100 MB | <1 RPS | <10 MB/day |
| Launch | 50k tx/year, 1–3 GB/year | 1–5 RPS, bursts on renewal | 0.5–2 GB/day |
| Scale | 5m tx/year, 50–150 GB/year incl. inbox/audit | 100–300 RPS bursts | 20–100 GB/day |

Объём умеренный, требования к durability высокие. Партиционирование по accounting period возможно после десятков миллионов rows; сначала нужны PITR, replicas и индексы `(provider, externalId)`, `(status, dueAt)`.

## Критические тесты

Duplicate/out-of-order webhook, forged/expired signature, provider timeout after capture, currency/rounding, over-refund, retry schedule, chargeback after payout, reconciliation mismatch и replay current state. PSP contract tests выполняются в sandbox и на recorded scrubbed fixtures.

