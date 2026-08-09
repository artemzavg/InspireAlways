# Inspire Always

Inspire Always — учебный, но спроектированный с расчётом на коммерческий запуск сервис монетизации авторов: платные уровни, публикации с разграничением доступа, разовые покупки, донаты, общение с аудиторией и аналитика.

## Что уже спроектировано

- [Исследование конкурентов](docs/architecture/00-product-research.md)
- [Верхнеуровневая архитектура](docs/architecture/01-high-level-architecture.md)
- [Качество, безопасность и дорожная карта](docs/architecture/02-quality-security-roadmap.md)
- [Каталог микросервисов](docs/services/README.md)
- [Локальная инфраструктура](docker-compose.yml)
- [Подключение к локальной инфраструктуре](infrastructure/README.md)

Архитектура целевая. Реализовывать её следует вертикальными срезами по дорожной карте, а не создавать все сервисы-заглушки одновременно.

## Локальная инфраструктура

1. Скопируйте `.env.example` в `.env`.
2. Замените демонстрационные пароли в `.env`.
3. Запустите `docker compose up -d`.
4. Проверьте `docker compose ps`.

Локальные интерфейсы после запуска:

| Компонент | Адрес |
|---|---|
| Keycloak | <http://localhost:8080> |
| MinIO Console | <http://localhost:9001> |
| Kafka UI | <http://localhost:8088> |
| Mailpit | <http://localhost:8025> |
| Grafana/Tempo/Loki/Prometheus (otel-lgtm) | <http://localhost:3000> |

PostgreSQL доступен на `localhost:5432`, MongoDB — `localhost:27017`, Redis — `localhost:6379`, Kafka — `localhost:9092`, S3 API MinIO — `localhost:9000`, OTLP gRPC/HTTP — `localhost:4317/4318`.

> Конфигурация предназначена только для локальной разработки. Пароли, открытые порты, HTTP и single-node Kafka недопустимы для production.

