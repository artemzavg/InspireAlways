"use client";

import { ArrowLeft, Check, Feather, Layers3, PenLine, UsersRound } from "lucide-react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { api, ApiError } from "@/lib/api/client";
import { AuthShell } from "./auth-shell";

export function BecomeCreatorScreen() {
  const accountQuery = useQuery({
    queryKey: ["account"],
    queryFn: ({ signal }) => api.account(signal),
    retry: false,
  });
  const creatorQuery = useQuery({
    queryKey: ["creator-dashboard"],
    queryFn: ({ signal }) => api.creatorDashboard(signal),
    enabled: Boolean(accountQuery.data),
    retry: false,
  });
  const activation = useMutation({
    mutationFn: () => api.activateCreator(),
    onSuccess: () => window.location.assign("/account"),
  });
  const canActivate = creatorQuery.error instanceof ApiError
    && (creatorQuery.error.status === 403 || creatorQuery.error.status === 404);

  return (
    <AuthShell>
      <a className="creator-confirm-back" href="/account"><ArrowLeft /> Вернуться к профилю</a>
      <div className="creator-confirm-heading">
        <span><Feather /></span>
        <p className="eyebrow">Режим автора</p>
        <h1>Стать автором Inspire Always?</h1>
        <p>Профиль получит инструменты для публикации материалов и работы с платным сообществом.</p>
      </div>

      {accountQuery.isPending ? <div className="account-skeleton" aria-busy="true"><div /><span /></div> : null}

      {accountQuery.isError ? (
        <div className="account-error" role="alert">
          <h2>{accountQuery.error instanceof ApiError && accountQuery.error.status === 401 ? "Нужно войти" : "Не удалось загрузить профиль"}</h2>
          <p>{accountQuery.error instanceof Error ? accountQuery.error.message : "Попробуй ещё раз."}</p>
          <a className="primary-action" href="/login">Войти</a>
        </div>
      ) : null}

      {accountQuery.data && creatorQuery.data ? (
        <div className="creator-already-active">
          <span><Check /></span>
          <div><h2>Режим автора уже активен</h2><p>Кнопка «Стать автором» больше не показывается в профиле.</p></div>
          <a className="secondary-action" href="/account">В профиль</a>
        </div>
      ) : null}

      {accountQuery.data && canActivate ? (
        <>
          <section className="creator-benefits" aria-label="Возможности автора">
            <CreatorBenefit icon={<Layers3 />} title="Уровни подписки" text="Создавай варианты поддержки с разной ценой и преимуществами." />
            <CreatorBenefit icon={<PenLine />} title="Публикации" text="Выкладывай открытые и доступные только подписчикам посты." />
            <CreatorBenefit icon={<UsersRound />} title="Своя аудитория" text="Следи за подписчиками и развивай сообщество вокруг своих идей." />
          </section>
          <div className="creator-confirm-actions">
            <button className="primary-action" onClick={() => activation.mutate()} disabled={activation.isPending}>
              <Feather /> {activation.isPending ? "Активируем…" : "Подтвердить и стать автором"}
            </button>
            <a className="secondary-action" href="/account">Пока не сейчас</a>
          </div>
          {activation.isError ? (
            <p className="form-error" role="alert">
              {activation.error instanceof Error ? activation.error.message : "Не удалось активировать режим автора."}
            </p>
          ) : null}
        </>
      ) : null}

      {accountQuery.data && creatorQuery.isError && !canActivate ? (
        <div className="account-error" role="alert">
          <h2>Не удалось проверить режим автора</h2>
          <p>{creatorQuery.error instanceof Error ? creatorQuery.error.message : "Попробуй ещё раз."}</p>
          <button className="primary-action" onClick={() => creatorQuery.refetch()}>Повторить</button>
        </div>
      ) : null}
    </AuthShell>
  );
}

function CreatorBenefit({ icon, title, text }: { icon: React.ReactNode; title: string; text: string }) {
  return <div className="creator-benefit"><span>{icon}</span><div><h2>{title}</h2><p>{text}</p></div></div>;
}
