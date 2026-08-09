# Engagement Service

## Bounded context

Управляет публичным взаимодействием вокруг content: comments/thread replies, reactions, polls/votes и creator moderation settings. Direct messages не входят сюда.

Агрегаты: `CommentThread` (не загружает всю ветку как один in-memory aggregate), `Poll`; reaction — idempotent relation `(actor,target,type)`. Инварианты: один vote per account/poll, option validity, closed poll immutable, comment author/edit window, blocked/sanctioned users не взаимодействуют.

## HTTP API

| Method/path | Назначение |
|---|---|
| `GET /api/v1/content/{contentId}/comments?cursor=` | Ветка с cursor pagination |
| `POST /api/v1/content/{contentId}/comments` | Комментарий/reply |
| `PATCH /api/v1/comments/{commentId}` | Редактировать в policy window |
| `DELETE /api/v1/comments/{commentId}` | User delete/tombstone |
| `PUT /api/v1/targets/{type}/{id}/reactions/{reaction}` | Idempotent set/change reaction |
| `DELETE /api/v1/targets/{type}/{id}/reactions` | Удалить реакцию |
| `POST /api/v1/polls` | Создать poll для post/creator |
| `PUT /api/v1/polls/{pollId}/vote` | Голос/изменение до close policy |
| `GET /api/v1/polls/{pollId}/results` | Результат согласно visibility policy |
| `POST /api/v1/comments/{id}/hide` | Creator/moderator action |

## События и интеграции

Публикует `engagement.activity.v1`: `CommentAdded/Edited/Deleted/Hidden`, `ReactionChanged`, `PollCreated/Closed`, `VoteCast/Changed`.

Потребляет content lifecycle/access descriptors, membership entitlements, account blocks/status и moderation decisions. Перед write выполняет локальную access projection; неизвестный paid access проверяет Membership batch endpoint. Notification сообщает replies/mentions; Discovery/Analytics считают activity; Trust принимает reports отдельно.

## Хранилище

- PostgreSQL: comments adjacency/materialized path, reactions, polls/options/votes, counters, outbox.
- Redis: hot counters, rate limits, short thread pages; DB counters обновляются идемпотентной projection.
- Удалённый comment хранит tombstone для целостности ветки/audit; PII text удаляется по retention/policy.

## Оценка данных

Средний comment 0.5–2 KB; reaction/vote 50–150 B raw, больше с индексами.

| Профиль | Storage | Peak R/W | Events/network |
|---|---:|---:|---:|
| Local | 10k interactions, <50 MB | 5/2 RPS | <20 MB/day |
| Launch | 1m interactions, 0.5–2 GB | 50/20 RPS | 0.5–2 GB/day |
| Scale | 1b interactions, 0.3–1 TB | 2k/1k RPS | 0.1–0.5 TB/day |

При scale reactions partition/hash by target, comments by contentId. Counts eventual; user’s own reaction должна подтверждаться read-your-write из write result/cache.

## Критические тесты

Vote/reaction race, deep/thread cycle protection, deleted parent, access revoked between read/write, block propagation, creator hide vs admin action, XSS/mention abuse, spam limits и counter rebuild.

