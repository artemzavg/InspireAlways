# Integration Service

## Bounded context

Управляет внешними расширениями автора: подписки на outbound webhooks, delivery/retry/signing, Discord/Telegram adapters, API installations и позже inbound cross-posting. Он не владеет доменными данными и передаёт наружу только разрешённую, версионированную проекцию события.

Агрегаты/state machines: `IntegrationInstallation`, `WebhookSubscription`, `Delivery`. Состояния установки: `PendingAuthorization → Active → Suspended | Revoked`; delivery: `Pending → Delivered | Retrying → Dead`.

## HTTP API

| Method/path | Назначение |
|---|---|
| `GET /api/v1/creator-integrations` | Установленные интеграции и health |
| `POST /api/v1/creator-integrations/webhooks` | Endpoint, allowlisted event types, generated signing secret once |
| `PATCH /api/v1/creator-integrations/webhooks/{id}` | Pause/event filters/secret rotation |
| `DELETE /api/v1/creator-integrations/{id}` | Revoke installation |
| `POST /api/v1/creator-integrations/{provider}/authorization-sessions` | Начать OAuth flow Discord/Telegram-compatible provider |
| `GET /api/v1/creator-integrations/deliveries?cursor=` | Delivery log без sensitive payload |
| `POST /api/v1/creator-integrations/deliveries/{id}/retry` | Manual retry dead delivery |
| `GET /webhooks/v1/integrations/{provider}/callback` | OAuth callback со state/PKCE verification |
| `POST /webhooks/v1/integrations/{provider}/events` | Signed inbound provider event |
| `POST /internal/v1/integrations/{id}/disable` | Trust/security kill switch |

Публичный platform API продолжает использовать Keycloak OAuth2. Integration Service хранит installation/refresh tokens только encrypted через secret manager/KMS; access token краткоживущий и не возвращается frontend.

## События и интеграции

Потребляет только allowlisted domain events: content publish, membership change, payment receipt summary, message/community triggers. События фильтруются по creator ownership и преобразуются в public webhook schema без PII, internal IDs provider, ledger lines или content body.

Публикует `integration.lifecycle.v1`: `IntegrationInstalled/Revoked/Disabled`, `WebhookDeliverySucceeded/Failed/Dead`, `InboundPostRequested`. Inbound post становится authenticated command в Content с creator confirmation/idempotency, а не прямой записью в БД.

Каждая outbound delivery подписана HMAC по exact raw body + timestamp + delivery ID. Receiver получает at-least-once delivery и обязан deduplicate. Retry: exponential backoff, bounded retention/attempts, per-endpoint circuit breaker; HTTP `2xx` success, `410` disables endpoint, остальные классифицируются.

## Хранилище

- PostgreSQL: installations, encrypted credential refs, subscriptions, delivery jobs/attempts, inbox/outbox, audit.
- Redis: endpoint rate limits, short circuit state и scheduler acceleration; authoritative due job в PostgreSQL.
- S3 optional: short-retention encrypted oversized diagnostic payload; нормальный webhook ограничен, например, 256 KB.

## Оценка данных

Delivery metadata 1–3 KB; payload хранится коротко и может быть восстановлен из typed event + template version.

| Профиль | Storage | Delivery peak | Network |
|---|---:|---:|---:|
| Local | 100 installations, <50 MB | <5/s | <50 MB/day |
| Launch | 2k installations, 1m deliveries/month, 2–10 GB hot/audit | 50/s | 1–10 GB/month |
| Scale | 200k installations, 1b deliveries/month, 0.2–1 TB with short retention | 20k/s burst | 0.1–1 TB/day |

Шардирование/очередь по `installationId`; один медленный endpoint не блокирует creator/topic partition. Quotas защищают платформу от webhook amplification.

## Критические тесты

SSRF/DNS rebinding, private IP/redirect denylist, HMAC canonical bytes, secret rotation overlap, duplicate/reordered event, OAuth state/PKCE, revoked token, retry storm, `410` disable, creator ownership isolation и schema backward compatibility.

