# Membership & Entitlement Service

## Bounded context

Источник истины для social follow, paid membership lifecycle, tier seat reservation и прав доступа (`Entitlement`). Не принимает деньги и не определяет цену; получает versioned offer из Creator и payment outcome из Billing.

Агрегаты: `PaidMembership`, `TierCapacity`, `ContentGrant`; follow — простая relation. Состояния membership: `PendingPayment → Active → PastDue → GracePeriod → CanceledAtPeriodEnd | Expired | Revoked`. Инварианты: одна активная подписка fan→creator в данной модели; лимит tier учитывает active + non-expired reservations; доступ не продлевается без подтверждённого invoice/explicit policy.

## HTTP API

| Method/path | Назначение |
|---|---|
| `PUT /api/v1/creators/{creatorId}/follow` | Идемпотентный free follow |
| `DELETE /api/v1/creators/{creatorId}/follow` | Unfollow |
| `GET /api/v1/memberships/me?cursor=` | Active/history subscriptions и renew dates |
| `POST /api/v1/memberships` | Reserve tier и начать checkout; возвращает pending ID/checkout URL |
| `GET /api/v1/memberships/{id}` | Membership state |
| `POST /api/v1/memberships/{id}/cancel` | Cancel now/at period end согласно policy |
| `POST /api/v1/memberships/{id}/change-tier` | Upgrade/downgrade saga с preview |
| `POST /api/v1/memberships/{id}/resume` | Возобновить auto-renew |
| `GET /api/v1/entitlements/content/{contentId}` | Решение allow/deny + reason для текущего account |
| `POST /internal/v1/entitlements/evaluate` | Batch decisions для Content/Media/Messaging |
| `POST /internal/v1/grants` | Выдать PPV/gift/moderator grant по доверенному событию/command |
| `GET /internal/v1/creators/{id}/audience` | Cursor audience query для CRM/broadcast authorization |

`POST /memberships` фиксирует `offerVersion` и reservation, затем вызывает один internal Billing command. Если Billing timeout неизвестен, повтор с тем же idempotency key, а не создание второй подписки.

В текущем вертикальном срезе бесплатный уровень сразу создаёт `Active` membership и идемпотентно обновляет статистику Creator. Платный уровень создаётся как `PendingPayment`; доступ не выдаётся до подключения Billing checkout и подтверждения оплаты.

Для вызовов внутреннего Creator API сервис использует OAuth 2.0 Client Credentials. Короткоживущий Keycloak access token кэшируется до безопасного времени обновления; статический API key между сервисами не передаётся.

## События и интеграции

Публикует `membership.lifecycle.v1`: `UserFollowed/Unfollowed`, `TierSeatReserved/Released`, `MembershipActivated`, `MembershipRenewed`, `MembershipPastDue`, `MembershipCanceled/Expired/Revoked`, `EntitlementGranted/Revoked`, `ContentGrantCreated`.

Потребляет:

- `creator.catalog.v1` — tier/offer/seat-limit projection;
- `billing.lifecycle.v1` — payment/refund/chargeback outcomes;
- `content.lifecycle.v1` — content→creator/tier access descriptors;
- `account.lifecycle.v1` и `moderation.lifecycle.v1` — status/sanctions.

Billing получает internal checkout request. Content/Media проверяют entitlement, Discovery использует follows, Messaging/Notification сегментируют audience, Analytics считает conversion/retention.

## Process managers

- `StartMembership`: reserve seat → Billing checkout → on success activate; on failure/timeout release.
- `RenewMembership`: Billing invoice → success extends `paidThrough`; failure enters retry/grace; final failure expires.
- `ChangeTier`: immutable preview → optional charge/refund policy → atomic capacity swap after payment outcome.
- `Refund/Chargeback`: policy определяет immediate revoke или access until period end; решение фиксируется событием.

Process manager хранит state/deadline и повторяет commands. Нельзя полагаться на временной порядок событий из разных Kafka topics.

## Хранилище и CQRS

- PostgreSQL event store: paid memberships, capacity reservations, grants; relational follows/current entitlements/outbox.
- Redis: hot entitlement bitset/decision с TTL 30–60 s и explicit invalidation; reservation TTL только как ускоритель, authoritative expiry в PostgreSQL.
- Projections в consumers содержат minimum fields/version, не копию всей подписки.

## Оценка данных

| Профиль | Storage | Peak checks/commands | Kafka/network |
|---|---:|---:|---:|
| Local | 200 memberships, <20 MB | 10/1 RPS | <10 MB/day |
| Launch | 20k follows, 2.5k active + history, 0.1–0.5 GB | 100/5 RPS | 0.1–0.5 GB/day |
| Scale | 20m follows, 250k active, 10m history/grants, 30–80 GB | 5k cached checks, 100 commands/s | 20–100 GB/day |

Entitlement reads доминируют. Cache hit >95% и batch API важнее шардирования write store. При scale partition по `accountId` для user views и отдельная creator-audience projection по `creatorId`.

## Критические тесты

Два последних места tier, duplicate payment event, event reorder, checkout timeout, renew during cancel, upgrade proration, chargeback revoke, cache invalidation, grace expiry clock test и replay state equivalence.
