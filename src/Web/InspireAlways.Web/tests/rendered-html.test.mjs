import assert from "node:assert/strict";
import test from "node:test";

async function render(path = "/") {
  const workerUrl = new URL("../dist/server/index.js", import.meta.url);
  workerUrl.searchParams.set("test", `${process.pid}-${Date.now()}`);
  const { default: worker } = await import(workerUrl.href);
  return worker.fetch(new Request(`http://localhost${path}`, { headers: { accept: "text/html" } }), {
    ASSETS: { fetch: async () => new Response("Not found", { status: 404 }) },
  }, { waitUntil() {}, passThroughOnException() {} });
}

test("server-renders the Inspire Always application shell", async () => {
  const response = await render();
  assert.equal(response.status, 200);
  const html = await response.text();
  assert.match(html, /<html lang="ru"/i);
  assert.match(html, /<title>Inspire Always/);
  assert.match(html, /Доброе утро/);
  assert.match(html, /Твоя персональная лента/);
  assert.match(html, /href="\/register"[^>]*>Регистрация</);
  assert.doesNotMatch(html, /codex-preview|Your site is taking shape/);
});

test("server-renders account entry routes", async () => {
  const routes = [
    ["/register", /Создай своё пространство/],
    ["/login", /Войди в аккаунт/],
    ["/verify-email?accountId=9de28565-8cf5-4f86-96dc-4cdbfdbba616", /Подтверди email/],
    ["/account", /Твой аккаунт/],
    ["/account/become-creator", /Стать автором Inspire Always/],
    ["/creator/tiers", /Уровни подписки/],
    ["/creators/9de28565-8cf5-4f86-96dc-4cdbfdbba616", /Профиль автора/],
  ];

  for (const [path, expected] of routes) {
    const response = await render(path);
    assert.equal(response.status, 200, path);
    assert.match(await response.text(), expected, path);
  }
});
