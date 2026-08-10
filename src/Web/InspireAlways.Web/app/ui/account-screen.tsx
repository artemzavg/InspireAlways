"use client";

import { CalendarDays, Check, Clock3, ExternalLink, Feather, Globe2, Layers3, LogOut, Mail, RefreshCw, UserRound } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { api, ApiError } from "@/lib/api/client";
import { AuthShell } from "./auth-shell";

export function AccountScreen() {
  const [loggingOut, setLoggingOut] = useState(false);
  const query = useQuery({ queryKey: ["account"], queryFn: ({ signal }) => api.account(signal), retry: false });
  const creatorQuery = useQuery({
    queryKey: ["creator-dashboard"],
    queryFn: ({ signal }) => api.creatorDashboard(signal),
    enabled: Boolean(query.data),
    retry: false,
  });
  const canBecomeCreator = creatorQuery.error instanceof ApiError
    && (creatorQuery.error.status === 403 || creatorQuery.error.status === 404);

  async function logout() {
    setLoggingOut(true);
    try {
      await api.logout();
    } finally {
      window.location.assign("/login");
    }
  }

  return (
    <AuthShell>
      <div className="account-heading">
        <div>
          <p className="eyebrow">Личный кабинет</p>
          <h1>Твой аккаунт</h1>
        </div>
        {query.data ? <button className="logout-button" onClick={logout} disabled={loggingOut}><LogOut /> {loggingOut ? "Выходим…" : "Выйти"}</button> : null}
      </div>
      {query.isPending ? <AccountSkeleton /> : null}
      {query.isError ? (
        <div className="account-error" role="alert">
          <span><RefreshCw /></span>
          <h2>{query.error instanceof ApiError && query.error.status === 401 ? "Нужно войти" : "Не удалось загрузить аккаунт"}</h2>
          <p>{query.error instanceof Error ? query.error.message : "Попробуй ещё раз."}</p>
          {query.error instanceof ApiError && query.error.status === 401 ? (
            <div className="account-auth-actions">
              <a className="primary-action" href="/login">Войти</a>
              <a className="secondary-action" href="/register">Создать аккаунт</a>
            </div>
          ) : <button className="primary-action" onClick={() => query.refetch()}>Повторить</button>}
        </div>
      ) : null}
      {query.data ? (
        <div className="account-content">
          <section className="profile-summary">
            <span className="profile-avatar">{initials(query.data.displayName)}</span>
            <div><h2>{query.data.displayName}</h2><p>@{query.data.handle}</p></div>
            <div className="profile-summary-actions">
              <span className="verified-badge"><Check /> Email подтверждён</span>
              {creatorQuery.data ? (
                <span className="creator-badge"><Feather /> Автор</span>
              ) : null}
              {canBecomeCreator ? (
                <a className="primary-action become-creator-action" href="/account/become-creator">
                  <Feather /> Стать автором
                </a>
              ) : null}
            </div>
          </section>
          {creatorQuery.data ? (
            <section className="creator-profile-tools" aria-label="Инструменты автора">
              <div><span><Layers3 /></span><div><h2>Уровни подписки</h2><p>Создавай бесплатные и платные варианты поддержки.</p></div></div>
              <div className="creator-profile-tool-actions">
                <a className="primary-action" href="/creator/tiers">Управлять уровнями</a>
                <a className="secondary-action" href={`/creators/${query.data.id}`}><ExternalLink /> Публичный профиль</a>
              </div>
            </section>
          ) : null}
          <section className="account-details" aria-label="Данные аккаунта">
            <Detail icon={<Mail />} label="Email" value={query.data.email} />
            <Detail icon={<UserRound />} label="Имя пользователя" value={`@${query.data.handle}`} />
            <Detail icon={<Globe2 />} label="Язык" value={query.data.locale} />
            <Detail icon={<Clock3 />} label="Часовой пояс" value={query.data.timeZone} />
            <Detail icon={<CalendarDays />} label="С нами с" value={new Intl.DateTimeFormat("ru-RU", { dateStyle: "long" }).format(new Date(query.data.createdAt))} />
          </section>
        </div>
      ) : null}
    </AuthShell>
  );
}

function Detail({ icon, label, value }: { icon: React.ReactNode; label: string; value: string }) {
  return <div className="account-detail"><span>{icon}</span><div><small>{label}</small><strong>{value}</strong></div></div>;
}

function AccountSkeleton() {
  return <div className="account-skeleton" aria-busy="true"><div /><span /><span /><span /></div>;
}

function initials(name: string) {
  return name.split(/\s+/).slice(0, 2).map((part) => part[0]).join("").toUpperCase();
}
