# Messaging Service

## Bounded context

Private conversations, direct messages, attachments, read receipts, audience broadcasts и позже automated messages/PPV message references. Notification доставляет alert, Media хранит attachment bytes, Billing продаёт PPV, Membership решает audience/access.

Агрегаты: `Conversation`, `BroadcastCampaign`, `AutomationRule`. Message — append-only item; edit/delete создаёт новую state marker, а купленный attachment остаётся доступен через ContentGrant согласно purchase policy.

## HTTP/Realtime API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/conversations` | Создать/получить DM с creator/user |
| `GET /api/v1/conversations?cursor=` | Inbox projection |
| `GET /api/v1/conversations/{id}/messages?before=` | Cursor history |
| `POST /api/v1/conversations/{id}/messages` | Text/media/locked-offer message |
| `POST /api/v1/conversations/{id}/read-receipts` | Monotonic lastReadMessageId |
| `DELETE /api/v1/messages/{id}` | Tombstone согласно policy |
| `POST /api/v1/broadcasts` | Creator campaign + audience query snapshot |
| `GET /api/v1/broadcasts/{id}` | Sent/delivered/viewed/purchased stats |
| `POST /api/v1/message-automations` | V2 rule: follow/subscribe/tip trigger |
| `GET /hubs/messages` | SignalR realtime delivery/presence hint |

SignalR — ускоритель UX. Kafka/DB остаются durable path; offline client дочитывает по cursor. Broadcast хранит template + recipient snapshot/chunks, а не создаёт миллионы документов в одной транзакции.

## События и интеграции

Публикует `messaging.activity.v1`: `ConversationCreated`, `MessageSent/Delivered/Read/Deleted`, `BroadcastStarted/Completed`, `LockedMessageViewed/Purchased`.

Потребляет membership audience/entitlement changes, account blocks/status, media lifecycle, billing outcomes и moderation sanctions. Для старта broadcast получает signed audience snapshot/job из Membership. Notification создаёт email/push alerts; Analytics строит funnel.

PPV message создаёт Billing order; после `PaymentSucceeded` Membership выдаёт content grant, Messaging только показывает unlocked state. Message event не содержит body или signed media URL.

## Хранилище

- MongoDB: conversations, bucketed messages, inbox projections, campaigns/chunks/receipts.
- Redis: SignalR backplane/presence/rate limits/hot unread counters. Presence approximate.
- PostgreSQL не требуется до появления строгих billing-adjacent campaign definitions; outbox для Mongo реализуется transactional outbox document в одной Mongo transaction/stream или change stream relay.

Shard key на scale: hashed `conversationId`; inbox строится отдельной projection by `participantId`. Bucket pattern ограничивает document size и hot arrays.

## Оценка данных

Средний text message + indexes/receipt 1–3 KB; attachments не входят. Broadcast fan-out event старается быть reference/chunk, не копией media.

| Профиль | Storage | Peak realtime/API | Kafka/network |
|---|---:|---:|---:|
| Local | 50k messages, 0.1 GB | 20 connections | <50 MB/day |
| Launch | 5k msg/day, 5–15 GB/year | 500 connections, 20 msg/s | 0.5–2 GB/day |
| Scale | 2m msg/day, 1–3 TB/year | 100k connections, 5k msg/s bursts | 0.2–1 TB/day |

Retention/archive в S3 может снизить hot Mongo footprint; legal/product policy должна быть определена до удаления.

## Критические тесты

Message ordering/idempotency, reconnect/cursor gaps, block race, broadcast segment freeze, deletion after PPV purchase, read receipt monotonicity, automation loop, Mongo transaction retry, abuse limits и attachment entitlement.

