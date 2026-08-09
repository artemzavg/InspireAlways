# Notification Service

## Bounded context

Формирует и доставляет transactional email, push и in-app notifications с учётом preferences, locale, quiet hours, deduplication и provider feedback. Не рассылает marketing без consent и не является durable chat transport.

Агрегаты/state machines: `Notification`, `DeliveryAttempt`, `Preference`, `TemplateVersion`. Состояния: `Requested → Suppressed | Scheduled → Sent → Delivered | Failed | Bounced/Complained`.

## HTTP API

| Method/path | Назначение |
|---|---|
| `GET /api/v1/notifications?cursor=` | In-app inbox |
| `POST /api/v1/notifications/read` | Batch mark read до cursor/список IDs |
| `GET /api/v1/notification-preferences` | Channels/categories/quiet hours |
| `PUT /api/v1/notification-preferences` | Обновить preferences/consent |
| `POST /api/v1/push-subscriptions` | Зарегистрировать web/mobile push token |
| `DELETE /api/v1/push-subscriptions/{id}` | Удалить token |
| `POST /internal/v1/notifications` | Trusted explicit request для редких sync workflows |
| `POST /webhooks/v1/delivery/{provider}` | Bounce/delivery/complaint callback |

Template render выполняется из versioned template + typed model. Domain consumer отправляет semantic request (`membership.receipt`, data refs), а не готовый произвольный HTML. Sensitive full content в email выключен по умолчанию.

## События и интеграции

Потребляет `notification.requested.v1` и выбранные domain topics: published content, membership/payment/payout, replies/messages, moderation/security. Публикует `NotificationSent/Delivered/Failed/Suppressed`, `EmailBounced/Complained`, `PushTokenInvalidated` в собственный `notification.lifecycle.v1` (topic добавляется при реализации).

Синхронно вызывает email/push providers. Account preference projection и Membership audience snapshot используются для targeting. Для публикаций один event не превращается сразу в миллион provider calls: создаётся campaign, recipients читаются chunks, rate/provider quotas соблюдаются.

## Хранилище

- MongoDB: in-app inbox, notification/campaign documents, attempts, template versions.
- Redis: dedup keys, rate limits, unread counters, scheduled near-term queue; durable schedule остаётся Mongo.
- Provider secrets — secret manager. Local adapter отправляет SMTP в Mailpit.

## Оценка данных

Средняя notification с indexes/attempts 1–3 KB; email body можно регенерировать и не хранить после retention.

| Профиль | Storage | Delivery peak | Kafka/provider network |
|---|---:|---:|---:|
| Local | 10k, <50 MB | <5/s | <50 MB/day |
| Launch | 100k/month, 0.2–1 GB hot | 50/s campaign bursts | 1–10 GB/month |
| Scale | 100m/month, 50–200 GB at 90-day retention | 20k/s internal, provider throttled | 0.1–0.5 TB/day |

Notification load fan-out driven; partition by `recipientId`, campaign chunks separately. Backpressure важнее мгновенности: transactional receipt приоритетнее promotional message.

## Критические тесты

Duplicate domain event, unsubscribe/consent race, quiet hours/DST, bad template, provider timeout, bounce webhook replay, priority starvation, campaign cancellation, PII leakage snapshot и unread counter rebuild.

