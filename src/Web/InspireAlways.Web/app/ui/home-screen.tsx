"use client";

import { useQuery } from "@tanstack/react-query";
import {
  Bell,
  Bookmark,
  Check,
  ChevronDown,
  Compass,
  Feather,
  Heart,
  Home,
  LockKeyhole,
  Menu,
  MessageCircle,
  Moon,
  MoreHorizontal,
  PenLine,
  RefreshCw,
  Search,
  Settings,
  Sparkles,
  Sun,
  Users,
  X,
} from "lucide-react";
import { useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import type { Account, CreatorSuggestion, FeedItem } from "@/lib/api/types";

const navItems = [
  { label: "Главная", icon: Home, href: "/", active: true },
  { label: "Обзор", icon: Compass, href: "/discover" },
  { label: "Подписки", icon: Users, href: "/memberships" },
  { label: "Сохранённое", icon: Bookmark, href: "/saved" },
  { label: "Настройки", icon: Settings, href: "/settings" },
];

export function HomeScreen() {
  const [dark, setDark] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  const [feed, setFeed] = useState<"for-you" | "following">("for-you");
  const query = useQuery({
    queryKey: ["home"],
    queryFn: ({ signal }) => api.home(signal),
  });
  const accountQuery = useQuery({
    queryKey: ["account"],
    queryFn: ({ signal }) => api.account(signal),
    retry: false,
  });

  useEffect(() => {
    document.documentElement.dataset.theme = dark ? "dark" : "light";
  }, [dark]);

  return (
    <div className="app-shell">
      <a className="skip-link" href="#feed">Перейти к ленте</a>
      <Header
        dark={dark}
        onTheme={() => setDark((value) => !value)}
        onMenu={() => setMobileOpen(true)}
        notifications={query.data?.unreadNotifications ?? 0}
        account={accountQuery.data}
      />
      <div className="layout">
        <Sidebar />
        <main className="main" id="feed">
          <section className="welcome" aria-labelledby="welcome-title">
            <div>
              <p className="eyebrow"><Sparkles size={14} /> Твоя персональная лента</p>
              <h1 id="welcome-title">
                Доброе утро{query.data ? `, ${query.data.greetingName}` : ""}
              </h1>
              <p>Здесь собраны новые идеи от авторов, которых ты читаешь.</p>
            </div>
            <button className="write-button" type="button">
              <PenLine size={18} /> Создать публикацию
            </button>
          </section>

          <div className="feed-tabs" role="tablist" aria-label="Разделы ленты">
            <button
              className={feed === "for-you" ? "active" : ""}
              onClick={() => setFeed("for-you")}
              role="tab"
              aria-selected={feed === "for-you"}
            >
              Для тебя
            </button>
            <button
              className={feed === "following" ? "active" : ""}
              onClick={() => setFeed("following")}
              role="tab"
              aria-selected={feed === "following"}
            >
              Подписки
            </button>
            <button className="sort-button" type="button">
              Сначала новые <ChevronDown size={15} />
            </button>
          </div>

          {query.isPending ? <FeedSkeleton /> : null}
          {query.isError ? (
            <div className="state-card" role="alert">
              <div className="state-icon"><RefreshCw size={21} /></div>
              <h2>Лента пока не загрузилась</h2>
              <p>Проверь соединение и попробуй ещё раз.</p>
              <button onClick={() => query.refetch()} type="button">Повторить</button>
            </div>
          ) : null}
          {query.data ? (
            <div className="feed-list">
              {query.data.items.map((item) => <PostCard key={item.id} item={item} />)}
            </div>
          ) : null}
        </main>

        <aside className="right-rail" aria-label="Рекомендации">
          <DailyPrompt />
          <section className="suggestions">
            <div className="section-heading">
              <h2>Вам может понравиться</h2>
              <button type="button">Все</button>
            </div>
            {query.isPending ? <SuggestionSkeleton /> : null}
            {query.data?.suggestions.map((creator) => (
              <CreatorRow key={creator.id} creator={creator} />
            ))}
          </section>
          <footer className="mini-footer">
            <Link href="/about">О проекте</Link><Link href="/help">Помощь</Link><Link href="/rules">Правила</Link>
            <span>© 2026 Inspire Always</span>
          </footer>
        </aside>
      </div>

      <MobileNav />
      {mobileOpen ? (
        <div className="mobile-drawer" role="dialog" aria-modal="true" aria-label="Меню">
          <button className="drawer-backdrop" aria-label="Закрыть меню" onClick={() => setMobileOpen(false)} />
          <div className="drawer-panel">
            <div className="drawer-head"><Brand /><button aria-label="Закрыть" onClick={() => setMobileOpen(false)}><X /></button></div>
            <SidebarContent />
          </div>
        </div>
      ) : null}
    </div>
  );
}

function Header({ dark, onTheme, onMenu, notifications, account }: { dark: boolean; onTheme: () => void; onMenu: () => void; notifications: number; account?: Account }) {
  return (
    <header className="topbar">
      <div className="header-inner">
        <button className="menu-button icon-button" onClick={onMenu} aria-label="Открыть меню"><Menu /></button>
        <Brand />
        <label className="search-box">
          <Search size={19} />
          <input type="search" placeholder="Найти автора или публикацию" aria-label="Поиск" />
          <kbd>⌘ K</kbd>
        </label>
        <div className="header-actions">
          <button className="icon-button theme-button" onClick={onTheme} aria-label={dark ? "Включить светлую тему" : "Включить тёмную тему"}>{dark ? <Sun /> : <Moon />}</button>
          {account ? (
            <>
              <button className="icon-button notification-button" aria-label={`Уведомления: ${notifications}`}><Bell />{notifications > 0 ? <span>{notifications}</span> : null}</button>
              <Link className="profile-button" href="/account" aria-label="Открыть свой аккаунт"><Avatar initials={getInitials(account.displayName)} accent="#7657d6" small /><span>{account.displayName}</span><ChevronDown size={15} /></Link>
            </>
          ) : (
            <div className="guest-actions" aria-label="Вход и регистрация">
              <a className="guest-login" href="/login">Войти</a>
              <a className="guest-register" href="/register">Регистрация</a>
            </div>
          )}
        </div>
      </div>
    </header>
  );
}

function Brand() {
  return <Link className="brand" href="/" aria-label="Inspire Always — главная"><span className="brand-mark"><Feather /></span><span>inspire<span>always</span></span></Link>;
}

function Sidebar() {
  return <aside className="sidebar"><SidebarContent /></aside>;
}

function SidebarContent() {
  return (
    <div className="sidebar-content">
      <nav className="side-nav" aria-label="Основная навигация">
        {navItems.map(({ label, icon: Icon, href, active }) => <Link key={label} href={href} className={active ? "active" : ""} aria-current={active ? "page" : undefined}><Icon /><span>{label}</span>{label === "Подписки" ? <b>4</b> : null}</Link>)}
      </nav>
      <div className="creator-card">
        <span className="creator-card-icon"><Sparkles /></span>
        <h2>Делитесь тем, что важно</h2>
        <p>Соберите своё сообщество и получайте поддержку.</p>
        <button type="button">Стать автором</button>
      </div>
    </div>
  );
}

function PostCard({ item }: { item: FeedItem }) {
  const [liked, setLiked] = useState(false);
  const [saved, setSaved] = useState(item.saved ?? false);
  return (
    <article className="post-card">
      <header className="post-author">
        <Avatar initials={item.author.initials} accent={item.author.accent} />
        <div><strong>{item.author.name}{item.author.verified ? <span className="verified" title="Подтверждённый автор"><Check size={10} /></span> : null}</strong><span>{item.author.handle} · {item.publishedAt}</span></div>
        <button className="icon-button" aria-label="Действия с публикацией"><MoreHorizontal /></button>
      </header>
      <div className={`post-visual ${item.visual ?? "violet"}`} aria-hidden="true">
        <span className="orb orb-one" /><span className="orb orb-two" /><span className="visual-lines"><i /><i /><i /></span>
        <span className="visual-label">{item.topic}</span>
      </div>
      <div className="post-body">
        <div className="post-meta"><span>{item.topic}</span><i />{item.access === "members" ? <span className="members"><LockKeyhole size={13} /> Для подписчиков</span> : <span>{item.readTime} чтения</span>}</div>
        <h2>{item.title}</h2>
        <p>{item.excerpt}</p>
        <div className="post-actions">
          <button className={liked ? "selected" : ""} onClick={() => setLiked(!liked)} aria-pressed={liked}><Heart fill={liked ? "currentColor" : "none"} /> {item.reactions + (liked ? 1 : 0)}</button>
          <button><MessageCircle /> {item.comments}</button>
          <button className={`save-action ${saved ? "selected" : ""}`} onClick={() => setSaved(!saved)} aria-pressed={saved} aria-label="Сохранить"><Bookmark fill={saved ? "currentColor" : "none"} /></button>
        </div>
      </div>
    </article>
  );
}

function Avatar({ initials, accent, small = false }: { initials: string; accent: string; small?: boolean }) {
  return <span className={`avatar ${small ? "small" : ""}`} style={{ "--avatar": accent } as React.CSSProperties}>{initials}</span>;
}

function getInitials(name: string) {
  return name.split(/\s+/).slice(0, 2).map((part) => part[0]).join("").toUpperCase();
}

function DailyPrompt() {
  return (
    <section className="daily-prompt">
      <span className="prompt-icon"><Sparkles /></span>
      <p className="eyebrow">Мысль дня</p>
      <blockquote>«Творчество — это не редкий дар. Это привычка замечать.»</blockquote>
      <p className="prompt-author">— Рик Рубин</p>
      <div className="prompt-progress"><span /><i /><i /></div>
    </section>
  );
}

function CreatorRow({ creator }: { creator: CreatorSuggestion }) {
  const [following, setFollowing] = useState(false);
  return (
    <div className="creator-row">
      <Avatar initials={creator.initials} accent={creator.accent} small />
      <div><strong>{creator.name}{creator.verified ? <span className="verified"><Check size={9} /></span> : null}</strong><span>{creator.specialty}</span><small>{creator.followers} читателей</small></div>
      <button className={following ? "following" : ""} onClick={() => setFollowing(!following)}>{following ? "Читаю" : "+ Читать"}</button>
    </div>
  );
}

function FeedSkeleton() {
  return <div className="feed-list" aria-label="Загрузка ленты" aria-busy="true">{[1, 2].map((item) => <div className="post-card skeleton-card" key={item}><div className="skeleton-row"><i /><span /></div><div className="skeleton-visual" /><div className="skeleton-copy"><span /><strong /><span /><span /></div></div>)}</div>;
}

function SuggestionSkeleton() {
  return <div className="suggestion-skeleton" aria-hidden="true"><i /><span /><button /></div>;
}

function MobileNav() {
  return <nav className="mobile-nav" aria-label="Мобильная навигация">{navItems.slice(0, 4).map(({ label, icon: Icon, href, active }) => <Link key={label} href={href} className={active ? "active" : ""}><Icon /><span>{label}</span></Link>)}</nav>;
}
