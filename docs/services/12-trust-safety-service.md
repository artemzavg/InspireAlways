# Trust & Safety Service

## Bounded context

Creator onboarding status, reports, moderation cases, content/account sanctions, appeals, KYC/age/provider references, risk signals и immutable administrative audit. Это control plane: Trust не владеет profile, content bytes, payment или payout balance, но имеет право ограничивать их через explicit decisions.

Агрегаты: `ModerationCase`, `Sanction`, `VerificationCase`, `Appeal`. Каждое действие имеет actor/service identity, reason code, evidence refs, policy version, timestamp и reversible/expiry semantics.

## HTTP API

| Method/path | Назначение |
|---|---|
| `POST /api/v1/reports` | Report account/creator/content/comment/message |
| `GET /api/v1/reports/{id}` | Reporter-visible status без sensitive details |
| `POST /api/v1/appeals` | Appeal sanction/decision |
| `GET /api/v1/creator-verification/me` | Onboarding/KYC/age status |
| `POST /api/v1/creator-verification/sessions` | Создать hosted verification session |
| `GET /internal/v1/subjects/{type}/{id}/policy-status` | Batch publish/pay/message decision |
| `GET /admin/v1/moderation/cases?queue=&cursor=` | Moderator work queue |
| `POST /admin/v1/moderation/cases/{id}/assign` | Claim/assign case |
| `POST /admin/v1/moderation/cases/{id}/decisions` | Apply versioned decision/sanctions |
| `POST /admin/v1/moderation/cases/{id}/evidence` | Attach private evidence reference |
| `POST /webhooks/v1/verification/{provider}` | Signed KYC/age callback |

Admin endpoints требуют MFA, short session, least privilege и полную audit trail. Moderator по умолчанию видит minimum evidence; особо чувствительный контент требует reasoned access («break glass»).

## События и интеграции

Публикует `moderation.lifecycle.v1`: `ReportOpened`, `CaseAssigned`, `VerificationStatusChanged`, `DecisionApplied/Expired/Reversed`, `ContentRestricted`, `AccountRestricted`, `CreatorPayoutHeld/Released`, `AppealResolved`.

Потребляет account/content/media/engagement/messaging/billing signals и external provider callbacks. Account применяет lifecycle sanction, Content/Media скрывают/hold, Messaging/Engagement блокируют actions, Billing ограничивает purchase risk, Ledger удерживает payout. Decisions доставляются событиями, а critical command дополнительно проверяет локальную current policy projection.

## Хранилище

- PostgreSQL event store/current projections: reports, cases, assignments, decisions, sanctions, verification references, audit, inbox/outbox.
- Private encrypted S3: evidence; object access отдельно audit и time-limited.
- Redis: queues/counts/risk velocity cache, не decision source.
- Raw identity document по возможности остаётся у verification provider; локально status/token/reference.

## Оценка данных

Evidence media считается в S3; case metadata/audit 5–50 KB в зависимости от истории.

| Профиль | Storage | API/events | Evidence |
|---|---:|---:|---:|
| Local | fixtures, <50 MB | <1 RPS | <1 GB |
| Launch | 10k reports/cases, 0.2–1 GB | 1–10 RPS | 10–100 GB |
| Scale | 10m cases/signals, 0.1–0.5 TB | 200 RPS + automated signals | 10–100 TB with retention |

Очереди partition by risk/category/locale; case ownership не shard key. Retention и доступ к evidence строже, чем для обычного media.

## Критические тесты

Duplicate report/webhook, decision precedence/expiry, appeal reversal, audit immutability, unauthorized evidence access, sanction fan-out lag, legal hold, false-positive recovery и provider status mismatch.

