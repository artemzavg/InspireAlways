# Верхнеуровневая архитектура Inspire Always

## 1. Цели и ограничения

- Backend: .NET 10 LTS, ASP.NET Core, worker services.
- Frontend: React + TypeScript; OIDC Authorization Code + PKCE.
- Данные: PostgreSQL, MongoDB, Redis, S3-compatible object storage.
- Интеграции: Kafka как шина доменных событий, Keycloak как IdP.
- Подходы: DDD, CQRS, выборочный Event Sourcing, database per service.
- Начало: один разработчик и локальный Docker Compose; рост без смены доменных границ.

Это целевая микросервисная архитектура, а не требование запустить 13 пустых приложений в первый день. Каждый этап должен завершаться работающим вертикальным сценарием.

## 2. Контекст

```mermaid
flowchart LR
    Fan["Поклонник"] --> Web["React Web"]
    Creator["Автор"] --> Web
    Moderator["Модератор"] --> Admin["React Admin"]
    Web --> Edge["YARP Gateway / BFF"]
    Admin --> Edge
    Edge <--> KC["Keycloak"]
    Edge --> Services["Доменные сервисы .NET"]
    Services <--> Kafka["Kafka"]
    Services --> Data["PostgreSQL / MongoDB / Redis / S3"]
    Billing["Billing"] <--> PSP["Payment provider"]
    Notification["Notification"] --> Email["Email / Push provider"]
    Ledger["Ledger & Payout"] <--> Payout["Payout/KYC provider"]
```

## 3. Доменные границы

| Сервис | Владеет | Основное хранилище | ES/CQRS |
|---|---|---|---|
| Edge/BFF | Маршрутизация, rate limit, web composition | Redis только для rate-limit | Нет; query composition |
| Account | Platform account, profile, consent, block/status | PostgreSQL | CQRS; ES только lifecycle/status |
| Creator | Creator page, tier, benefit, offer snapshot | PostgreSQL | ES для tier/page; projections |
| Content | Post, collection, publication/access policy | PostgreSQL event store + MongoDB read model | Да для публикаций |
| Media | Asset metadata, upload/process lifecycle | PostgreSQL + S3 | State machine + events, не ES |
| Membership | Follow, subscription, entitlement, seat reservation | PostgreSQL + Redis | Да для paid membership; CQRS |
| Billing | Order, invoice, recurring schedule, payment/refund state | PostgreSQL | Да; provider webhook inbox |
| Ledger & Payout | Double-entry journal, balance, payout | PostgreSQL | Append-only ledger; CQRS |
| Engagement | Comment, reaction, poll/vote | PostgreSQL + Redis | Доменные события, без ES для реакций |
| Messaging | Conversation, DM, broadcast, receipt | MongoDB + Redis | CQRS, append-only messages |
| Notification | Preference, template, delivery/in-app inbox | MongoDB + Redis | Delivery state machine |
| Discovery & Feed | Following feed, tags, search/read projections | MongoDB + Redis | Только projections |
| Trust & Safety | Reports, cases, moderation decisions, sanctions | PostgreSQL + S3 evidence | ES для case audit trail |
| Analytics | Raw event lake, creator aggregates/exports | S3 + MongoDB/PostgreSQL aggregates | Event-driven projections |
| Integration | Outbound webhooks, Discord/Telegram/API integrations | PostgreSQL + Redis | Delivery state machine |

Полные контракты находятся в [каталоге сервисов](../services/README.md).

## 4. Логическая схема

```mermaid
flowchart TB
    subgraph EdgeZone["Edge"]
      React["React Web/Admin"] --> Gateway["YARP Gateway/BFF"]
      Gateway <--> Keycloak["Keycloak OIDC"]
    end

    subgraph Core["Core domains"]
      Account
      Creator
      Content
      Media
      Membership
      Billing
      Ledger["Ledger & Payout"]
    end

    subgraph Experience["Experience domains"]
      Engagement
      Messaging
      Notification
      Discovery["Discovery & Feed"]
      Analytics
      Trust["Trust & Safety"]
      Integration
    end

    Gateway --> Account
    Gateway --> Creator
    Gateway --> Content
    Gateway --> Media
    Gateway --> Membership
    Gateway --> Billing
    Gateway --> Engagement
    Gateway --> Messaging
    Gateway --> Discovery

    Content --> Media
    Billing --> PSP["Payment provider"]
    Ledger --> PayoutProvider["Payout provider"]

    Kafka[(Kafka)]
    Core <--> Kafka
    Experience <--> Kafka
```

## 5. Коммуникации

### Синхронно HTTP/JSON

Синхронный вызов допустим, когда пользователь ждёт немедленный ответ: загрузка страницы, команда с валидацией, создание checkout, выдача presigned URL. Внешний API versioned (`/api/v1`), ошибки — `application/problem+json`, mutating endpoints принимают `Idempotency-Key`.

Нельзя строить длинные цепочки. Edge выполняет максимум 2–3 параллельных query; доменный сервис не вызывает более одного другого сервиса на command path. Для внутренних контрактов позже допустим gRPC, но MVP использует HTTP ради простоты диагностики.

### Асинхронно через Kafka

| Topic | Key | Типичные события | Начальные partitions |
|---|---|---|---:|
| `account.lifecycle.v1` | accountId | AccountCreated, AccountSuspended, ConsentChanged | 3 |
| `creator.catalog.v1` | creatorId | CreatorPublished, TierChanged, OfferChanged | 3 |
| `content.lifecycle.v1` | postId | PostPublished, PostUpdated, AccessPolicyChanged | 6 |
| `media.lifecycle.v1` | assetId | UploadCompleted, AssetReady, AssetRejected | 6 |
| `membership.lifecycle.v1` | membershipId | Followed, MembershipActivated/Expired, EntitlementChanged | 6 |
| `billing.lifecycle.v1` | orderId/invoiceId | CheckoutCreated, PaymentSucceeded/Failed, RefundSucceeded | 6 |
| `ledger.lifecycle.v1` | transactionId | JournalPosted, BalanceChanged, PayoutCompleted | 3 |
| `engagement.activity.v1` | targetId | CommentAdded, ReactionChanged, VoteCast | 12 |
| `messaging.activity.v1` | conversationId | MessageSent/Read, BroadcastCompleted | 12 |
| `moderation.lifecycle.v1` | caseId/subjectId | ReportOpened, DecisionApplied, ContentBlocked | 3 |
| `notification.requested.v1` | recipientId | Email/Push/InApp requested | 12 |
| `analytics.activity.v1` | actor/session hash | Impression, View, MediaProgress, Conversion | 24 |
| `integration.lifecycle.v1` | installationId | WebhookDelivered/Failed, IntegrationDisabled | 6 |

Каждое событие содержит `eventId`, `eventType`, `schemaVersion`, `occurredAtUtc`, `producer`, `aggregateId`, `aggregateVersion`, `correlationId`, `causationId`, `traceparent` и payload без секретов/платёжных реквизитов. Ключ агрегата сохраняет порядок. Для каждого topic предусмотрен `<topic>.dlq`; ретраи используют backoff topics или локальную durable retry table.

Гарантия доставки — at-least-once. Надёжность обеспечивают transactional outbox в одной транзакции с write model, inbox/deduplication у consumer и идемпотентные handlers. «Exactly once» не считается бизнес-гарантией.

## 6. DDD, Event Sourcing и CQRS

Bounded context совпадает с владельцем данных и словаря. Сервис не читает чужую БД. Межсервисные foreign key запрещены; внешние идентификаторы проверяются по API либо локальной projection.

Для event-sourced агрегата PostgreSQL содержит `streams`, `events`, `snapshots` и `outbox`. Append выполняется с optimistic concurrency по `aggregateVersion`; snapshot создаётся примерно каждые 50–100 событий. Рекомендуемый .NET-инструмент — Marten поверх PostgreSQL; обычные CRUD/read таблицы — EF Core/Npgsql. Это рекомендация, а не обязательная зависимость домена.

Event Sourcing применяется там, где полезна полная история и replay:

- `CreatorPage`, `Tier`, `Post`, `PaidMembership`, `Invoice/PaymentAttempt`, `ModerationCase`;
- ledger сам по себе append-only и не переписывает проводки.

Он не применяется к cache, feed rows, reactions, delivery attempts, upload chunks и telemetry. Эти модели публикуют события, но их состояние не обязано восстанавливаться replay всей истории.

Read models строятся асинхронно в MongoDB/PostgreSQL и кэшируются в Redis. Ответ команды возвращает write-side result; UI показывает `processing`, если read model ещё не догнала событие. Каждая projection хранит checkpoint и умеет rebuild в новую коллекцию с atomic alias/swap.

## 7. Основные сценарии

### Публикация с media

1. Content создаёт draft.
2. Media выдаёт multipart presigned upload URL; браузер загружает файл прямо в S3.
3. Media проверяет MIME/размер, запускает antivirus/transcode/thumbnail и публикует `AssetReady`.
4. Content разрешает publish только с ready assets, фиксирует access policy и публикует `PostPublished`.
5. Discovery обновляет feed, Notification уведомляет подходящую аудиторию, Analytics начинает считать funnel.

### Платная подписка

1. Membership проверяет локальную projection tier, атомарно резервирует лимит места и создаёт `PendingMembership`.
2. Billing создаёт order/checkout у провайдера с idempotency key.
3. Подписанный webhook попадает в inbox Billing; `PaymentSucceeded` публикуется один раз.
4. Membership активирует подписку и entitlements; Ledger создаёт сбалансированные проводки; Notification отправляет receipt.
5. При timeout/failed payment бронь освобождается. Компенсации выполняет process manager, а не распределённая транзакция.

### PPV и tip

Billing фиксирует immutable snapshot товара/цены. Успешный PPV создаёт в Membership perpetual `ContentGrant`; tip не создаёт доступ. Ledger отдельно отражает gross, provider fee, platform fee, tax/withholding и creator payable.

### Чтение закрытого media

Content отдаёт metadata только после проверки локальной entitlement projection. Media выдаёт короткоживущий signed URL по подписанному internal access assertion; S3 bucket остаётся private. CDN/S3 не получает пользовательские JWT.

## 8. Данные и масштабирование

Единицы планирования (не обещание трафика):

| Профиль | Accounts / creators | Active paid memberships | Активность | Media |
|---|---:|---:|---|---:|
| Local fixture | 100 / 20 | 200 | до 10 RPS | 20 GB |
| Launch | 10k MAU / 1k | 2.5k | 2k DAU, 100 peak RPS, 200 posts/day, 5k messages/day | 2 TB |
| Scale target | 1m MAU / 100k | 250k | 200k DAU, 5k peak RPS, 25k posts/day, 2m messages/day | 500 TB |

На launch один PostgreSQL cluster содержит отдельную database на сервис, один Mongo replica set, один Redis и Kafka из 3 brokers в production. На scale денежный контур получает отдельные HA clusters; Mongo sharding идёт по `creatorId/conversationId`, Kafka partitions увеличиваются, media обслуживается через CDN. Redis никогда не является источником истины.

Ожидаемые тяжёлые потоки — media ingress/egress и feed/analytics, а не платежи. Клиент загружает и скачивает media напрямую через signed URL, поэтому API не проксирует гигабайты. Детальные оценки есть в файле каждого сервиса.

## 9. Security и privacy

- Keycloak хранит credentials, MFA, sessions и OIDC clients; Account хранит только platform profile/consents/status.
- Gateway валидирует issuer/audience/expiry; сервисы повторно применяют resource authorization. Роли недостаточно: доступ к платному контенту определяется entitlement.
- Service-to-service: отдельный confidential client/identity, short-lived token; в production — private network и mTLS.
- Карточные данные не проходят через систему: hosted checkout/tokenization платёжного провайдера. Webhook требует signature, timestamp window и replay protection.
- Secrets находятся в secret manager, не в Git/compose environment. PII шифруется, logs/events очищаются от token, email, IP и media URL.
- Upload: allowlist MIME, magic bytes, size limits, antivirus, quarantine bucket, image/video sanitation.
- Audit для admin/moderator/payout действий неизменяемый; удаление пользователя — workflow с legal hold и анонимизацией аналитики.

Подробнее: [качество, безопасность и roadmap](02-quality-security-roadmap.md).

## 10. Надёжность и наблюдаемость

Минимальные SLO после появления реальных пользователей: public read API 99.9%, command API 99.5%, успешная обработка принятого payment webhook 99.99%; RPO денежных данных стремится к 0, RTO 30 минут. SLO требуют production HA и не относятся к single-node compose.

Все сервисы используют OpenTelemetry traces/metrics/log correlation, `/health/live`, `/health/ready`, structured logs, `traceId` в ProblemDetails. Алерты: payment webhook lag, reconciliation mismatch, Kafka consumer lag, DLQ growth, outbox age, media failures, entitlement denial spike и S3 egress cost.

## 11. Ключевые архитектурные решения

- Один payment integration port с adapters по странам; провайдер не проникает в доменную модель.
- Деньги хранятся integer minor units + ISO currency; `decimal` используется только для расчётов, `double` запрещён.
- Price/tax/commission snapshots неизменяемы после покупки.
- UTC внутри системы; timezone пользователя только для отображения/расписания.
- Все идентификаторы UUIDv7; публичный creator slug отделён от ID.
- Нет shared domain library. Общими могут быть только observability, event envelope, ProblemDetails и test utilities с версионированием.
- Для production S3 lifecycle переводит originals/old analytics в дешёвые классы, а CDN signed cookies/URLs снижают нагрузку.
