"use client";

import { ArrowRight, CheckCircle2, MailCheck, RefreshCw } from "lucide-react";
import { useState, type FormEvent } from "react";
import { api, ApiError } from "@/lib/api/client";
import { AuthShell } from "./auth-shell";

export function VerifyEmailScreen({
  initialAccountId = "",
  initialCode = "",
}: {
  initialAccountId?: string;
  initialCode?: string;
}) {
  const [accountId] = useState(initialAccountId);
  const [code, setCode] = useState(initialCode);
  const [submitting, setSubmitting] = useState(false);
  const [resending, setResending] = useState(false);
  const [verified, setVerified] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await api.verifyEmail(accountId, code);
      setVerified(true);
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : "Не удалось подтвердить email.");
    } finally {
      setSubmitting(false);
    }
  }

  async function resend() {
    setError(null);
    setNotice(null);
    setResending(true);
    try {
      await api.resendVerification(accountId);
      setNotice("Новый код создан. Для локальной разработки он появился в логе Account API.");
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : "Не удалось выпустить новый код.");
    } finally {
      setResending(false);
    }
  }

  if (verified) {
    return (
      <AuthShell>
        <div className="verification-success">
          <span><CheckCircle2 /></span>
          <p className="eyebrow">Готово</p>
          <h1>Email подтверждён</h1>
          <p>Аккаунт активирован. Теперь можно войти и продолжить знакомство с Inspire Always.</p>
          <a className="primary-action" href="/login">Перейти ко входу <ArrowRight /></a>
        </div>
      </AuthShell>
    );
  }

  return (
    <AuthShell>
      <div className="auth-title verification-title">
        <span className="verification-icon"><MailCheck /></span>
        <p className="eyebrow">Последний шаг</p>
        <h1>Подтверди email</h1>
        <p>Введи шестизначный код. Пока отправка писем заменена локальной записью в логе Account API.</p>
      </div>
      {accountId ? (
        <form className="auth-form verification-form" onSubmit={submit}>
          <label className="field">
            <span>Код подтверждения</span>
            <span className="input-wrap code-input"><input value={code} onChange={(event) => setCode(event.target.value.replace(/\D/g, "").slice(0, 6))} inputMode="numeric" autoComplete="one-time-code" pattern="[0-9]{6}" maxLength={6} placeholder="000000" aria-label="Шестизначный код" required /></span>
          </label>
          {notice ? <p className="form-notice" role="status">{notice}</p> : null}
          {error ? <p className="form-error" role="alert">{error}</p> : null}
          <button className="primary-action" type="submit" disabled={submitting || code.length !== 6}>{submitting ? "Проверяем…" : <>Подтвердить <ArrowRight /></>}</button>
          <button className="secondary-action" type="button" onClick={resend} disabled={resending}><RefreshCw /> {resending ? "Создаём новый код…" : "Получить новый код"}</button>
        </form>
      ) : (
        <div className="form-error" role="alert">В ссылке нет идентификатора аккаунта. <a href="/register">Вернуться к регистрации</a>.</div>
      )}
      <p className="auth-switch"><a href="/login">Вернуться ко входу</a></p>
    </AuthShell>
  );
}
