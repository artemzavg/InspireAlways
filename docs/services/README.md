# Каталог микросервисов

Каждый файл фиксирует bounded context, API, данные, события, зависимости и sizing. Оценки используют профили из [верхнеуровневой архитектуры](../architecture/01-high-level-architecture.md#8-данные-и-масштабирование) и нужны для выбора порядка масштабирования, а не для преждевременного резервирования серверов.

## Сервисы

1. [Edge Gateway / BFF](00-edge-bff.md)
2. [Account](01-account-service.md)
3. [Creator](02-creator-service.md)
4. [Content](03-content-service.md)
5. [Media](04-media-service.md)
6. [Membership & Entitlement](05-membership-service.md)
7. [Billing](06-billing-service.md)
8. [Ledger & Payout](07-ledger-payout-service.md)
9. [Engagement](08-engagement-service.md)
10. [Messaging](09-messaging-service.md)
11. [Notification](10-notification-service.md)
12. [Discovery & Feed](11-discovery-feed-service.md)
13. [Trust & Safety](12-trust-safety-service.md)
14. [Analytics](13-analytics-service.md)
15. [Integration](14-integration-service.md)

## Общие правила API

- Public: `/api/v1/...`; internal: `/internal/v1/...`; callbacks: `/webhooks/v1/...`.
- JWT `sub` — UUID account ID. Все времена — UTC ISO-8601; IDs — UUIDv7.
- Commands возвращают `201/202/204`; duplicate idempotent request возвращает прежний результат.
- Pagination — opaque cursor, не `offset`, для растущих лент и сообщений.
- Ошибки — RFC 9457 `application/problem+json` с `traceId` и стабильным `code`.
- `Idempotency-Key` обязателен для checkout, payment, payout, publish и массовых операций.
- `ETag`/`If-Match` или `expectedVersion` защищают редактирование агрегатов.
- OpenAPI — контракт HTTP; JSON Schema/Protobuf в отдельном contracts package/repository — контракт Kafka. Breaking change создаёт новую major API/topic version.
- Internal endpoint не становится безопасным только из-за имени: он требует service identity и policy.

## Владение данными

Локальный compose использует общие экземпляры PostgreSQL, MongoDB и Redis ради стоимости, но у каждого сервиса отдельная database/user/collection prefix. В production никто не выполняет cross-database joins. Redis хранит только восстанавливаемые cache, locks, rate counters и presence.
