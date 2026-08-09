"use client";

import { ArrowRight, AtSign, Eye, EyeOff, LockKeyhole, Mail, UserRound } from "lucide-react";
import { useRef, useState, type FormEvent } from "react";
import { api, ApiError } from "@/lib/api/client";
import { AuthShell } from "./auth-shell";

export function RegisterScreen() {
  const [passwordVisible, setPasswordVisible] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const submittingRef = useRef(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (submittingRef.current) {
      return;
    }

    submittingRef.current = true;
    setError(null);
    const form = new FormData(event.currentTarget);
    const password = String(form.get("password") ?? "");
    const confirmation = String(form.get("passwordConfirmation") ?? "");
    if (password !== confirmation) {
      setError("Пароли не совпадают.");
      submittingRef.current = false;
      return;
    }

    setSubmitting(true);
    try {
      const response = await api.register({
        displayName: String(form.get("displayName") ?? ""),
        handle: String(form.get("handle") ?? ""),
        email: String(form.get("email") ?? ""),
        password,
        locale: "ru-RU",
        timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone || "Europe/Moscow",
      });
      window.location.assign(`/verify-email?accountId=${encodeURIComponent(response.accountId)}`);
    } catch (caught) {
      setError(readError(caught));
    } finally {
      submittingRef.current = false;
      setSubmitting(false);
    }
  }

  return (
    <AuthShell>
      <div className="auth-title">
        <p className="eyebrow">Новый аккаунт</p>
        <h1>Создай своё пространство</h1>
        <p>Пара минут — и можно собирать вдохновение в одном месте.</p>
      </div>
      <form className="auth-form" onSubmit={submit}>
        <div className="field-grid">
          <label className="field">
            <span>Как тебя называть</span>
            <span className="input-wrap"><UserRound /><input name="displayName" autoComplete="name" minLength={2} maxLength={80} placeholder="Алексей" required /></span>
          </label>
          <label className="field">
            <span>Имя пользователя</span>
            <span className="input-wrap"><AtSign /><input name="handle" autoComplete="username" pattern="[A-Za-z0-9._]{3,30}" placeholder="alex.creates" required /></span>
          </label>
        </div>
        <label className="field">
          <span>Email</span>
          <span className="input-wrap"><Mail /><input name="email" type="email" autoComplete="email" maxLength={254} placeholder="you@example.com" required /></span>
        </label>
        <label className="field">
          <span>Пароль</span>
          <span className="input-wrap"><LockKeyhole /><input name="password" type={passwordVisible ? "text" : "password"} autoComplete="new-password" minLength={10} maxLength={128} placeholder="Не менее 10 символов" required /><button type="button" onClick={() => setPasswordVisible((value) => !value)} aria-label={passwordVisible ? "Скрыть пароль" : "Показать пароль"}>{passwordVisible ? <EyeOff /> : <Eye />}</button></span>
          <small>Строчная и заглавная буквы, а также цифра.</small>
        </label>
        <label className="field">
          <span>Повтори пароль</span>
          <span className="input-wrap"><LockKeyhole /><input name="passwordConfirmation" type={passwordVisible ? "text" : "password"} autoComplete="new-password" minLength={10} maxLength={128} required /></span>
        </label>
        <label className="check-field">
          <input type="checkbox" required />
          <span>Я принимаю <a href="/rules">правила сервиса</a> и политику конфиденциальности.</span>
        </label>
        {error ? <p className="form-error" role="alert">{error}</p> : null}
        <button className="primary-action" type="submit" disabled={submitting}>
          {submitting ? "Создаём аккаунт…" : <>Создать аккаунт <ArrowRight /></>}
        </button>
      </form>
      <p className="auth-switch">Уже есть аккаунт? <a href="/login">Войти</a></p>
    </AuthShell>
  );
}

function readError(error: unknown): string {
  if (error instanceof ApiError) {
    const firstValidationError = Object.values(error.problem?.errors ?? {}).flat()[0];
    return firstValidationError ?? error.message;
  }
  return "Не удалось создать аккаунт. Попробуй ещё раз.";
}
