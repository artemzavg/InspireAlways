я# Исследование продукта и границы Inspire Always

Дата среза: 9 августа 2026 года. Анализ основан на публичных страницах и справочных центрах продуктов; он описывает классы возможностей, а не копирует UI, бренд или закрытую бизнес-логику конкурентов.

## Что предлагают аналоги

| Возможность | Patreon | Boosty | Fansly | SubscribeStar | Решение для Inspire Always |
|---|---|---|---|---|---|
| Публичная страница автора и бесплатная аудитория | Бесплатные участники, рекомендации авторов | Бесплатная подписка/лента | Followers отделены от paid subscribers | Публичные и бесплатные уровни | Профиль, follow, бесплатный уровень |
| Платные уровни | Уровни, benefits, лимит мест | Уровни, скрытие, лимит мест | Несколько tiers, наследование и лимиты | Уровни, upgrade/downgrade, лимиты | Версионируемые tiers, benefits, seat limit, grandfathering |
| Контент | Посты, audio/video, live, collections, digital products | Посты, файлы, видео, стримы, витрина и бандлы | Посты, фото/video/audio/text, live | Посты и вложения | Посты, media, отложенная публикация, collections |
| Ограничение доступа | Public/free/tiers/purchase | По уровню или разовая покупка | Гибкие media permissions и tiers | Public/tier-only | Единый policy: public, followers, tiers, PPV, custom grant |
| Регулярная монетизация | Месячные/годовые memberships | Подписки | Подписки, multi-month plans | Подписки | Месячная подписка в MVP; годовая после проверки billing |
| Разовая монетизация | Shop: posts/products/collections | Донаты, отдельные посты, бандлы | Tips и PPV в постах/DM/live | Donations и commissions | Tips, PPV posts/collections; commissions позже |
| Промо | Offers/discounts/gifts | Скидки, триалы, подарки | Public/private/multi-month discounts | Ограниченные tiers | Promo code, trial, gift и usage/time limits после MVP |
| Сообщество | Comments, polls, chats, live chat | Комментарии, личные сообщения, рассылки | Comments/DM/mass/automated messages | Сообщения, Discord integration | Comments/reactions/polls; DM и broadcasts отдельным сервисом |
| Инструменты автора | Audience manager, insights, CSV, integrations | Статистика продаж/рассылок | Message stats, dashboard, lists | API, webhooks, Discord | CRM-фильтры, revenue/content funnel, CSV и webhooks |
| Discovery | Feed, recommendations, creator activity | Лента и витрина | For You, hashtags/categories | Discovery | Following feed в MVP; tags/search/recommendations позже |
| Trust & safety | Reports, blocks, creator/payment controls | Правила, блокировки и проверки выплат | Creator verification, privacy/blocking | Profile approval, policies, tax/payout checks | KYC status, reports, moderation cases, audit, sanctions |

Подтверждающие первичные источники:

- Patreon: [уровни и benefits](https://support.patreon.com/hc/en-us/articles/203913559-How-to-set-up-paid-tiers-and-benefits), [разовые продажи](https://support.patreon.com/hc/en-us/articles/16303719836813-Selling-one-time-purchases-on-Patreon), [relationship manager](https://support.patreon.com/hc/en-us/articles/360045516212-How-to-use-your-Relationship-manager), [аналитика](https://support.patreon.com/hc/en-us/articles/207346316-Insights-dashboards), [live](https://support.patreon.com/hc/en-us/articles/35594631117197-Live-FAQ).
- Boosty: [уровни подписки](https://boosty.to/boosty/posts/749601a2-051b-48ee-bc9a-331ba28c2c40), [скрытые и лимитированные уровни](https://boosty.to/boosty/posts/0f0bb27e-1446-4fbb-a82f-ee716460b9a9), [личные сообщения и рассылки](https://boosty.to/boosty/posts/086b74ed-647c-4bbe-8bad-343251d8cb51), [витрина, скидки и бандлы](https://boosty.to/boosty?isFromFeed=true).
- Fansly: [subscriptions](https://help.fansly.com/en/articles/12314322-managing-subscriptions), [tips, PPV и tiers](https://help.fansly.com/en/articles/12327468-get-started-monetizing), [follow и subscribe](https://help.fansly.com/en/articles/12313819-difference-between-following-and-subscribing), [mass messages](https://help.fansly.com/en/articles/10544423-all-about-mass-messages), [creator guide и discoverability](https://help.fansly.com/hc/en-us/articles/6324411506323-Fansly-Creator-Guide).
- SubscribeStar: [Help Center: tiers, donations, API, webhooks и integrations](https://www.subscribestar.com/help/).

## Продуктовое ядро

Inspire Always продаёт не файлы, а контролируемое право доступа и прямую связь автора с аудиторией. Поэтому три главных инварианта системы:

1. Пользователь видит платный объект только при действующем entitlement.
2. Любое движение денег восстанавливается по неизменяемой истории и сходится с провайдером.
3. Автор может публиковать и менять предложение без неожиданной потери прав у уже заплативших пользователей.

## Приоритеты релизов

| Этап | Возможности | Причина |
|---|---|---|
| Учебный vertical slice | OIDC, профиль автора, один tier, текстовый пост, fake checkout, entitlement, following feed | Первый сквозной сценарий и основа DDD/CQRS/Kafka |
| Коммерческий MVP | Несколько tiers, media upload, recurring payments, comments/reactions, email, creator balance, moderation, refunds/reconciliation, базовая аналитика | Минимум для безопасного приёма реальных денег |
| V1 Growth | PPV, tips, collections, promo/trial/gifts, DM, broadcasts, audience CRM, CSV export, webhooks | Рост среднего дохода и удержания |
| V2 Scale | Поиск, recommendations, mobile push, automated messages, annual plans, advanced antifraud | Рост платформы и автоматизация |
| Позже | Live streaming, chat replay, physical benefits/merch, commissions, podcasts/RSS | Дорогие или операционно сложные направления |

Live streaming сознательно не входит в MVP: ingest, transcoding, CDN egress, realtime chat и модерация радикально повышают стоимость и риск. В первой версии можно публиковать ссылку на внешний live или загружать запись.

## Коммерческая позиция

Универсальный «ещё один Patreon» трудно продвигать. Для первого запуска нужен узкий сегмент, например русскоязычные преподаватели разработки, художники или авторы образовательных разборов. Реальные преимущества первой версии:

- прозрачные доходы, комиссии и payout ledger;
- простая публикация и импорт контента;
- быстрый, понятный paywall без хранения карточных данных;
- удобные коллекции/курсы и гибкие права доступа;
- публичный статус сервиса и быстрая поддержка.

«Пассивный доход» возможен только после автоматизации reconciliation, moderation, support и payout. До этого платформа является активным операционным бизнесом; архитектура ниже минимизирует ручные действия, но не отменяет их.

