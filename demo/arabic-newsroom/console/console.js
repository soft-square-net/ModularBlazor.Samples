// Demo console: the scenes, the cast and a screen recorder (MediaRecorder -> .webm saved on this machine).
// Served by the demo gateway at /demo/. Nothing here is sent anywhere.
const gw = location.port ? +location.port : 80;
const host = location.hostname;
const APP = `${location.protocol}//${host}:${gw - 10}`;
const SITE = `${location.protocol}//alfajr.localhost:${gw}`;
const MAIL = `${location.protocol}//${host}:${gw + 45}`;
const STUDIO = `${location.origin}/studio/elsa/workflows`;
let scenes = [], cast = [], state = null, current = 0, lang = 'ar';
const $ = (s, r = document) => r.querySelector(s);
const el = (t, a = {}, ...kids) => { const e = Object.assign(document.createElement(t), a); kids.flat().forEach(k => e.append(k)); return e; };
const person = k => cast.find(c => c.key === k);
function url(path) {
  if (!path) return APP;
  let p = path;
  if (state) p = p.replace('{post}', state.publicStories?.[0]?.postId ?? '').replace('{locked}', state.locked?.postId ?? '');
  if (p.startsWith('site:')) return SITE + p.slice(5).replace('{story}', state?.siteStories?.[0]?.path ?? '/ar/');
  return APP + p;
}
function renderScenes() {
  const root = $('#scenes'); root.replaceChildren();
  scenes.forEach((s, i) => {
    const who = person(s.who);
    const box = el('article', { className: 'scene' + (i === current ? ' cur' : ''), id: 'scene-' + s.id },
      el('h2', {}, `${i + 1}. ${s.title.ar}`),
      el('div', { className: 'meta' },
        el('span', { className: 'tag' }, s.module), el('span', {}, `الدور: ${who ? who.nameAr + ' — ' + who.roleAr : s.who}`),
        el('span', {}, `≈ ${s.minutes} د`), s.optional ? el('span', { className: 'opt' }, 'اختياري: يحتاج خدمة إضافية') : ''),
      el('ol', {}, s.steps.ar.map(x => el('li', {}, x))),
      ...s.say.ar.map(x => el('div', { className: 'say' }, x)),
      el('div', { className: 'acts' },
        el('button', { onclick: () => { select(i); window.open(url(s.path), 'demoapp', 'width=1400,height=900'); } }, 'افتح الشاشة'),
        el('button', { onclick: () => { select(i); startRecording(s.id); } }, '● سجّل هذا المشهد')));
    root.append(box);
  });
}
function select(i) { current = i; document.querySelectorAll('.scene').forEach((e, k) => e.classList.toggle('cur', k === i)); updatePip(); }
function renderCast() {
  const t = el('table', {}, el('thead', {}, el('tr', {}, ['الاسم', 'الدور', 'الحساب', 'ما يفعله في العرض'].map(h => el('th', {}, h)))),
    el('tbody', {}, cast.map(c => el('tr', {}, el('td', {}, c.nameAr), el('td', {}, c.roleAr), el('td', {}, el('code', {}, c.email)), el('td', {}, c.doesAr)))));
  $('#cast').replaceChildren(el('p', {}, 'سجّل الدخول مرة واحدة باسم ليلى المنصور (المؤسسة alfajr) ثم انتقل بين الباقين بـ«التصرف باسم». كلمات المرور تطبعها «demo.ps1 start».'), t);
}
function renderLinks() {
  const L = (h, t) => el('li', {}, el('a', { href: h, target: '_blank' }, t), ' ', el('code', {}, h));
  $('#links').replaceChildren(el('ul', {},
    L(APP + '/login', 'التطبيق (المؤسسة: alfajr)'), L(MAIL, 'صندوق البريد Mailpit (رسائل التأكيد)'), L(STUDIO, 'Elsa Studio'),
    L(`${SITE}/ar/`, 'الموقع العام بالعربية'),
    L(`${SITE}/reader/`, 'قارئ الويب'),
    ...(state?.siteStories ?? []).map(s => L(SITE + s.path, s.title))));
}
document.querySelectorAll('nav button').forEach(b => b.onclick = () => {
  document.querySelectorAll('nav button').forEach(x => x.classList.toggle('on', x === b));
  document.querySelectorAll('main section').forEach(s => s.hidden = s.id !== b.dataset.tab);
});

// ---- recorder -------------------------------------------------------------------------------------------------
let rec = null, chunks = [], stream = null, label = 'demo';
const status = t => { $('#recStatus').textContent = t; };
async function startRecording(name = 'demo') {
  if (rec) return stopRecording();
  if (!navigator.mediaDevices?.getDisplayMedia) { status('المتصفح لا يدعم تسجيل الشاشة (استخدم Chrome أو Edge)'); return; }
  try {
    // The browser asks what to share: choose the window or tab of the demo app. System audio is offered where supported.
    stream = await navigator.mediaDevices.getDisplayMedia({ video: { frameRate: 30 }, audio: true });
  } catch (e) { status('أُلغي التسجيل'); return; }
  const mime = ['video/webm;codecs=vp9,opus', 'video/webm;codecs=vp8,opus', 'video/webm'].find(m => MediaRecorder.isTypeSupported(m));
  rec = new MediaRecorder(stream, { mimeType: mime, videoBitsPerSecond: 4_000_000 });
  chunks = []; label = name;
  rec.ondataavailable = e => e.data.size && chunks.push(e.data);
  rec.onstop = save;
  stream.getVideoTracks()[0].addEventListener('ended', () => rec && stopRecording());  // the browser's own "stop sharing"
  rec.start(1000);
  const t0 = Date.now();
  rec._timer = setInterval(() => { const s = Math.floor((Date.now() - t0) / 1000); status(`يسجّل ${String(Math.floor(s / 60)).padStart(2, '0')}:${String(s % 60).padStart(2, '0')}`); updatePip(); }, 1000);
  $('#recBar').classList.add('recording'); $('#recBtn').textContent = '■ إيقاف'; updatePip();
}
function stopRecording() { if (!rec) return; clearInterval(rec._timer); rec.stop(); stream.getTracks().forEach(t => t.stop()); }
function save() {
  const blob = new Blob(chunks, { type: 'video/webm' });
  const a = el('a', { href: URL.createObjectURL(blob), download: `fajr-demo-${label}-${new Date().toISOString().replace(/[:.]/g, '-').slice(0, 19)}.webm` });
  document.body.append(a); a.click(); a.remove();
  status(`حُفظ الملف في مجلد التنزيلات (${(blob.size / 1048576).toFixed(1)} م.ب)`);
  rec = null; $('#recBar').classList.remove('recording'); $('#recBtn').textContent = '● تسجيل'; updatePip();
}
$('#recBtn').onclick = () => rec ? stopRecording() : startRecording(scenes[current]?.id ?? 'demo');

// ---- floating control (Document Picture-in-Picture, Chrome/Edge): stays on top of the demo app window ------------
let pip = null;
async function openPip() {
  if (!window.documentPictureInPicture) { status('النافذة العائمة تحتاج Chrome أو Edge حديثاً'); return; }
  pip = await documentPictureInPicture.requestWindow({ width: 360, height: 200 });
  pip.document.documentElement.dir = 'rtl';
  const st = pip.document.createElement('style');
  st.textContent = 'body{margin:0;padding:10px;background:#0a1322;color:#eef3fa;font:15px "Segoe UI",Tahoma,sans-serif}button{font:inherit;margin:2px;padding:4px 10px;border-radius:8px;border:1px solid #31507f;background:#22365a;color:#fff;cursor:pointer}#r{background:#e5484d}b{color:#ffb703}';
  pip.document.head.append(st);
  pip.document.body.innerHTML = '<div id=t></div><div id=w></div><div id=s></div><p><button id=prev>السابق</button><button id=r></button><button id=next>التالي</button></p>';
  pip.document.getElementById('prev').onclick = () => select(Math.max(0, current - 1));
  pip.document.getElementById('next').onclick = () => select(Math.min(scenes.length - 1, current + 1));
  pip.document.getElementById('r').onclick = () => $('#recBtn').click();
  pip.addEventListener('pagehide', () => pip = null);
  updatePip();
}
function updatePip() {
  if (!pip) return; const s = scenes[current], d = pip.document, w = person(s.who);
  d.getElementById('t').innerHTML = `<b>${current + 1}/${scenes.length}</b> ${s.title.ar}`;
  d.getElementById('w').textContent = w ? `الدور: ${w.nameAr}` : '';
  d.getElementById('s').textContent = s.steps.ar[0];
  d.getElementById('r').textContent = rec ? '■ إيقاف' : '● تسجيل';
}
$('#pipBtn').onclick = openPip;

(async () => {
  [scenes, cast] = await Promise.all([fetch('scenes.json').then(r => r.json()), fetch('cast.json').then(r => r.json())]);
  state = await fetch('state.json').then(r => r.ok ? r.json() : null).catch(() => null);
  renderScenes(); renderCast(); renderLinks();
  if (location.hash.startsWith('#scene-')) { const i = scenes.findIndex(s => '#scene-' + s.id === location.hash); if (i >= 0) select(i); }
})();
