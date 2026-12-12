// The newsroom flow through the API, step by step: what the smoke test drives before it opens the public pages.
// Every step can run again on the same playground data (a fixed kind, press and category; a new post per run).

import { Api, eventually } from './api.ts';
import { signIn, exchangeTicket } from './auth.ts';
import * as env from './env.ts';

export const kindKey = 'e2e.smoke-story';
export const kindPrefix = 'smoke-stories';
export const pressId = 'e2e-press';
export const categoryId = 'e2e-world';

/** What the writer may do (samples/SeoFlow/README.md, "People and grants"), written once so Act as lists them. */
const writerGrants = [
  'dynamicfields.read', 'dynamicfields.displays.draft', 'storage.access', 'content.author', 'content.publish', 'content.editor',
  'contentdesigner.read', 'contentdesigner.arrange', 'contentdesigner.publish', 'keywords.read', 'taxonomies.read'
];

export async function admin(): Promise<{ api: Api; token: string }> {
  const token = await signIn(env.devAccount(env.adminEmail));
  return { api: new Api(token), token };
}

/** The tenant set up for the flow: the starter fields, a press and category, AMP on, the site's host, the writer's grants. */
export async function prepareTenant(api: Api): Promise<{ writerId: string }> {
  await api.post('/api/dynamicfields/catalog/starter-fields/install', {});

  if (!(await api.get('/api/content/presses')).some((p: any) => p.id === pressId))
    await api.post('/api/content/presses', { id: pressId, name: 'Smoke Press' });
  if (!(await api.get('/api/content/categories')).some((c: any) => c.id === categoryId))
    await api.post('/api/content/categories', { id: categoryId, pressId, nameEn: 'World', nameAr: 'العالم' });

  // AMP pages and the primary host are the publication's settings in Module.Seo's policy.
  const policy = await api.get('/api/seo/policy');
  if (!policy.publication?.amp || policy.publication?.primaryHost !== new URL(env.site).host) {
    await api.put('/api/seo/policy', {
      basedOn: policy.version, rules: policy.rules, profiles: policy.profiles, linking: policy.linking, site: policy.site,
      publication: { ...policy.publication, amp: true, primaryHost: new URL(env.site).host },
      comment: 'e2e smoke: AMP on, the site host'
    });
  }

  const writerId = (await api.post('/api/identity/users/search', { q: env.writerName })).items?.[0]?.userId;
  if (!writerId) throw new Error(`${env.writerName} is not a member of ${env.tenant}.`);
  const held = new Set((await api.get(`/api/identity/grants?userId=${writerId}`)).map((g: any) => g.permission));
  for (const permission of writerGrants.filter((p) => !held.has(p)))
    await api.post('/api/identity/grants', { userId: writerId, permission, scope: 'tenant' });
  return { writerId };
}

/** DynamicFields: the smoke kind, a NewsArticle post field of its own (made from the starter News field), published. */
export async function ensurePostKind(api: Api): Promise<{ created: boolean }> {
  const existing = await api.send('GET', `/api/dynamicfields/fields/${kindKey}`, undefined, { allow: [404] });
  if (existing.status === 200 && existing.json.latestVersion) return { created: false };
  if (existing.status === 404) {
    const news = await api.get('/api/dynamicfields/fields/post.news');
    await api.post('/api/dynamicfields/fields', {
      key: kindKey,
      draft: { ...news.draft, title: 'Smoke story', description: 'A news story kind made by the end-to-end smoke suite.', urlPrefix: kindPrefix }
    });
  }
  const draft = await api.get(`/api/dynamicfields/fields/${kindKey}`);
  await api.post(`/api/dynamicfields/fields/${kindKey}/publish`, { version: draft.version });
  return { created: true };
}

/** Act as (Module.Impersonation): a session for the member, its ticket exchanged for their token. */
export async function actAs(api: Api, ownToken: string, targetUserId: string, reason: string): Promise<{ api: Api; end: () => Promise<void> }> {
  const session = await api.post('/api/impersonation/sessions', { targetUserId, reason, minutes: 15 });
  const { ticket } = await api.post(`/api/impersonation/sessions/${session.id}/ticket`);
  const token = await exchangeTicket(ownToken, ticket);
  return { api: new Api(token), end: () => api.post(`/api/impersonation/sessions/${session.id}/end`).then(() => undefined) };
}

export interface Story {
  stamp: string;
  en: { headline: string; description: string; body: string; slug: string };
  ar: { headline: string; description: string; body: string; slug: string };
}

/** A new story per run: the stamp keeps titles and addresses unique on a reused playground. */
export function newStory(): Story {
  const stamp = new Date().toISOString().replace(/\D/g, '').slice(0, 14);
  const words = (s: string, n: number) => Array.from({ length: n }, () => s).join(' ');
  return {
    stamp,
    en: {
      headline: `Harbor reopens after the storm ${stamp}`,
      description: 'The city harbor reopened on Monday after a week of repairs to the sea wall, the port authority said.',
      body: `The harbor reopened to ships on Monday morning. ${words('Crews repaired the sea wall and cleared the channel before the first ferry arrived.', 14)}`,
      slug: `harbor-reopens-${stamp}`
    },
    ar: {
      headline: `إعادة فتح الميناء بعد العاصفة ${stamp}`,
      description: 'أعيد فتح ميناء المدينة يوم الاثنين بعد أسبوع من إصلاح الحاجز البحري، بحسب سلطة الميناء.',
      body: `أعيد فتح الميناء أمام السفن صباح الاثنين. ${words('أصلحت الطواقم الحاجز البحري ونظفت القناة قبل وصول أول عبارة.', 14)}`,
      slug: `harbor-reopens-ar-${stamp}`
    }
  };
}

const post = (api: Api, id: number) => api.get(`/api/content/posts/${id}`);

/** Content, as the writer: the post, its values, its addresses and its Arabic translation; then submitted. */
export async function writePost(writer: Api, story: Story, imageId: string): Promise<number> {
  let p = await writer.post('/api/content/posts', { categoryId, title: story.en.headline, postKind: kindKey, body: story.en.body });
  const id: number = p.id;
  p = await writer.put(`/api/content/posts/${id}/root`, {
    version: p.version, fieldVersion: p.schemaVersion,
    content: {
      ...p.document.content,
      headline: story.en.headline,
      description: story.en.description,
      image: imageId,
      imageAlt: 'The harbor under a clear sky, with the sea wall repaired',
      author: ['Smoke Desk'],
      datePublished: new Date().toISOString()
    }
  });
  p = await post(writer, id);
  await writer.put(`/api/content/posts/${id}/slugs`, { version: p.version, slugs: { en: story.en.slug, ar: story.ar.slug } });

  p = await post(writer, id);
  const bodyNode = findNode(p.document, 'block.paragraph');
  const hash = 'e2e';
  await writer.put(`/api/content/posts/${id}/translations/ar`, {
    version: p.version,
    nodes: {
      $root: {
        headline: { value: story.ar.headline, sourceHash: hash },
        description: { value: story.ar.description, sourceHash: hash },
        imageAlt: { value: 'الميناء تحت سماء صافية بعد إصلاح الحاجز البحري', sourceHash: hash }
      },
      ...(bodyNode ? { [bodyNode.nodeId]: { text: { value: story.ar.body, sourceHash: hash } } } : {})
    }
  });
  p = await post(writer, id);
  await writer.post(`/api/content/posts/${id}/submit`, { version: p.version });
  return id;
}

/** Content, as the tenant admin (the desk): accept, assign to themself, approve, publish. */
export async function reviewAndPublish(api: Api, adminId: string, id: number): Promise<any> {
  for (const step of ['accept', 'assign', 'approve', 'publish'] as const) {
    const p = await post(api, id);
    if (p.state === 'Published') break;
    if (!p.actions?.[step]) continue;
    await api.post(`/api/content/posts/${id}/${step}`, { version: p.version, ...(step === 'assign' ? { assigneeId: adminId } : {}) });
  }
  const p = await post(api, id);
  if (p.state !== 'Published') throw new Error(`Post ${id} is ${p.state}, not Published: ${JSON.stringify(p.actions)}`);
  return p;
}

/** ContentDesigner, as the writer: the post's design made from the kind's default, every view checked, published. */
export async function arrangeAndPublishDesign(writer: Api, id: number): Promise<any> {
  const opened = await writer.send('GET', `/api/contentdesigner/posts/${id}/design`, undefined, { allow: [404] });
  let design = opened.status === 404 ? await writer.post(`/api/contentdesigner/posts/${id}/design`, {}) : opened.json;
  // Arrange: the lead image under the headline, then the summary, byline and date before the body, in the mobile view
  // (the other views inherit it).
  const mobile = design.draft.mobile;
  const wanted = ['prop:headline', 'prop:image', 'prop:description', 'prop:author', 'prop:datePublished'];
  const others = mobile.placements.filter((pl: any) => !wanted.includes(pl.part));
  const region = mobile.placements[0]?.regionId ?? mobile.regions[0].id;
  const placements = [
    ...wanted.map((part) => mobile.placements.find((pl: any) => pl.part === part) ?? { part, regionId: region, hidden: false, tokens: {} }),
    ...others
  ].map((pl: any, order: number) => ({ ...pl, order }));
  design = await writer.put(`/api/contentdesigner/posts/${id}/design/views/mobile`, { version: design.version, design: { ...mobile, placements } });
  const check = await writer.post(`/api/contentdesigner/posts/${id}/design/check`, {});
  const published = await writer.send('POST', `/api/contentdesigner/posts/${id}/design/publish`, { version: design.version }, { allow: [409] });
  if (published.status === 409) throw new Error(`The design of post ${id} does not publish: ${published.text}\nChecks: ${JSON.stringify(check).slice(0, 1500)}`);
  return published.json;
}

/** The public page's address on the site, once Content has published it. */
export async function publicPath(api: Api, id: number, culture: 'en' | 'ar'): Promise<string> {
  return eventually(`the ${culture} address of post ${id}`, async () => {
    const p = await api.get(`/api/content/public/${(await post(api, id)).publicId}?culture=${culture}`);
    return p?.canonicalPath as string | undefined;
  });
}

export function findNode(node: any, schemaId: string): any {
  if (!node) return null;
  if (node.schemaId === schemaId) return node;
  for (const child of node.children ?? []) {
    const found = findNode(child, schemaId);
    if (found) return found;
  }
  return null;
}
