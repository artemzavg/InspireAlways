# Локальная инфраструктура

## Запуск

```powershell
Copy-Item .env.example .env
docker compose config --quiet
docker compose up -d
docker compose ps
```

Первый запуск скачивает образы и создаёт named volumes. PostgreSQL init SQL и Keycloak realm import выполняются только на чистых volumes. Изменение init-файла не мигрирует существующую БД — приложения должны использовать EF Core/Marten migrations.

Просмотр состояния:

```powershell
docker compose logs -f postgres mongo-rs-init kafka-init keycloak minio-init
docker compose ps
```

Остановить без удаления данных: `docker compose down`. Команда `docker compose down -v` безвозвратно удаляет локальные volumes и применяется только для осознанного полного сброса.

## Адреса из приложения на host

| Dependency | Local endpoint / пример |
|---|---|
| PostgreSQL | `Host=localhost;Port=5432;Database=account_db;Username=inspire;Password=...` |
| MongoDB | `mongodb://inspire:...@localhost:27017/messaging?replicaSet=rs0&authSource=admin` |
| Redis | `localhost:6379,password=...` |
| Kafka | `localhost:9092` |
| S3/MinIO | service URL `http://localhost:9000`, path-style access |
| Keycloak issuer | `http://localhost:8080/realms/inspire-always` |
| SMTP | `localhost:1025`, Mailpit UI `http://localhost:8025` |
| OTLP | `http://localhost:4317` (gRPC) или `http://localhost:4318` (HTTP) |

Из будущего application container используйте DNS имена compose: `postgres:5432`, `mongo:27017`, `redis:6379`, `kafka:29092`, `minio:9000`, `keycloak:8080`, `mailpit:1025`, `otel-lgtm:4317`. Для Keycloak важно отделить public issuer (`localhost` в браузере) от internal metadata/JWKS address; .NET-конфигурация должна валидировать точный public issuer и получать keys по доступному backchannel endpoint. Пока .NET запускается на host, оба адреса — `localhost`.

## Создаваемые ресурсы

PostgreSQL databases: `keycloak`, `account_db`, `creator_db`, `content_db`, `media_db`, `membership_db`, `billing_db`, `ledger_db`, `engagement_db`, `trust_db`, `analytics_db`, `integration_db`. Для локальной простоты они используют один login; production требует отдельного login с правами только на свою database.

MinIO buckets: `media-private`, `media-public`, `media-quarantine`, `analytics`. Kafka init создаёт каждый domain topic и соответствующий `.dlq`; auto-create отключён, чтобы опечатка в имени не создавала новый topic.

Mongo logical databases/collections создаются миграторами самих сервисов. Single-node replica set нужен для transactions/change streams и не обеспечивает отказоустойчивость.

## Что заменить в production

- Dev Keycloak, public ports и passwords → TLS, secret manager, MFA, HA.
- Single PostgreSQL/Mongo/Redis/Kafka → managed/HA topology, backup/PITR и least-privilege users.
- PLAINTEXT Kafka → TLS/SASL/ACL, 3+ brokers, replication factor 3.
- MinIO dev bucket policy → private S3, CDN, KMS, versioning/lifecycle.
- Mailpit → transactional email provider с DKIM/SPF/DMARC.
- `otel-lgtm` all-in-one → durable observability backend и alerting.

Проверьте лицензии перед коммерческим развёртыванием: локальные образы Redis 7.4 и MinIO имеют условия, отличные от старых permissive-релизов. См. [Redis licensing](https://redis.io/legal/licenses/) и [MinIO licensing](https://min.io/compliance). MinIO здесь — локальная S3-реализация, а не обязательный production vendor.
