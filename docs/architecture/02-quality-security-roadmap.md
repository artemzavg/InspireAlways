# Качество, безопасность и дорожная карта

## 1. Как держать количество багов низким

### Автоматические quality gates

- Unit tests для aggregate invariants, pricing, prorating, access policy и state machines.
- Property-based tests: ledger всегда балансируется; refund не больше captured amount; seat count не превышает limit; одна provider operation не создаёт две оплаты.
- Integration tests через Testcontainers: PostgreSQL, MongoDB, Redis, Kafka/Redpanda и S3/MinIO.
- Consumer-driven contract tests для HTTP и schema compatibility tests для Kafka events.
- End-to-end smoke: register → creator → tier → post → checkout → webhook → entitlement → media access.
- Architecture tests: Domain не зависит от Infrastructure/ASP.NET; сервис не импортирует persistence другого context.
- Migration test на копии production-like schema, restore drill и projection replay test.
- SAST, dependency/container scan, secret scan и SBOM в CI.

Покрытие строк не является целью само по себе. 100% нужны для денежных формул и access decisions; UI/boilerplate оцениваются по риску.

### Definition of Done для каждого vertical slice

1. OpenAPI и event schema версионированы.
2. Happy path и минимум два failure path покрыты тестами.
3. Команда идемпотентна; outbox/inbox и timeout продуманы.
4. Metrics, structured logs, trace и dashboard присутствуют.
5. Migration имеет безопасный roll-forward; destructive migration разделена на expand/migrate/contract.
6. Authorization протестирована негативными сценариями.
7. Runbook описывает retry, replay/DLQ и rollback feature flag.

## 2. Денежная безопасность

- Hosted payment page; не хранить PAN/CVV.
- Provider webhook сохраняется до обработки, проверяется signature и deduplicates по provider event ID.
- Billing и Ledger разделены: provider state не является бухгалтерской книгой.
- Daily reconciliation сравнивает captures/refunds/payouts провайдера с ledger; расхождение создаёт incident и блокирует автоматический payout затронутого автора.
- Payout использует maker-checker для крупных сумм, velocity limits, KYC/sanctions status и cooldown после смены payout details.
- Refund/chargeback — отдельные проводки, никогда не update/delete исходной операции.
- Все суммы имеют `amountMinor`, `currency`, округление и snapshot правил комиссии/налога.

Перед приёмом реальных денег потребуются юридические документы, merchant account, privacy policy, terms, content policy, refund policy и консультация по налогам/consumer protection для выбранных стран.

Отдельно проводится dependency/license review. В локальном compose Redis 7.4 имеет RSALv2/SSPLv1, а MinIO Community — AGPLv3; это не архитектурная проблема, потому что оба скрыты за Redis/S3 ports, но юридические условия нельзя молча переносить в коммерческий production. Источники: [Redis licensing](https://redis.io/legal/licenses/), [MinIO licensing](https://min.io/compliance). Production может использовать совместимый managed service без изменения доменной модели.

## 3. Abuse, moderation и privacy

MVP обязан включать report/block, очередь moderator cases, удаление/скрытие контента, account suspension, age gate для creator onboarding и immutable audit. Решение разрешить adult content нельзя принимать только технически: оно влияет на payment providers, app stores, age/identity verification, moderation staffing и законы каждой юрисдикции. Без готовой compliance-функции запускать такой сегмент не следует.

Data retention задаётся по классам: security audit, financial records, messages, analytics raw и deleted account. DSAR/export и deletion оформляются как долгие jobs; legal hold останавливает физическое удаление только конкретных данных. Backup шифруется, restore регулярно проверяется.

## 4. Реализация по вертикальным этапам

| Этап | Сервисы/результат | Критерий выхода |
|---|---|---|
| 0. Foundation | compose, conventions, gateway, Keycloak, observability, CI | Один защищённый `/me`, trace проходит edge → service |
| 1. Free publishing | Account, Creator, Content, Media, Discovery | Автор публикует text/image; follower видит feed |
| 2. Fake money | Membership, Billing fake adapter, Ledger | Полный subscribe/entitlement/refund сценарий; invariants/tests |
| 3. Commercial MVP | Реальный PSP sandbox, Notification, Engagement, Trust | Reconciliation, moderation, receipts, backup/restore, load/security test |
| 4. Monetization growth | PPV/tips, collections, promos, Messaging, Integration | Покупки, DM и external webhooks не нарушают access/ledger invariants |
| 5. Scale | partitioning, CDN, HA, analytics lake, recommendations | SLO/load target подтверждён измерениями |

На этапах 0–1 допускается держать Account + Creator и Content + Discovery в общих deployables, но проекты, namespaces, contracts и databases остаются разделёнными. Выделение процесса выполняется по нагрузке или автономности команды без смены модели. Billing и Ledger с начала должны быть отдельными процессами.

## 5. Production topology

- Managed PostgreSQL HA/PITR; отдельные clusters минимум для money и content contexts.
- MongoDB replica set, затем sharding; managed Redis с failover.
- Kafka 3+ brokers, replication factor 3, `min.insync.replicas=2`, ACL, TLS и quotas.
- Private S3 + CDN, versioning/lifecycle, malware quarantine и cross-region backup для originals при необходимости.
- Keycloak 2+ instances за load balancer с внешним PostgreSQL; MFA для creators/admins.
- Kubernetes или managed container platform только когда операционные выгоды оправдают сложность. Для первых пользователей один orchestrated environment и managed data services безопаснее самодельного k8s.
- Blue/green или canary, feature flags, expand-contract migrations и automated rollback на SLO burn.

## 6. Решения до коммерческого запуска

- Целевые страны, валюта расчётов и юридическое лицо.
- Payment/payout provider и его правила recurring payments, refunds, chargebacks, split/marketplace payments и KYC.
- Platform fee, creator reserve, payout schedule и minimum payout.
- Content policy и допустимость 18+.
- Retention/DSAR/age requirements.
- Первый creator niche и метрика product-market fit.

Главные продуктовые метрики: visitor→free follow, free→paid conversion, month-2 retention, creator activation, gross payment volume, net revenue, payment success/recovery, chargeback rate и creator payout time. Vanity metrics вроде общего числа регистраций не должны определять roadmap.
