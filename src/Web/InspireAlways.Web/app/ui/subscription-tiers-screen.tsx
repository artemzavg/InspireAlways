"use client";

import { ArrowLeft, BadgeDollarSign, Layers3, Plus, RefreshCw, UsersRound } from "lucide-react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { api, ApiError } from "@/lib/api/client";
import type { SubscriptionTier } from "@/lib/api/types";
import { AuthShell } from "./auth-shell";

export function SubscriptionTiersScreen() {
  const queryClient = useQueryClient();
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [price, setPrice] = useState("0");
  const [currency, setCurrency] = useState("RUB");
  const [validationError, setValidationError] = useState<string | null>(null);
  const dashboard = useQuery({
    queryKey: ["creator-dashboard"],
    queryFn: ({ signal }) => api.creatorDashboard(signal),
    retry: false,
  });
  const createTier = useMutation({
    mutationFn: api.createSubscriptionTier,
    onSuccess: async () => {
      setName("");
      setDescription("");
      setPrice("0");
      setValidationError(null);
      await queryClient.invalidateQueries({ queryKey: ["creator-dashboard"] });
    },
  });

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const numericPrice = Number(price.replace(",", "."));
    if (!Number.isFinite(numericPrice) || numericPrice < 0 || numericPrice > 1_000_000) {
      setValidationError("Укажите стоимость от 0 до 1 000 000.");
      return;
    }

    setValidationError(null);
    createTier.mutate({
      name,
      description: description || undefined,
      monthlyPriceMinor: Math.round(numericPrice * 100),
      currency,
    });
  }

  return (
    <AuthShell>
      <a className="creator-confirm-back" href="/account"><ArrowLeft /> Вернуться в профиль</a>
      <div className="tier-management-heading">
        <div><p className="eyebrow">Кабинет автора</p><h1>Уровни подписки</h1><p>Создавай столько вариантов поддержки, сколько нужно твоему сообществу.</p></div>
        <span><Layers3 /></span>
      </div>

      {dashboard.isPending ? <div className="account-skeleton" aria-busy="true"><div /><span /><span /></div> : null}
      {dashboard.isError ? (
        <div className="account-error" role="alert">
          <span><RefreshCw /></span>
          <h2>{dashboard.error instanceof ApiError && dashboard.error.status === 403 ? "Доступно только автору" : "Не удалось загрузить уровни"}</h2>
          <p>{dashboard.error instanceof Error ? dashboard.error.message : "Попробуй ещё раз."}</p>
          <button className="primary-action" onClick={() => dashboard.refetch()}>Повторить</button>
        </div>
      ) : null}

      {dashboard.data ? (
        <div className="tier-management-content">
          <form className="tier-create-form" onSubmit={submit}>
            <div className="tier-form-title"><span><Plus /></span><div><h2>Новый уровень</h2><p>После создания он сразу появится в публичном профиле.</p></div></div>
            <label className="field">
              <span>Название</span>
              <span className="input-wrap"><Layers3 /><input value={name} onChange={(event) => setName(event.target.value)} minLength={1} maxLength={80} placeholder="Например, Близкий круг" required /></span>
            </label>
            <label className="field">
              <span>Описание</span>
              <textarea value={description} onChange={(event) => setDescription(event.target.value)} maxLength={500} placeholder="Что получат подписчики этого уровня?" />
            </label>
            <div className="tier-price-grid">
              <label className="field">
                <span>Стоимость в месяц</span>
                <span className="input-wrap"><BadgeDollarSign /><input value={price} onChange={(event) => setPrice(event.target.value)} inputMode="decimal" placeholder="0" required /></span>
                <small>Укажи 0, чтобы сделать уровень бесплатным.</small>
              </label>
              <label className="field">
                <span>Валюта</span>
                <select value={currency} onChange={(event) => setCurrency(event.target.value)}><option value="RUB">RUB</option><option value="USD">USD</option><option value="EUR">EUR</option></select>
              </label>
            </div>
            {validationError ? <p className="form-error" role="alert">{validationError}</p> : null}
            {createTier.isError ? <p className="form-error" role="alert">{readError(createTier.error)}</p> : null}
            <button className="primary-action" type="submit" disabled={createTier.isPending}><Plus /> {createTier.isPending ? "Создаём…" : "Создать уровень"}</button>
          </form>

          <section className="tier-list-section">
            <div className="tier-list-heading"><div><p className="eyebrow">Твои предложения</p><h2>Доступные уровни</h2></div><span><UsersRound /> {dashboard.data.tiers.length}</span></div>
            {dashboard.data.tiers.length === 0 ? (
              <div className="tier-empty"><Layers3 /><h3>Уровней пока нет</h3><p>Создай первый бесплатный или платный вариант подписки.</p></div>
            ) : (
              <div className="tier-management-list">{dashboard.data.tiers.map((tier) => <ManagedTier key={tier.id} tier={tier} />)}</div>
            )}
          </section>
        </div>
      ) : null}
    </AuthShell>
  );
}

function ManagedTier({ tier }: { tier: SubscriptionTier }) {
  return <article className="managed-tier"><div><span className="managed-tier-status">Опубликован</span><h3>{tier.name}</h3><p>{tier.description || "Без дополнительного описания"}</p></div><div className="managed-tier-meta"><strong>{formatPrice(tier.monthlyPriceMinor, tier.currency)}</strong><span><UsersRound /> {tier.subscriberCount}</span></div></article>;
}

function formatPrice(minor: number, currency: string) {
  if (minor === 0) return "Бесплатно";
  return new Intl.NumberFormat("ru-RU", { style: "currency", currency, maximumFractionDigits: 2 }).format(minor / 100);
}

function readError(error: unknown) {
  if (error instanceof ApiError) {
    return Object.values(error.problem?.errors ?? {}).flat()[0] ?? error.message;
  }
  return "Не удалось создать уровень подписки.";
}
