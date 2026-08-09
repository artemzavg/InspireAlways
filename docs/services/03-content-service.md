# Content Service

## Bounded context

Управляет жизненным циклом контента и его коммерческой упаковкой: post, draft, revision, schedule, access policy, teaser, tag и collection/bundle. Media bytes принадлежат Media, факт покупки/подписки — Membership.

Агрегаты: `Post`, `Collection`. Access policy — versioned value object: `Public`, `Followers`, `AnyPaidMember`, `TierSet`, `OneTimePurchase`, `ExplicitGrant`; комбинации нормализуются, чтобы deny/allow не были неоднозначны.

## HTTP API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/posts` | Создать draft |
| `GET /api/v1/posts/{postId}` | Teaser/full projection согласно entitlement |
| `PATCH /api/v1/posts/{postId}` | Новая revision draft; `If-Match` |
| `POST /api/v1/posts/{postId}/media` | Привязать ready asset assertion к draft |
| `PUT /api/v1/posts/{postId}/access-policy` | Изменить audience/PPV rule |
| `POST /api/v1/posts/{postId}/publish` | Publish сейчас; idempotency key |
| `POST /api/v1/posts/{postId}/schedule` | Отложить publish в timezone автора, хранить UTC |
| `POST /api/v1/posts/{postId}/unpublish` | Снять с выдачи, сохранив audit |
| `GET /api/v1/creators/{creatorId}/posts?cursor=&tag=` | Creator timeline с locked teaser |
| `POST /api/v1/collections` | Создать collection/bundle |
| `PUT /api/v1/collections/{id}/items` | Упорядочить post refs |
| `GET /api/v1/collections/{id}` | Collection projection + доступность items |
| `POST /internal/v1/posts/{id}/access-evaluations` | Редкий authoritative check; batch поддерживается |

Большой rich text sanitizes и хранится отдельно от event payload; событие содержит revision ID/hash, а не полный body. Publish worker выбирает due schedules через PostgreSQL `FOR UPDATE SKIP LOCKED` и работает идемпотентно.

## События и интеграции

Публикует `content.lifecycle.v1`: `PostDrafted`, `PostPublished/Updated/Unpublished`, `PostAccessPolicyChanged`, `CollectionPublished/Changed`.

Потребляет `media.lifecycle.v1` (asset readiness/block), `creator.catalog.v1` (creator/tier projection), `membership.lifecycle.v1` (минимальная entitlement projection или cache invalidation), `moderation.lifecycle.v1` (visibility decision). Discovery/Notification/Analytics/Engagement являются consumers content events.

На critical read Content проверяет локальную entitlement projection по `(accountId, creatorId/tierId/contentId)`; при неизвестном/слишком старом состоянии выполняет один internal Membership batch check. Fail-closed для paid full body, но public teaser остаётся доступен.

## Хранилище и CQRS

- PostgreSQL/Marten: post/collection event streams, schedules, outbox, immutable revision metadata.
- MongoDB: denormalized post/creator timelines, sanitized render tree, teasers and access descriptors.
- Redis: hot post, entitlement decision max 30–60 s, invalidation по events.
- Media links — IDs, не S3 paths/URLs.

## Оценка данных

Body/revision в среднем 5–20 KB; media не входит в эту оценку. Read projections могут быть в 1.5–3 раза больше source data.

| Профиль | Объём | Read/write peak | Kafka/network |
|---|---:|---:|---:|
| Local | 1k posts, 20–50 MB | 5/1 RPS | <10 MB/day |
| Launch | 100k posts/revisions, 2–6 GB | 80/5 RPS | 0.1–1 GB/day |
| Scale | 50m posts/revisions, 0.5–1.5 TB incl. projections/history | 2k/100 RPS | 50–200 GB/day |

Cursor index начинается с `(creatorId, publishedAt desc, postId)`. Старые event streams партиционируются по времени/aggregate hash только после измерений; Mongo read model shard key должен начинаться с `creatorId` для creator timeline.

## Критические тесты

Concurrent edit/publish, scheduled job duplication, HTML/XSS sanitization, revoked entitlement, policy change fan-out, purchased collection evolution, moderated asset, stale projection fail-closed и replay equivalence.

