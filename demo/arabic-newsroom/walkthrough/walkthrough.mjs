// Plays scenes.json in a real browser. Each scene: sign in as the scene's person, open its screen, show an Arabic caption,
// take a screenshot (shots/) and, with --video, write one WebM of the whole run (video/).
//   npm install && npx playwright install chromium     (once; or --channel msedge to use the installed Edge)
//   node walkthrough.mjs [--only intro,org] [--video] [--headed] [--hold 4000] [--channel msedge]
// It signs in with the demo password from ../.data/secrets.json (made by demo.ps1 on this machine); nothing is printed.
import { chromium } from 'playwright';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i < 0 ? d : (process.argv[i + 1]?.startsWith('--') || i + 1 >= process.argv.length ? true : process.argv[i + 1]); };
const GATEWAY = +(arg('gateway', 5180)), APP = `http://localhost:${GATEWAY - 10}`, SITE = `http://alfajr.localhost:${GATEWAY}`, TENANT = 'alfajr';
const hold = +(arg('hold', 3500)), only = arg('only', '') === true ? [] : String(arg('only', '')).split(',').filter(Boolean);
const scenes = JSON.parse(fs.readFileSync(path.join(here, '..', 'scenes.json'), 'utf8'));
const state = fs.existsSync(path.join(here, '..', 'state.json')) ? JSON.parse(fs.readFileSync(path.join(here, '..', 'state.json'), 'utf8').replace(/^\uFEFF/, '')) : null;
const password = JSON.parse(fs.readFileSync(path.join(here, '..', '.data', 'secrets.json'), 'utf8').replace(/^\uFEFF/, '')).password;

const browser = await chromium.launch({ headless: !arg('headed', false), channel: arg('channel', undefined) || undefined });
const ctxOpts = { viewport: { width: 1366, height: 820 }, locale: 'ar-EG' };
if (arg('video', false)) ctxOpts.recordVideo = { dir: path.join(here, 'video'), size: { width: 1366, height: 820 } };
const context = await browser.newContext(ctxOpts);
context.setDefaultTimeout(30000);
const page = await context.newPage();
fs.mkdirSync(path.join(here, 'shots'), { recursive: true });

async function caption(text) {
  await page.evaluate(t => {
    let el = document.getElementById('demo-caption');
    if (!el) {
      el = document.createElement('div'); el.id = 'demo-caption';
      el.style.cssText = 'position:fixed;left:0;right:0;bottom:0;z-index:2147483647;background:rgba(10,19,34,.93);color:#fff;font:600 20px/1.5 Segoe UI,Tahoma,sans-serif;padding:10px 20px;text-align:center;direction:rtl;pointer-events:none';
      document.documentElement.appendChild(el);
    }
    el.textContent = t;
  }, text).catch(() => {});
}
page.on('load', () => { if (page._cap) caption(page._cap).catch(() => {}); });

let signedAs = null;
async function signIn(who) {
  if (signedAs === who) return;
  await context.clearCookies();
  // The client keeps its tokens in browser storage: empty it too, or /login shows the previous person as signed in.
  await page.goto(APP + '/', { waitUntil: 'domcontentloaded' }).catch(() => {});
  await page.evaluate(() => { localStorage.clear(); sessionStorage.clear(); }).catch(() => {});
  await page.goto(APP + '/login', { waitUntil: 'domcontentloaded' });
  // The client asks for the organisation first, then redirects to the identity service's sign-in page.
  const tenant = page.locator('form input[type="text"], form input:not([type])').first();
  await tenant.waitFor({ timeout: 45000 });
  await tenant.fill(TENANT); await page.locator('form button[type="submit"]').click();
  const email = page.locator('input[name="Email"]');
  await email.waitFor({ timeout: 45000 });
  await email.fill(`${who === 'alfajr-admin' ? 'alfajr-admin' : who}@modular.local`);
  await page.locator('input[name="Password"]').fill(password);
  await page.locator('button[type="submit"], input[type="submit"]').first().click();
  await page.waitForURL(u => u.origin === APP, { timeout: 60000 });
  signedAs = who;
}
const urlOf = p => p.startsWith('site:') ? SITE + p.slice(5).replace('{story}', state?.siteStories?.[0]?.path ?? '/ar/')
  : APP + p.replace('{post}', state?.publicStories?.[0]?.postId ?? '').replace('{locked}', state?.locked?.postId ?? '');

const results = [];
for (const s of scenes) {
  if (only.length && !only.includes(s.id)) continue;
  const row = { id: s.id, who: s.who, path: s.path, ok: false, note: '' };
  try {
    if (!s.path.startsWith('site:')) await signIn(s.who);
    page._cap = `${s.title.ar} — ${s.who}`;
    if (s.path.startsWith('/contentdesigner/')) {
      // Opened straight from the address bar, the studio cannot find DynamicFields' rendering assembly (client modules load it
      // lazily): visit the Fields page first, then move to the studio inside the app. See the troubleshooting page.
      await page.goto(APP + '/dynamicfields', { waitUntil: 'domcontentloaded' });
      await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
      await page.waitForTimeout(1500);
      await page.getByRole('link', { name: 'مصمم المحتوى' }).first().click();   // loads the module's routes
      await page.waitForTimeout(3000);
      await page.evaluate(u => { history.pushState({}, '', u); dispatchEvent(new PopStateEvent('popstate')); }, urlOf(s.path).replace(APP, ''));
      await page.waitForTimeout(6000);
    } else await page.goto(urlOf(s.path), { waitUntil: 'domcontentloaded' });
    await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
    await caption(page._cap);
    await page.waitForTimeout(hold);
    await page.screenshot({ path: path.join(here, 'shots', `${String(results.length + 1).padStart(2, '0')}-${s.id}.png`) });
    row.ok = true; row.title = await page.title();
  } catch (e) { row.note = String(e.message).split('\n')[0]; }
  results.push(row);
  console.log((row.ok ? 'ok  ' : 'FAIL') + ' ' + s.id + ' ' + (row.note || ''));
}
await context.close(); await browser.close();
fs.writeFileSync(path.join(here, 'shots', 'results.json'), JSON.stringify(results, null, 1));
process.exitCode = results.every(r => r.ok) ? 0 : 1;
