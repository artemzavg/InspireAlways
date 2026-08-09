import { Feather, Sparkles } from "lucide-react";
import Link from "next/link";

export function AuthShell({ children }: { children: React.ReactNode }) {
  return (
    <main className="auth-shell">
      <div className="auth-orb auth-orb-one" aria-hidden="true" />
      <div className="auth-orb auth-orb-two" aria-hidden="true" />
      <header className="auth-header">
        <Link className="brand" href="/" aria-label="Inspire Always — главная">
          <span className="brand-mark"><Feather /></span>
          <span>inspire<span>always</span></span>
        </Link>
        <Link className="auth-home-link" href="/">Вернуться к ленте</Link>
      </header>
      <section className="auth-card">
        <aside className="auth-story">
          <span className="auth-story-icon"><Sparkles /></span>
          <p className="eyebrow">Твоё пространство</p>
          <h2>Будь ближе к тем, кто вдохновляет.</h2>
          <p>
            Подписывайся на авторов, сохраняй важные идеи и создавай своё
            сообщество без лишнего шума.
          </p>
          <blockquote>«Начни с того, что хочется видеть в мире чаще.»</blockquote>
        </aside>
        <div className="auth-panel">{children}</div>
      </section>
      <footer className="auth-footer">© 2026 Inspire Always · Пространство для творчества</footer>
    </main>
  );
}
