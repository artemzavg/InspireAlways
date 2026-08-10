# Creator Service

## Bounded context

Управляет предложением автора: creator page, slug, branding, category, tier, benefit, seat limit, visibility и price catalogue. Не владеет фактом подписки, оплатой или медиафайлом.

Агрегаты: `CreatorPage`, `Tier`, `Offer`. Важные правила: цена > 0 в поддерживаемой currency; опубликованный tier не переписывает историю купленных offer snapshots; archive/hide не лишает текущих подписчиков прав; seat limit не может вытеснить действующих участников.

## HTTP API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/creators` | Создать draft creator page |
| `POST /api/v1/creators/me/activate` | Идемпотентно включить режим автора и назначить realm-role `creator` в Keycloak |
| `GET /api/v1/creators/{creatorId}` | Публичная проекция автора и опубликованные уровни подписки |
| `GET /api/v1/creators/me` | Защищённая ролью `creator` сводка: статистика подписчиков/постов и уровни подписки |
| `PATCH /api/v1/creators/me` | Изменить draft/profile fields |
| `POST /api/v1/creators/me/publish` | Опубликовать после onboarding policy/KYC gate |
| `POST /api/v1/creators/me/tiers` | Создать tier |
| `PATCH /api/v1/creators/me/tiers/{tierId}` | Benefit/visibility/limit; expectedVersion |
| `POST /api/v1/creators/me/tiers/{tierId}/price-versions` | Новая цена с effective date/grandfathering policy |
| `POST /api/v1/creators/me/tiers/{tierId}/archive` | Запретить новые подписки, сохранив историю |
| `GET /api/v1/creators/{creatorId}/tiers` | Публичные активные tiers/offers |
| `POST /api/v1/creators/me/promotions` | V1: discount/trial/gift campaign definition |
| `GET /internal/v1/tiers/{tierId}/offer` | Current immutable offer/version для checkout fallback; требует service JWT Membership |
| `POST /internal/v1/creators/{creatorId}/active-memberships` | Идемпотентно обновить статистику после активации membership; требует service JWT Membership |

Tier benefits на MVP — описательные и access flags. Цена может быть нулевой для бесплатного уровня. Физические награды/доставка требуют отдельного Fulfillment context и не кодируются boolean-полями в Creator.

Внутренний API не использует shared API key. Membership получает короткоживущий access token по OAuth 2.0 Client Credentials. Creator проверяет issuer, подпись, срок действия, `azp=membership-service` и `aud=creator-service`.

## События и интеграции

Публикует `creator.catalog.v1`: `CreatorPageCreated/Published/Updated`, `TierCreated/Changed/Hidden/Archived`, `TierPriceVersionCreated`, `PromotionChanged`.

Потребляет `account.lifecycle.v1` (status/name projection) и `moderation.lifecycle.v1` (creator publishing restriction). Membership использует tier/seat/offer projection; Billing фиксирует offer snapshot; Discovery строит page/search documents; Analytics группирует по creator/tier.

Синхронный Trust onboarding status нужен только при publish; обычный read не блокируется Trust. Media asset IDs для avatar/cover валидируются по signed asset assertion либо редкому internal Media query.

## Хранилище и CQRS

- PostgreSQL event streams + current projections: creator pages, tiers, price versions, benefits, promos, outbox.
- Redis: slug→creatorId и public page cache.
- Public page может дублироваться в Discovery/Mongo для быстрого чтения; source of truth остаётся Creator.

## Оценка данных

Предположение: 4 tiers/creator, 3 price versions/tier, 2–5 KB на page/tier с индексами и event history.

| Профиль | Storage | API peak | Events/network |
|---|---:|---:|---:|
| Local | 20 creators, <10 MB | <2 RPS | <1 MB/day |
| Launch | 1k creators, 4k tiers, 50–150 MB | 20 RPS | 10–50 MB/day |
| Scale | 100k creators, 400k tiers, 10–30 GB incl. history | 500 RPS, mostly cached reads | 2–10 GB/day |

Creator data невелики; bottleneck — fan-out invalidation после изменения популярного tier/page. Event consumers должны обрабатывать версию монотонно и игнорировать stale event.

## Критические тесты

Concurrent price edits, grandfathered subscriptions, hide/archive semantics, slug collision, currency validation, seat-limit projection и запрет publish при incomplete/sanctioned onboarding.
