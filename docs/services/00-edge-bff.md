# Edge Gateway / BFF

## Ответственность

ASP.NET Core + YARP — единая публичная точка: TLS termination за ingress, JWT validation, CORS/CSRF policy, rate limiting, request size limits, routing и небольшая композиция read-запросов для React. Edge не содержит бизнес-правил, не решает entitlement и не публикует доменные события.

## API

Edge проксирует public API сервисов без изменения semantics. BFF-specific endpoints:

| Method/path | Назначение | Auth |
|---|---|---|
| `GET /bff/v1/session` | Минимальные account/role/feature данные текущей сессии | user |
| `GET /bff/v1/creator-pages/{slug}` | Параллельно собирает public creator, tiers, featured content | optional |
| `GET /bff/v1/creators/{creatorId}` | Собирает публичный Account-профиль и каталог Creator | optional |
| `POST /bff/v1/creators/me/tiers` | Создаёт уровень подписки текущего автора | creator |
| `POST /bff/v1/memberships` | Оформляет бесплатную или pending paid membership | user |
| `GET /bff/v1/home?cursor=` | Feed + notification badge + active memberships summary | user |
| `POST /bff/v1/creators/me/activate` | Включает режим автора и обновляет сессию после назначения роли | user |
| `GET /bff/v1/creators/me` | Проксирует защищённую сводку автора | creator |
| `POST /bff/v1/logout` | Завершает BFF cookie/session при выбранном BFF-token pattern | user |
| `GET /health/live`, `/health/ready` | Health probes; ready проверяет route config/Keycloak metadata cache | infra |

Рекомендуемый web security вариант: Authorization Code + PKCE и secure `HttpOnly SameSite=Lax` BFF cookie; access/refresh tokens не лежат в `localStorage`. Если SPA обращается напрямую с bearer token, требуется жёсткий CSP/XSS контроль и refresh-token rotation.

## Взаимодействия

- Синхронно: Keycloak discovery/JWKS; все public domain APIs; Redis rate limits/session cache.
- Асинхронно: нет. Access logs/metrics отправляются через OpenTelemetry, product impressions — через Analytics API или специально контролируемый producer, но не из raw access log.
- Защита от каскада: deadline 2 s для read, 5–15 s для commands, retry только безопасных GET и circuit breaker. BFF composition выполняется параллельно и допускает частичный ответ для необязательных widgets.

## Данные и нагрузка

| Профиль | Persisted data | Peak/API traffic | Network |
|---|---:|---:|---:|
| Local | <10 MB Redis | 10 RPS | <1 Mbps без media |
| Launch | 0.5–2 GB session/rate cache | 100 RPS, ~2–5 instances | 5–20 Mbps без media |
| Scale | 20–50 GB distributed cache | 5k RPS, autoscale | 0.5–2 Gbps API payload |

Media никогда не проксируется через Edge; иначе 500 TB library быстро превращает gateway в bottleneck. Response compression применяется к JSON, но не к уже сжатому content.

## Риски и тесты

- Route-level authorization matrix и negative tests.
- Spoofed forwarding headers принимаются только от trusted proxy.
- Request body limits различаются: JSON мал, webhook строго ограничен, upload идёт в S3.
- Rate key использует accountId + trusted client IP class; нельзя верить произвольному `X-Forwarded-For`.
