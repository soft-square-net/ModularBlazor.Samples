// The newsroom flow, end to end, on the SeoFlow playground (README.md):
//   DynamicFields: a post kind of the suite's own → Content: the writer writes a story (Act as), the desk publishes it →
//   ContentDesigner: the writer arranges and publishes its design → Module.Site: the public pages, in English and in
//   Arabic (right to left), and their AMP pages.
// The public pages are checked for their head (title, canonical, description, hreflang, amphtml), their body, their
// JSON-LD, the official AMP validator and axe-core (a serious or critical violation fails).
//
// The steps run in order on one browser page: the client keeps its sign-in in the page's session storage.

import { test, expect, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import * as env from '../lib/env.ts';
import * as flow from '../lib/newsroom.ts';
import * as ui from '../lib/ui.ts';
import { claims } from '../lib/auth.ts';
import { uploadLeadImage } from '../lib/image.ts';
import { validateAmp } from '../lib/amp.ts';
import type { Api } from '../lib/api.ts';

test.describe.configure({ mode: 'serial' });

let page: Page;
let admin: { api: Api; token: string };
let writerId: string;
let postId: number;
const story = flow.newStory();
const paths: Record<'en' | 'ar', string> = { en: '', ar: '' };

test.beforeAll(async ({ browser }) => {
  // From a context of its own: axe-core's Playwright runner needs one.
  page = await (await browser.newContext({ locale: 'en-US' })).newPage();
  admin = await flow.admin();
});

test.afterAll(async () => {
  await page?.context().close();
});

test('the desk signs in, and the tenant is ready for the flow', async () => {
  await ui.signInAsAdmin(page);
  ({ writerId } = await flow.prepareTenant(admin.api));
});

test('DynamicFields: a post kind of its own, listed on the Fields page', async () => {
  await flow.ensurePostKind(admin.api);
  const kinds = await admin.api.get('/api/content/kinds');
  expect(kinds.find((k: any) => k.key === flow.kindKey)).toMatchObject({ urlPrefix: flow.kindPrefix, schemaType: 'NewsArticle' });

  await ui.open(page, 'dynamicfields');
  await page.getByLabel('Search', { exact: true }).fill(flow.kindKey);
  await page.getByRole('button', { name: 'Search', exact: true }).click();
  await expect(page.getByRole('row').filter({ hasText: flow.kindKey })).toContainText('Smoke story');
});

test('Content: the writer writes the story (Act as), the desk publishes it', async () => {
  const image = await uploadLeadImage(admin.api, `harbor-${story.stamp}.png`);
  const writer = await flow.actAs(admin.api, admin.token, writerId, 'e2e smoke: write the story as the writer');
  try {
    postId = await flow.writePost(writer.api, story, image);
  } finally {
    await writer.end();
  }
  const published = await flow.reviewAndPublish(admin.api, String(claims(admin.token).sub), postId);
  expect(published.state).toBe('Published');
});

test('ContentDesigner: the writer arranges the design and publishes it (Act as)', async () => {
  const writer = await flow.actAs(admin.api, admin.token, writerId, 'e2e smoke: arrange the story as the writer');
  try {
    const design = await flow.arrangeAndPublishDesign(writer.api, postId);
    expect(design.published).toBeTruthy();
  } finally {
    await writer.end();
  }
  paths.en = await flow.publicPath(admin.api, postId, 'en');
  paths.ar = await flow.publicPath(admin.api, postId, 'ar');
});

test('the writer sees the post and its design in the browser (Act as)', async () => {
  await ui.actAs(page, env.writerName, 'e2e smoke: check the writer’s pages');
  try {
    await ui.open(page, `contents/posts/${postId}`);
    await expect(page.getByText('Smoke story').first()).toBeVisible();
    await expect(page.getByText('Published', { exact: true }).first()).toBeVisible();

    await ui.open(page, `contentdesigner/studio/${postId}`);
    await expect(page.getByText(story.en.headline).first()).toBeVisible();
    await expect(page.getByText('published', { exact: true }).first()).toBeVisible();
    await ui.expectNoBlazorError(page);
  } finally {
    await ui.stopActing(page);
  }
});

for (const language of ['en', 'ar'] as const) {
  test.describe(`the public page in ${language === 'en' ? 'English' : 'Arabic'}`, () => {
    const text = () => story[language];
    const url = () => env.site + paths[language];
    const ampUrl = () => env.site + '/amp' + paths[language];

    test('head: title, description, canonical, hreflang, amphtml', async () => {
      // On a new tenant the first step has just turned AMP on in Seo's policy. Module.Site keeps Seo's settings up to
      // Site:CacheSeconds (60 s by default), and until then it serves pages without the amphtml link, as documented. So
      // wait for the link a little longer than that cache before checking the rest of the head.
      await expect(async () => {
        const response = await page.goto(url());
        expect(response?.status()).toBe(200);
        await expect(page.locator('head link[rel=amphtml]')).toHaveCount(1, { timeout: 1000 });
      }).toPass({ timeout: 90_000, intervals: [5_000] });
      await expect(page.locator('html')).toHaveAttribute('lang', language);
      await expect(page.locator('html')).toHaveAttribute('dir', language === 'ar' ? 'rtl' : 'ltr');
      await expect(page).toHaveTitle(new RegExp(escape(text().headline)));
      await expect(page.locator('head meta[name=description]')).toHaveAttribute('content', text().description);
      await expect(page.locator('head link[rel=canonical]')).toHaveCount(1);
      await expect(page.locator('head link[rel=canonical]')).toHaveAttribute('href', url());
      await expect(page.locator('head link[rel=alternate][hreflang=en]')).toHaveAttribute('href', env.site + paths.en);
      await expect(page.locator('head link[rel=alternate][hreflang=ar]')).toHaveAttribute('href', env.site + paths.ar);
      await expect(page.locator('head link[rel=alternate][hreflang=x-default]')).toHaveCount(1);
      await expect(page.locator('head link[rel=amphtml]')).toHaveAttribute('href', ampUrl());
      await expect(page.locator('head meta[property="og:title"]')).toHaveAttribute('content', new RegExp(escape(text().headline)));
      expect(await page.locator('head meta[name=robots]').getAttribute('content')).not.toMatch(/noindex/);
    });

    test('body: one h1 with the headline, the story text, the lead image with its alternative text', async () => {
      await page.goto(url());
      await expect(page.locator('h1')).toHaveCount(1);
      await expect(page.locator('h1')).toContainText(text().headline);
      await expect(page.locator('body')).toContainText(text().body.slice(0, 40));
      const images = page.locator('main img, article img, body img');
      expect(await images.count()).toBeGreaterThan(0);
      for (const img of await images.all()) expect(await img.getAttribute('alt')).toBeTruthy();
    });

    /** The JSON-LD nodes of a page's source: the page has exactly one script, in its head, and it parses. */
    function ldNodes(source: string) {
      const head = source.slice(0, source.search(/<\/head>/i));
      const blocks = [...source.matchAll(/<script type="application\/ld\+json">([\s\S]*?)<\/script>/g)].map((m) => m[1]);
      expect(blocks.length, 'one JSON-LD script on the page').toBe(1);
      expect(head, 'the JSON-LD script is in the head').toContain('application/ld+json');
      const parsed = JSON.parse(blocks[0]); // throws on invalid JSON
      expect(String(parsed['@context'])).toMatch(/schema\.org/);
      return { raw: blocks[0], nodes: (parsed['@graph'] ?? [parsed]) as any[] };
    }

    test('JSON-LD: one valid script in the head, a NewsArticle that matches the page, and its trail', async () => {
      const response = await page.goto(url());
      const { raw, nodes } = ldNodes(await response!.text());
      const article = nodes.find((n: any) => n['@type'] === 'NewsArticle');
      expect(article, `a NewsArticle in ${JSON.stringify(nodes).slice(0, 500)}`).toBeTruthy();
      expect(article.headline).toBe(text().headline);
      expect(article.description).toBe(text().description);
      expect(article.url).toBe(url());
      expect(article.datePublished).toBeTruthy();
      expect(article.image).toBeTruthy();
      expect(JSON.stringify(article.author)).toContain('Smoke Desk');
      expect(article.inLanguage).toBe(language);
      const trail = nodes.find((n: any) => n['@type'] === 'BreadcrumbList');
      expect(trail, 'a BreadcrumbList').toBeTruthy();
      expect(trail.itemListElement.at(-1).item).toBe(url());
      // Nothing empty is written, and the text is the letters, not \u escapes (the headline is Arabic on the Arabic page).
      expect(raw).not.toMatch(/:(null|""|\[\]|\{\})/);
      expect(raw).not.toMatch(/\\u06[0-9a-f]{2}/i);
      expect(raw).not.toContain('<');
    });

    test('JSON-LD on the AMP page: the same one script in its head', async () => {
      await page.route('https://cdn.ampproject.org/**', (route) => route.abort());
      const response = await page.goto(ampUrl());
      await page.unroute('https://cdn.ampproject.org/**');
      const { nodes } = ldNodes(await response!.text());
      const article = nodes.find((n: any) => n['@type'] === 'NewsArticle');
      expect(article, 'a NewsArticle on the AMP page').toBeTruthy();
      expect(article.headline).toBe(text().headline);
      expect(article.url).toBe(url()); // the web page's address, not the AMP page's
      expect(nodes.some((n: any) => n['@type'] === 'BreadcrumbList')).toBe(true);
    });

    test('accessibility: no serious or critical axe-core violation', async () => {
      await page.goto(url());
      const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
      const blocking = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
      expect(blocking.map((v) => `${v.impact} ${v.id}: ${v.help} (${v.nodes.map((n) => n.target.join(' ')).slice(0, 3).join(', ')})`)).toEqual([]);
    });

    test('AMP: the AMP page passes the official validator', async () => {
      // Through the browser, which resolves *.localhost on every OS; the body as served, before the AMP runtime (not
      // loaded here) would change the document.
      await page.route('https://cdn.ampproject.org/**', (route) => route.abort());
      const response = await page.goto(ampUrl());
      await page.unroute('https://cdn.ampproject.org/**');
      expect(response?.status()).toBe(200);
      const html = await response!.text();
      expect(html).toMatch(/<html[^>]*\s(amp|⚡)[\s>=]/);
      const result = await validateAmp(ampUrl(), html);
      expect(result.errors.filter((e) => e.severity === 'ERROR').map((e) => `${e.line}:${e.col} ${e.message} [${e.code}]`)).toEqual([]);
      expect(result.status).toBe('PASS');
    });
  });
}

function escape(s: string) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}
