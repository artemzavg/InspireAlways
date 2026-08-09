# Discovery & Feed Service

## Bounded context

Read-optimized experience: following/home feed, creator timelines, tags/categories, search documents, featured content и позже recommendations. Это производная модель; сервис не принимает publish, follow или purchase commands.

## HTTP API

| Method/path | Назначение |
|---|---|
| `GET /api/v1/feed/home?cursor=` | Персональная chronological/ranked feed |
| `GET /api/v1/feed/following?cursor=` | Строго following feed |
| `GET /api/v1/discover/creators?category=&cursor=` | Featured/trending creators |
| `GET /api/v1/search?q=&type=&tag=&cursor=` | Creator/content search с safe teaser |
| `GET /api/v1/tags/{tag}/content?cursor=` | Tag timeline |
| `GET /api/v1/creators/{id}/catalog?cursor=` | Denormalized creator content/shop catalogue |
| `POST /internal/v1/projections/rebuild` | Admin job на новую version/collection |

Response всегда содержит access descriptor/locked teaser, но full paid body и media grants отдаёт Content/Media. Search index не содержит секретного body закрытых постов; индексируется безопасный teaser/creator metadata.

## События и интеграции

Потребляет creator/content lifecycle, follow/membership changes, moderation decisions и engagement counters. Analytics может отдавать агрегированный popularity score, но персональные raw events не копируются в feed.

Публикует только operational `ProjectionLagChanged/RebuildCompleted`; impression/view генерирует клиент/Analytics ingestion после фактического показа, а не feed query.

## Стратегия feed

- MVP: fan-out on read — запрос recent posts от followed creator IDs из Mongo index; Redis cache первой страницы.
- Рост: hybrid — fan-out on write для обычных creators, pull/merge для «celebrity» с большой аудиторией.
- Ranking остаётся чистой versioned function над candidate set; chronological following feed всегда доступна как прозрачная альтернатива.
- Rebuild пишет `*_vNext`, догоняет Kafka checkpoint и атомарно переключает alias/config.

## Хранилище

- MongoDB: creator/content/search documents, timelines, optional feed materializations, projection checkpoints.
- Redis: hot pages, sorted sets/candidates, trending counters.
- PostgreSQL full-text допустим в самом первом deployable, но production search может перейти на OpenSearch без изменения public API. OpenSearch не включён в обязательный локальный stack до появления измеримой потребности.

## Оценка данных

Feed reference 100–300 B; search/content document 1–5 KB без paid body.

| Профиль | Storage/cache | Peak queries | Event/network |
|---|---:|---:|---:|
| Local | <100 MB / 100 MB Redis | 5 RPS | <50 MB/day |
| Launch | 0.5–3 GB / 1 GB Redis | 80 RPS | 1–5 GB/day |
| Scale | 0.2–1 TB projections / 50–100 GB Redis | 2–3k RPS | 0.1–0.5 TB/day |

На scale shard creator timelines by `creatorId`; materialized inbox by hashed `accountId`. Popular creator publish нельзя fan-out миллионам followers синхронно.

## Критические тесты

Projection event reorder/version, deleted/moderated content removal, unfollow cache invalidation, cursor stability, no paid-body leak, celebrity fan-out, rebuild comparison и deterministic ranking for version/inputs.

