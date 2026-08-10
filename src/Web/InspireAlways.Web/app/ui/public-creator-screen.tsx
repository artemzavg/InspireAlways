"use client";

import { ArrowLeft, CalendarDays, Check, Feather, Layers3, LockKeyhole, RefreshCw, UsersRound } from "lucide-react";
import { useMutation, useQuery } from "@tanstack/react-query";
import Link from "next/link";
import { api, ApiError } from "@/lib/api/client";
import type { SubscriptionTier } from "@/lib/api/types";

export function PublicCreatorScreen({ creatorId }: { creatorId: string }) {
  const profile = useQuery({
    queryKey: ["public-creator", creatorId],
    queryFn: ({ signal }) => api.publicCreator(creatorId, signal),
    retry: false,
  });
  const subscription = useMutation({ mutationFn: (tierId: string) => api.subscribe(tierId) });

  return (
    <main className="public-creator-shell">
      <header className="public-creator-topbar">
        <Link className="brand" href="/"><span className="brand-mark"><Feather /></span><span>inspire<span>always</span></span></Link>
        <nav><Link href="/"><ArrowLeft /> К ленте</Link><a href="/account">Мой профиль</a></nav>
      </header>

      {profile.isPending ? <div className="public-profile-loading" aria-busy="true"><div /><span /><span /></div> : null}
      {profile.isError ? (
        <div className="public-profile-error" role="alert"><RefreshCw /><h1>Профиль автора недоступен</h1><p>{profile.error instanceof Error ? profile.error.message : "Попробуй ещё раз."}</p><button className="primary-action" onClick={() => profile.refetch()}>Повторить</button></div>
      ) : null}

      {profile.data ? (
        <>
          <section className="public-creator-hero">
            <div className="public-creator-avatar">{initials(profile.data.displayName)}</div>
            <div className="public-creator-identity"><span className="creator-badge"><Check /> Автор</span><h1>{profile.data.displayName}</h1><p>@{profile.data.handle}</p><small><CalendarDays /> На платформе с {new Intl.DateTimeFormat("ru-RU", { month: "long", year: "numeric" }).format(new Date(profile.data.createdAt))}</small></div>
            <div className="public-creator-stat"><strong>{profile.data.statistics.activeSubscribers}</strong><span>подписчиков</span></div>
          </section>

          <div className="public-creator-layout">
            <section className="public-feed-section">
              <div className="public-section-heading"><div><p className="eyebrow">Публикации</p><h2>Лента автора</h2></div><span>Скоро</span></div>
              <div className="public-feed-placeholder"><Feather /><h3>Здесь появятся посты</h3><p>Автор готовит первые публикации. Подпишись на подходящий уровень, чтобы ничего не пропустить.</p></div>
            </section>

            <aside className="public-tiers-section">
              <div className="public-section-heading"><div><p className="eyebrow">Поддержать автора</p><h2>Уровни подписки</h2></div><Layers3 /></div>
              {profile.data.tiers.length === 0 ? <div className="public-tier-empty">Автор пока не добавил уровни подписки.</div> : null}
              <div className="public-tier-list">
                {profile.data.tiers.map((tier) => (
                  <PublicTier
                    key={tier.id}
                    tier={tier}
                    pending={subscription.isPending && subscription.variables === tier.id}
                    result={subscription.data?.tierId === tier.id ? subscription.data.status : null}
                    error={subscription.isError && subscription.variables === tier.id ? subscription.error : null}
                    onSubscribe={() => subscription.mutate(tier.id)}
                  />
                ))}
              </div>
            </aside>
          </div>
        </>
      ) : null}
    </main>
  );
}

function PublicTier({ tier, pending, result, error, onSubscribe }: { tier: SubscriptionTier; pending: boolean; result: "active" | "pendingPayment" | null; error: Error | null; onSubscribe: () => void }) {
  const needsLogin = error instanceof ApiError && error.status === 401;
  return <article className="public-tier-card"><div className="public-tier-price">{formatPrice(tier.monthlyPriceMinor, tier.currency)}{tier.monthlyPriceMinor > 0 ? <small>/ месяц</small> : null}</div><h3>{tier.name}</h3><p>{tier.description || "Поддержка автора и доступ к материалам этого уровня."}</p><span className="public-tier-members"><UsersRound /> {tier.subscriberCount} подписчиков</span>{result ? <div className="subscription-result"><Check /> {result === "active" ? "Подписка активна" : "Подписка создана и ожидает оплаты"}</div> : <button className="primary-action" onClick={onSubscribe} disabled={pending}><LockKeyhole /> {pending ? "Оформляем…" : tier.monthlyPriceMinor === 0 ? "Подписаться бесплатно" : "Оформить подписку"}</button>}{error ? <p className="public-tier-error">{needsLogin ? <>Чтобы подписаться, <a href="/login">войдите в аккаунт</a>.</> : error.message}</p> : null}</article>;
}

function formatPrice(minor: number, currency: string) {
  if (minor === 0) return "Бесплатно";
  return new Intl.NumberFormat("ru-RU", { style: "currency", currency, maximumFractionDigits: 2 }).format(minor / 100);
}

function initials(name: string) {
  return name.split(/\s+/).slice(0, 2).map((part) => part[0]).join("").toUpperCase();
}
