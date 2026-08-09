"use client";

import { ArrowRight, Eye, EyeOff, LockKeyhole, Mail } from "lucide-react";
import { useState, type FormEvent } from "react";
import { api, ApiError } from "@/lib/api/client";
import { AuthShell } from "./auth-shell";

export function LoginScreen() {
  const [passwordVisible, setPasswordVisible] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [verificationAccountId, setVerificationAccountId] = useState<string | null>(null);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setVerificationAccountId(null);
    const form = new FormData(event.currentTarget);
    setSubmitting(true);
    try {
      await api.login(String(form.get("email") ?? ""), String(form.get("password") ?? ""));
      window.location.assign("/account");
    } catch (caught) {
      if (caught instanceof ApiError) {
        setError(caught.message);
        if (caught.problem?.type?.endsWith("email_not_verified") && caught.problem.accountId) {
          setVerificationAccountId(caught.problem.accountId);
        }
      } else {
        setError("Не удалось войти. Попробуй ещё раз.");
      }
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AuthShell>
      <div className="auth-title">
        <p className="eyebrow">С возвращением</p>
        <h1>Войди в аккаунт</h1>
        <p>Продолжай читать, сохранять и создавать.</p>
      </div>
      <form className="auth-form login-form" onSubmit={submit}>
        <label className="field">
          <span>Email</span>
          <span className="input-wrap"><Mail /><input name="email" type="email" autoComplete="email" placeholder="you@example.com" required /></span>
        </label>
        <label className="field">
          <span className="field-heading"><span>Пароль</span><a href="/help">Забыли пароль?</a></span>
          <span className="input-wrap"><LockKeyhole /><input name="password" type={passwordVisible ? "text" : "password"} autoComplete="current-password" maxLength={128} required /><button type="button" onClick={() => setPasswordVisible((value) => !value)} aria-label={passwordVisible ? "Скрыть пароль" : "Показать пароль"}>{passwordVisible ? <EyeOff /> : <Eye />}</button></span>
        </label>
        {error ? <p className="form-error" role="alert">{error}</p> : null}
        {verificationAccountId ? <a className="inline-action" href={`/verify-email?accountId=${encodeURIComponent(verificationAccountId)}`}>Подтвердить email</a> : null}
        <button className="primary-action" type="submit" disabled={submitting}>
          {submitting ? "Входим…" : <>Войти <ArrowRight /></>}
        </button>
      </form>
      <p className="auth-switch">Нет аккаунта? <a href="/register">Создать</a></p>
    </AuthShell>
  );
}
