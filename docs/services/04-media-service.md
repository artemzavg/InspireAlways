# Media Service

## Bounded context

Управляет upload session, asset metadata, ownership, quarantine, malware scan, image/video/audio processing, derivative variants, retention и выдачей короткоживущего доступа. Бинарные данные хранятся только в S3-compatible storage.

Агрегаты/state machines: `UploadSession`, `MediaAsset`, `ProcessingJob`. Состояния asset: `PendingUpload → Quarantined → Processing → Ready | Rejected | Failed → Deleted`. Нельзя публиковать/выдавать asset не в `Ready`.

## HTTP API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/media/uploads` | Создать multipart session: filename, declared MIME/size/checksum |
| `POST /api/v1/media/uploads/{id}/parts` | Выдать presigned URLs на batch частей |
| `POST /api/v1/media/uploads/{id}/complete` | Complete multipart и начать verify/process |
| `DELETE /api/v1/media/uploads/{id}` | Abort незавершённой загрузки |
| `GET /api/v1/media/assets/{assetId}` | Owner/status/variants metadata |
| `POST /api/v1/media/assets/{assetId}/download-grants` | Signed URL после access assertion |
| `DELETE /api/v1/media/assets/{assetId}` | Retention-aware delete request |
| `POST /internal/v1/media/assets/validate` | Batch ownership/readiness validation |
| `POST /internal/v1/media/assets/{id}/moderation-holds` | Trust: quarantine/legal hold |

Upload/download идёт browser↔S3/CDN, не через .NET API. Presigned upload ограничивает key, size/checksum/content type и живёт 5–15 минут; download — 1–5 минут. Client filename никогда не становится object key.

## События и интеграции

Публикует `media.lifecycle.v1`: `UploadCompleted`, `AssetProcessingStarted`, `AssetReady`, `AssetRejected`, `AssetBlocked`, `AssetDeleted`, `VariantReady`.

Потребляет `account.lifecycle.v1`/`moderation.lifecycle.v1` для owner status/hold и `content.lifecycle.v1` для reference count/retention. Content/Messaging/Account/Creator используют asset IDs. Async workers вызывают antivirus/transcoder; результаты jobs идемпотентны по `(assetId, pipelineVersion)`.

## Хранилище

- PostgreSQL: sessions, assets, variants, ownership, processing jobs, references, outbox.
- S3 buckets: `media-quarantine`, `media-private`, `media-public` (public обычно всё равно через CDN), lifecycle/noncurrent versions.
- Redis: short job locks/rate quotas; не состояние job.

На локальной машине MinIO создаёт private/public/analytics buckets; quarantine логически отделяется prefix или четвёртым bucket при реализации pipeline.

## Оценка данных и сети

Средняя смесь сильно зависит от ниши. Плановая модель: image 2 MB, audio 50 MB, video 300 MB + 30–70% derivatives; metadata 1–3 KB/asset.

| Профиль | Metadata / objects | Ingress | Egress |
|---|---:|---:|---:|
| Local | <50 MB / 20 GB | <5 GB/day | <10 GB/day |
| Launch | 0.2–1 GB / 2 TB | 20–100 GB/day | 0.1–1 TB/day |
| Scale | 0.2–0.5 TB / 500 TB | 10–30 TB/day | 0.1–1 PB/day via CDN |

Именно egress определяет себестоимость. Нужны quotas, maximum duration/resolution, lifecycle, CDN cache hit monitoring и creator-facing usage policy. Processing Kafka payload содержит metadata и object key, никогда bytes.

## Критические тесты

Multipart replay/abort, checksum mismatch, MIME polyglot, zip bomb, over-quota race, failed transcode retry, moderated asset access, expired grant, ownership swap, orphan cleanup и S3 event duplication.

