# Analytics Service

## Bounded context

Собирает privacy-aware product activity и domain events, строит creator/platform aggregates, funnel/retention/revenue dashboards, CSV exports и anomaly signals. Не является источником финансового balance или entitlement.

Метрики MVP: views/impressions, follows, free→paid conversion, post engagement, active/new/canceled memberships, gross/refund/net creator earnings projection, message campaign delivery/view/purchase. Финансовые цифры помечаются как analytical и сверяются ссылкой на Ledger statement.

## HTTP API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/analytics/events` | Batch client events с session/consent context |
| `GET /api/v1/creator-analytics/overview?from=&to=` | Revenue/audience/content summary |
| `GET /api/v1/creator-analytics/posts/{id}` | Reach/view/engagement/conversion |
| `GET /api/v1/creator-analytics/memberships` | New/active/churn by tier |
| `GET /api/v1/creator-analytics/traffic` | Source/campaign aggregates |
| `POST /api/v1/creator-analytics/exports` | Async CSV export to private signed URL |
| `GET /api/v1/creator-analytics/exports/{id}` | Export state/download grant |
| `GET /internal/v1/analytics/popularity` | Aggregated safe score for Discovery |
| `POST /internal/v1/analytics/backfills` | Restricted projection/backfill job |

Client accepts only allowlisted typed schemas and batches 20–100 events. User/account identifiers pseudonymize; no free-form text, content body, email, token или exact payment details.

## События и интеграции

Потребляет все domain lifecycle topics и high-volume `analytics.activity.v1`. Client ingestion validates, enriches with server timestamp/consent and publishes to analytics topic. Raw events land immutable/partitioned in S3 (`event_date/type/hour`), workers build daily/hourly aggregates.

Публикует `AnalyticsAggregateUpdated`, `ExportReady`, `AnomalyDetected` в `analytics.lifecycle.v1` при реализации. Discovery получает только bounded score; Trust — explicit anomaly signal with explainable inputs, не auto-ban.

## Хранилище и CQRS

- S3: compressed Parquet raw/curated event lake, lifecycle and deletion manifests.
- MongoDB: flexible creator/post dashboard documents and recent aggregates.
- PostgreSQL: export jobs, definitions/checkpoints and small exact aggregates where relational constraints useful.
- Redis: hot dashboard/query cache.
- При scale columnar OLAP (например, ClickHouse/managed warehouse) добавляется за consumer interface; не требуется для MVP/compose.

Late/duplicate events deduplicate по `eventId`; event-time windows имеют watermark и корректирующие upserts. Definitions/version фиксируются, чтобы метрика не меняла смысл молча.

## Оценка данных

Нормализованный event 0.3–1 KB; Parquet compression обычно уменьшает raw footprint, но планирование использует консервативный размер.

| Профиль | Event rate/storage | Query peak | Kafka/network |
|---|---:|---:|---:|
| Local | <1m events, <1 GB | <5 RPS | <1 GB/day |
| Launch | 5–20m/month, 5–20 GB/month raw+curated | 20 RPS | 0.5–5 GB/day |
| Scale | 2b/month, 1–5 TB/month raw+curated | 500 RPS cached dashboards | 0.1–1 TB/day |

Sampling допустим для performance telemetry, но не для payment/conversion domain events. Raw retention и user deletion manifests обязательны для privacy/cost.

## Критические тесты

Duplicate/late events, timezone/DST grouping, metric definition golden datasets, consent withdrawal, deletion/anonymization, revenue projection vs Ledger, export authorization/formula injection, backfill isolation и no-PII schema enforcement.

