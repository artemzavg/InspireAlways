# Account Service

## Bounded context

Хранит платформенный account, public profile, локаль/timezone, legal consents, notification defaults, account lifecycle и пользовательские blocks. Keycloak остаётся источником credentials, MFA, login sessions и OAuth identities. Account ID совпадает с Keycloak `sub`.

Агрегаты: `Account`, `ConsentRecord`, `BlockRelation`. Инварианты: уникальный нормализованный handle; suspended/deleted account не выполняет commands; версия принятой политики и evidence фиксируются неизменно.

## HTTP API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/accounts/bootstrap` | Идемпотентно создаёт account после первого OIDC login |
| `GET /api/v1/accounts/me` | Private profile/settings/status |
| `PATCH /api/v1/accounts/me` | Locale, timezone, display name, preferences; `If-Match` |
| `GET /api/v1/accounts/{accountId}/public` | Sanitized public projection |
| `PUT /api/v1/accounts/me/handle` | Сменить handle с cooldown/reservation |
| `POST /api/v1/accounts/me/consents` | Принять конкретную version legal document |
| `POST /api/v1/accounts/{accountId}/blocks` | Заблокировать пользователя |
| `DELETE /api/v1/accounts/{accountId}/blocks` | Снять block |
| `POST /api/v1/accounts/me/export` | Запустить DSAR export job |
| `DELETE /api/v1/accounts/me` | Запустить deletion workflow, не физический sync delete |
| `GET /internal/v1/accounts/{id}/status` | Status/public identity для редких command validations |
| `POST /internal/v1/accounts/{id}/status-transitions` | Только Trust/Admin, optimistic version |

Не хранить email-копию без явной причины. Если email нужен для продукта, он синхронизируется как PII projection и никогда не попадает в Kafka payload/log.

## События и интеграции

Публикует в `account.lifecycle.v1`: `AccountCreated`, `ProfileChanged`, `AccountSuspended`, `AccountReinstated`, `AccountDeletionRequested`, `AccountAnonymized`, `ConsentRecorded`, `UserBlocked/Unblocked`.

Потребляет `moderation.lifecycle.v1` для санкций только через авторизованный command/process manager; Notification получает preference changes; Creator/Messaging/Engagement строят минимальную status projection. Bootstrap вызывается BFF после Keycloak login. Позже custom Keycloak Event Listener SPI может публиковать login/security events в отдельный security stream, но доменный account не должен зависеть от ненадёжного login event.

## Хранилище и CQRS

- PostgreSQL: accounts, handles/reservations, consents, blocks, lifecycle events, outbox/inbox.
- Redis: public profile/status cache 5–15 минут; invalidation событием.
- Event Sourcing только для account lifecycle/status; профиль можно хранить current-state + audit event.

## Оценка данных

Предположение: account row с индексами/consents в среднем 3–6 KB; block relation ~100 B без overhead.

| Профиль | Rows/storage | API peak | Kafka/network |
|---|---:|---:|---:|
| Local | 100 accounts, <10 MB | <2 RPS | <1 MB/day |
| Launch | 10k accounts, 50–100 MB; 20k blocks | 10–20 RPS | 10–50 MB/day |
| Scale | 1m accounts, 5–10 GB; 20m blocks ~3–8 GB | 300 RPS | 1–5 GB/day |

DSAR export создаётся напрямую в private S3 и может быть значительно больше account DB из-за данных других сервисов; Account лишь оркестрирует fan-out workflow.

## Критические тесты

Handle race, stale `If-Match`, repeated bootstrap, consent version evidence, suspension propagation, mutual block effects и deletion/legal-hold saga.

