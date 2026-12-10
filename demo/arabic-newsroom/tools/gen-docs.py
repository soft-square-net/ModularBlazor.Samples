# Writes the "Demo" section of the Astro docs (Arabic and English) from scenes.json and cast.json, so the docs and the demo
# console never disagree.   python tools/gen-docs.py <docs-root>      (docs-root = .../curved-chasm/src/content/docs)
import json, sys, pathlib, shutil
here = pathlib.Path(__file__).resolve().parent.parent
root = pathlib.Path(sys.argv[1])
scenes = json.load(open(here / 'scenes.json', encoding='utf-8'))
cast = json.load(open(here / 'cast.json', encoding='utf-8'))
verified = json.load(open(here / 'verification.json', encoding='utf-8')) if (here / 'verification.json').exists() else {}
LINKS = {'Organization': 'organization', 'Shifts': 'shifts', 'Keywords + Taxonomies': 'keyword', 'Storage + Media': 'storage', 'NewsRoom': 'newsroom/content-type-workflows',
         'Elsa workflows': 'elsa', 'Content': 'contents', 'Content Designer': 'content-designer', 'DynamicFields': 'dynamic-fields/definition-model', 'SEO': 'seo',
         'Search': 'ai-and-search', 'AI': 'ai-and-search', 'Site': 'site', 'Readers + Audience': 'readers', 'Impersonation': 'impersonation',
         'Archiving': 'archiving/central-archive', 'Admin + Layouts': None, 'Ads Server': '__ads', 'Platform': None}
def link(lang, mod):
    s = LINKS.get(mod)
    if not s: return None
    pre = '/ar' if lang == 'ar' else ''
    return f'{pre}/ads-server/' if s == '__ads' else f'{pre}/modules/{s}/'
def w(lang, name, text):
    d = root / ('ar' if lang == 'ar' else '') / 'demo'
    d.mkdir(parents=True, exist_ok=True)
    (d / name).write_text(text, encoding='utf-8', newline='\n')
for lang in ('ar', 'en'):
    d = root / ('ar' if lang == 'ar' else '') / 'demo'
    if d.exists(): shutil.rmtree(d)
def fm(title, desc, order, label=None):
    q = lambda x: '"' + x.replace('\\', '\\\\').replace('"', '\\"') + '"'
    return f"---\ntitle: {q(title)}\ndescription: {q(desc)}\nsidebar:\n  order: {order}\n" + (f"  label: {q(label)}\n" if label else '') + "---\n\n"
def pre(lang): return '/ar' if lang == 'ar' else ''

# ------------------------------------------------------------------ index
AR_INDEX = fm('العرض التجريبي العربي', 'عرض كامل لمنصة ModularBlazor بصحيفة «الفجر» الافتراضية: كيف يُشغَّل، والشخصيات، وفصل لكل وحدة، والسيناريو الكامل، وتسجيل الفيديو.', 1, 'نظرة عامة') + f"""
العرض التجريبي العربي يشغّل **غرفة أخبار كاملة** على المنصة بأمر واحد: صحيفة «الفجر» ومعها «الفجر الرياضي»، بموظفين
بأسماء عربية، وواجهة من اليمين إلى اليسار، ومحتوى عربي. الغرض أن تشرح لعميل **كل ميزة بالترتيب** وهي تعمل مع غيرها، لا
كل وحدة على حدة.

:::caution[للتطوير والعرض المحلي فقط]
يعمل العرض على جهازك وحده، بحسابات وكلمات مرور تُنشأ على الجهاز عند أول تشغيل. لا تستعمله للإنتاج، ولا تعرّضه على
شبكة. أعمال الإعلانات والقراء تحتاج خدمات إضافية، وما لم يُتحقق منه مذكور في [استكشاف الأخطاء](/ar/demo/troubleshooting/).
:::

## ما الذي ستجده

| القسم | ما فيه |
| --- | --- |
| [تشغيل العرض](/ar/demo/run/) | المتطلبات، أمر التشغيل، المنافذ، الأوامر اليومية، الكونسول |
| [الشخصيات](/ar/demo/cast/) | {len(cast)} شخصية بأسماء عربية وأدوارها وما تفعله |
| [السيناريو الكامل](/ar/demo/walkthrough/) | {len(scenes)} مشهداً مرتبة: من يسجّل الدخول، وماذا تضغط، وماذا تقول |
| فصول الوحدات | فصل لكل وحدة أو ميزة، بالقائمة الجانبية |
| [تسجيل الفيديو](/ar/demo/recording/) | مسجّل الشاشة في الكونسول، ونص Playwright للتشغيل الآلي |
| [استكشاف الأخطاء](/ar/demo/troubleshooting/) | أعطال شائعة، وما لم يُتحقق منه |

## الوحدات المعروضة

{chr(10).join(f"- **{s['module']}**: {s['title']['ar']}" + (' *(اختياري)*' if s['optional'] else '') for s in scenes)}

المدة الكلية نحو **{sum(s['minutes'] for s in scenes)} دقيقة** بلا توقف؛ والأفضل تقسيمها على جلستين. كل مشهد مستقل بما يكفي ليُعرض
وحده.
"""
EN_INDEX = fm('Arabic demo', 'A complete customer demo of the ModularBlazor platform with the fictional Al-Fajr newsroom: how to run it, the cast, a chapter per module, the full script and video recording.', 1, 'Overview') + f"""
The Arabic demo runs **a whole newsroom** on the platform with one command: *Al-Fajr* and its sport title, staffed by
people with Arabic names, right-to-left screens and Arabic content. Use it to explain **every feature, in order, working
with the others**, to a customer.

:::caution[Development and local presentation only]
The demo runs on your machine, with accounts and passwords made on it at the first start. Do not use it for production or
expose it on a network. The Ads and Readers scenes need extra services; what was not verified is listed in
[Troubleshooting](/demo/troubleshooting/).
:::

| Section | What it holds |
| --- | --- |
| [Run the demo](/demo/run/) | requirements, the command, ports, daily commands, the console |
| [The cast](/demo/cast/) | {len(cast)} people with Arabic names and roles |
| [The full script](/demo/walkthrough/) | {len(scenes)} ordered scenes: who signs in, what to click, what to say |
| Module chapters | one chapter per module, in the sidebar |
| [Record a video](/demo/recording/) | the console's screen recorder and the Playwright runner |
| [Troubleshooting](/demo/troubleshooting/) | common faults and what was not verified |

About **{sum(s['minutes'] for s in scenes)} minutes** without pauses; better in two sessions. Each scene stands on its own.
"""
w('ar', 'index.md', AR_INDEX); w('en', 'index.md', EN_INDEX)

# ------------------------------------------------------------------ run
AR_RUN = fm('تشغيل العرض', 'المتطلبات وأمر التشغيل والمنافذ والأوامر اليومية وكونسول العرض.', 3) + """
## المتطلبات

- Windows وSDK لـ .NET 10 وDocker Desktop وNode.js (للمسجّل الآلي فقط).
- متغير البيئة `GITHUB_PACKAGES_TOKEN` (رمز `read:packages`) لبناء الوحدات.
- مستودعات `Platform` و`Readers` ومستودعات `Module.*` جنباً إلى جنب في مجلد واحد، كلٌّ على الإصدار الذي تريد عرضه.
  الوحدات الاختيارية: `Module.Audience` (النشرة البريدية) ووحدة خادم الإعلانات `ModularBlazor.Modules.Ads.Server`؛ تُثبَّت إن
  وُجدت بجوار الباقي وكان إصدار المنصة يدعمها.
- المنافذ `5170` (التطبيق) و`5180` (البوابة) و`5190` (الهوية) و`5225`/`5226` (البريد) و`5640` (القراء) حرة.
- اختياري: Ollama محلي على `11434` مع النموذج `qwen3:4b` لمشهد الذكاء الاصطناعي.

## أمر واحد

```powershell
cd ModularBlazor.Samples\\demo\\arabic-newsroom
powershell -ExecutionPolicy Bypass -File .\\demo.ps1 start -ReposRoot D:\\ASP\\Claude\\ModularBlazor\\arabicdemo
```

المرة الأولى تبني وتثبّت الوحدات وتزرع البيانات (نحو 30–50 دقيقة)؛ وما بعدها دقائق. في النهاية يطبع الأمر الحسابات وكلمات
مرورها ويكتب `demo-links.html`.

| الأمر | ما يفعله |
| --- | --- |
| `demo.ps1 start` | يشغّل المنصة (ويبني ويثبّت ويزرع في المرة الأولى) |
| `demo.ps1 console` | يفتح كونسول العرض في المتصفح (`http://localhost:5180/demo/index.html`) |
| `demo.ps1 shift` | يضع الفريق في الخدمة من جديد ويستعيد القفل التجريبي؛ شغّله صباح العرض |
| `demo.ps1 unlock` | يفك مدير المستأجر قفل المحتوى المزروع بسبب مكتوب |
| `demo.ps1 switch-off` / `switch-on` | يوقف/يشغّل مفتاح مسارات العمل في المحتوى |
| `demo.ps1 stop` | يوقف المنصة؛ وتبقى البيانات |
| `demo.ps1 reset -Force` | يحذف بيانات العرض ليبدأ من الصفر |

## العناوين

| ما هو | العنوان |
| --- | --- |
| التطبيق (المؤسسة: `alfajr`) | `http://localhost:5170/login` |
| كونسول العرض | `http://localhost:5180/demo/index.html` |
| الموقع العام | `http://alfajr.localhost:5180` |
| صندوق البريد (Mailpit) | `http://localhost:5225` |
| Elsa Studio | `http://localhost:5180/studio/elsa/workflows` |

## قبل العرض بساعة

1. `demo.ps1 shift` ليكون الفريق مسجّل الحضور (الوردية تدوم 22 ساعة).
2. افتح الكونسول وتأكد أن المشهد الأول يفتح التطبيق.
3. سجّل الدخول **مرة واحدة** باسم `alfajr-admin@modular.local` (ليلى المنصور)، ثم لا تخرج: انتقل بـ«التصرف باسم».
4. جرّب التسجيل لعشر ثوانٍ (انظر [تسجيل الفيديو](/ar/demo/recording/)).
"""
EN_RUN = fm('Run the demo', 'Requirements, the command, ports, daily commands and the demo console.', 3) + """
## Requirements

- Windows, the .NET 10 SDK, Docker Desktop and Node.js (only for the scripted recorder).
- The environment variable `GITHUB_PACKAGES_TOKEN` (a `read:packages` token) to build the modules.
- `Platform`, `Readers` and the `Module.*` repositories side by side in one folder, each on the version you want to show.
  Optional modules: `Module.Audience` (newsletter) and the Ads Server module `ModularBlazor.Modules.Ads.Server`; they are installed
  when they sit next to the rest and the platform version supports them.
- Ports `5170` (app), `5180` (gateway), `5190` (identity), `5225`/`5226` (mail) and `5640` (Readers) free.
- Optional: a local Ollama on `11434` with the model `qwen3:4b`, for the AI scene.

## One command

```powershell
cd ModularBlazor.Samples\\demo\\arabic-newsroom
powershell -ExecutionPolicy Bypass -File .\\demo.ps1 start -ReposRoot D:\\ASP\\Claude\\ModularBlazor\\arabicdemo
```

The first run builds, installs the modules and seeds the data (about 30–50 minutes); later runs take minutes. At the end it
prints the accounts and their passwords and writes `demo-links.html`.

| Command | What it does |
| --- | --- |
| `demo.ps1 start` | starts the platform (and on the first run builds, installs and seeds) |
| `demo.ps1 console` | opens the demo console (`http://localhost:5180/demo/index.html`) |
| `demo.ps1 shift` | puts the team on duty again and retakes the demo lock; run it on the morning of a demo |
| `demo.ps1 unlock` | the tenant admin force-unlocks the seeded locked content, with a reason |
| `demo.ps1 switch-off` / `switch-on` | turns Content's workflow switch off or on |
| `demo.ps1 stop` | stops the platform; the data stays |
| `demo.ps1 reset -Force` | deletes the demo data, so the next start seeds again |

## Addresses

| What | Address |
| --- | --- |
| The app (organisation `alfajr`) | `http://localhost:5170/login` |
| Demo console | `http://localhost:5180/demo/index.html` |
| Public site | `http://alfajr.localhost:5180` |
| Mail inbox (Mailpit) | `http://localhost:5225` |
| Elsa Studio | `http://localhost:5180/studio/elsa/workflows` |

## An hour before the demo

1. `demo.ps1 shift`, so the team is checked in (a shift lasts 22 hours).
2. Open the console and check that the first scene opens the app.
3. Sign in **once** as `alfajr-admin@modular.local` (Laila Al-Mansour) and never sign out: travel with Act as.
4. Try the recorder for ten seconds ([Record a video](/demo/recording/)).
"""
w('ar', 'run.md', AR_RUN); w('en', 'run.md', EN_RUN)

# ------------------------------------------------------------------ cast
def cast_rows(lang):
    if lang == 'ar':
        return '\n'.join(f"| {c['nameAr']} | {c['roleAr']} | `{c['email']}` | {c['doesAr']} |" for c in cast)
    return '\n'.join(f"| {c['nameEn']} ({c['nameAr']}) | {c['roleEn']} | `{c['email']}` | {c['doesAr']} |" for c in cast)
w('ar', 'cast.md', fm('الشخصيات', 'الموظفون الافتراضيون في صحيفة الفجر: أسماؤهم وأدوارهم وحساباتهم وما يفعلونه في العرض.', 4) + f"""
كلهم يسجّلون الدخول إلى المؤسسة `alfajr`. كلمة المرور تنشئها `demo.ps1` على جهازك وتطبعها عند التشغيل (وتحفظها في
`.data/secrets.json`)؛ لا تُكتب في أي مستودع.

| الاسم | الدور | الحساب | ما يفعله |
| --- | --- | --- | --- |
{cast_rows('ar')}

## المؤسسة والصحيفتان

- **مجموعة الفجر الإعلامية** ← قطاع التحرير ← ديسك الأخبار ← أقسام **المحليات** و**الاقتصاد** و**الرياضة**.
- صحيفتان في المحتوى: **صحيفة الفجر** (محليات واقتصاد) و**الفجر الرياضي** (رياضة). لكل منهما زمن معالجة.
- مسارات العمل: «مسار الديسك التقليدي» لكل الصحف، و«خبر بقرارات خطوة بخطوة» لصحيفة الفجر، و«خبر رياضي بقرارات» للفجر الرياضي.

## التنقل بين الأشخاص

لا تخرج ولا تدخل. من حساب **ليلى المنصور** افتح «التصرف باسم»، اختر الشخص، واكتب سبباً. يظهر شريط كهرماني بمن
تتصرف باسمه ومدة الجلسة (30 دقيقة)، و«العودة إليّ» ترجعك. كل ما يُفعل يُسجَّل باسم الشخص «بواسطة» ليلى.

:::note
«التصرف باسم» لا يعرض إلا من يحملون صلاحيات. لذلك لا يظهر **ماجد عادل** (بلا صلاحيات): اتخذه نموذجاً لـ«من لا يرى شيئاً»
بتسجيل الدخول باسمه في نافذة خاصة.
:::
""")
w('en', 'cast.md', fm('The cast', 'The fictional staff of Al-Fajr: names, roles, accounts and what they do in the demo.', 4) + f"""
They all sign in to organisation `alfajr`. `demo.ps1` makes the password on your machine and prints it at the start (it keeps
it in `.data/secrets.json`); it is never written to a repository.

| Name | Role | Account | What they do |
| --- | --- | --- | --- |
{cast_rows('en')}

(Their demo duties are written in Arabic in the console and in the Arabic docs.)

## The organisation and its two titles

- **Al-Fajr Media Group** → Editorial → Newsdesk → sections **Local**, **Economy** and **Sport**.
- Two presses in Content: **Al-Fajr** (local, economy) and **Al-Fajr Sport** (sport), each with its own processing time.
- Workflows: *Desk flow (classic)* for every press, *Post with decisions* for Al-Fajr, *Sport post with decisions* for Al-Fajr Sport.

## Travelling between people

Never sign out. As **Laila Al-Mansour** open *Act as*, pick the person and give a reason. An amber banner shows who you are
acting as and for how long (30 minutes); *Return to me* brings you back. Everything done is recorded as that person, acted
by Laila.

:::note
*Act as* lists only people who hold rights, so **Maged Adel** (no rights) is not offered: sign in as him in a private window
for the "sees nothing" checks.
:::
""")

# ------------------------------------------------------------------ walkthrough + chapters
def status_box(lang, s):
    v = verified.get(s['id'])
    if v is None: return ''
    ok = v.get('status') == 'verified'
    if lang == 'ar':
        return (":::tip[تحقق منه في المتصفح]\n" if ok else ":::caution[لم يُتحقق منه كاملاً]\n") + (v.get('ar') or '') + "\n:::\n\n"
    return (":::tip[Checked in a browser]\n" if ok else ":::caution[Not fully verified]\n") + (v.get('en') or '') + "\n:::\n\n"
def chapter(lang, i, s):
    L = lang; who = next((c for c in cast if c['key'] == s['who']), None)
    wn = (who['nameAr'] + ' — ' + who['roleAr']) if who and L == 'ar' else (f"{who['nameEn']} — {who['roleEn']}" if who else s['who'])
    ml = link(L, s['module'])
    t = s['title'][L]
    body = fm(f"{i}. {t}", t, 20 + i, t if len(t) < 40 else None)
    if L == 'ar':
        body += f"| | |\n| --- | --- |\n| الوحدة | {s['module']} |\n| من يسجّل الدخول | {wn} |\n| الشاشة | `{s['path']}` |\n| المدة | نحو {s['minutes']} دقائق |\n\n"
        if s['optional']: body += ":::caution[مشهد اختياري]\nيحتاج خدمة إضافية أو وحدة اختيارية؛ إن لم تعمل في بيئتك فاعرض الشرائح أو تخطَّ المشهد.\n:::\n\n"
        body += status_box(L, s)
        body += "## ماذا تضغط\n\n" + '\n'.join(f"{n}. {x}" for n, x in enumerate(s['steps']['ar'], 1)) + "\n\n## ماذا تقول\n\n" + '\n\n'.join(f"> {x}" for x in s['say']['ar']) + "\n"
        if ml: body += f"\n## للتوسع\n\n[دليل الوحدة]({ml}) في قسم الوحدات.\n"
        prev = f"\n---\n[← المشهد السابق]({pre(L)}/demo/{prev_slug})  ·  " if False else ''
    else:
        body += f"| | |\n| --- | --- |\n| Module | {s['module']} |\n| Signed in as | {wn} |\n| Screen | `{s['path']}` |\n| Time | about {s['minutes']} minutes |\n\n"
        if s['optional']: body += ":::caution[Optional scene]\nIt needs an extra service or an optional module; if it is not running, skip the scene.\n:::\n\n"
        body += status_box(L, s)
        body += "## What to click\n\n" + '\n'.join(f"{n}. {x}" for n, x in enumerate(s['steps']['en'], 1)) + "\n\n## What to say\n\n" + '\n\n'.join(f"> {x}" for x in s['say']['en']) + "\n"
        body += "\n(The full Arabic script is in the Arabic docs.)\n"
        if ml: body += f"\n## Learn more\n\n[Module guide]({ml}).\n"
    return body
for i, s in enumerate(scenes, 1):
    for L in ('ar', 'en'): w(L, f"ch-{i:02d}-{s['id']}.md", chapter(L, i, s))
for L in ('ar', 'en'):
    ar = L == 'ar'
    rows = '\n'.join(f"| {i} | [{s['title'][L]}]({pre(L)}/demo/ch-{i:02d}-{s['id']}/) | {s['who']} | {s['minutes']} |" for i, s in enumerate(scenes, 1))
    full = '\n\n'.join(f"## {i}. {s['title'][L]}\n\n**{'من' if ar else 'Who'}:** `{s['who']}` · **{'الشاشة' if ar else 'Screen'}:** `{s['path']}`\n\n" +
        '\n'.join(f"{n}. {x}" for n, x in enumerate(s['steps'][L], 1)) + '\n\n' + '\n\n'.join(f"> {x}" for x in s['say'][L]) for i, s in enumerate(scenes, 1))
    head = ("السيناريو الكامل", "كل مشاهد العرض مرتبة: من يسجّل الدخول، وماذا تضغط، وماذا تقول.") if ar else ("The full script", "Every scene in order: who signs in, what to click, what to say.")
    w(L, 'walkthrough.md', fm(head[0], head[1], 5) + (f"| # | {'المشهد' if ar else 'Scene'} | {'الدور' if ar else 'Who'} | {'دقائق' if ar else 'min'} |\n| --- | --- | --- | --- |\n{rows}\n\n" ) + full + '\n')

# ------------------------------------------------------------------ recording + troubleshooting
w('ar', 'recording.md', fm('تسجيل الفيديو', 'مسجّل الشاشة داخل كونسول العرض، ونص Playwright يشغّل السيناريو ويسجله آلياً.', 6) + """
## الطريقة الأولى: المسجّل في الكونسول

1. افتح `http://localhost:5180/demo/index.html` (أو `demo.ps1 console`) في Chrome أو Edge.
2. اضغط **● تسجيل** (أو **● سجّل هذا المشهد** في بطاقة المشهد). يسألك المتصفح عمّا تشاركه: اختر **نافذة** أو **علامة تبويب**
   التطبيق، وفعّل «مشاركة صوت علامة التبويب» إن أردت.
3. اضغط **⧉ نافذة عائمة** لتظهر نافذة صغيرة فوق كل النوافذ فيها المشهد الحالي وأزرار السابق والتالي والتسجيل، فتعرض
   دون أن تعود إلى الكونسول.
4. اضغط **■ إيقاف** (أو «إيقاف المشاركة» من المتصفح). يُحفظ ملف `fajr-demo-<المشهد>-<الوقت>.webm` في مجلد التنزيلات.

الملف بصيغة WebM (VP9)، يُشغَّل في المتصفحات وVLC. للتحويل إلى MP4: `ffmpeg -i in.webm -c:v libx264 -crf 22 out.mp4`.
لا يُرفَع شيء إلى أي مكان؛ كل شيء يبقى على جهازك.

:::note
الميكروفون غير مفعّل افتراضياً. لإضافة تعليق صوتي سجّل الصوت بأداة أخرى، أو فعّل «مشاركة الصوت» عند اختيار الشاشة.
:::

## الطريقة الثانية: تشغيل آلي بـ Playwright

يشغّل `walkthrough/walkthrough.mjs` المشاهد بالترتيب في متصفح حقيقي، ويكتب شريطاً عربياً بعنوان المشهد، ويلتقط صورة لكل مشهد
في `walkthrough/shots/`، ويكتب فيديو WebM واحداً مع `--video`:

```powershell
cd demo\\arabic-newsroom\\walkthrough
npm install
npx playwright install chromium
node walkthrough.mjs --video --only intro,org,newsroom
```

| الخيار | المعنى |
| --- | --- |
| `--only a,b` | مشاهد بعينها (معرّفاتها في `scenes.json`) |
| `--video` | تسجيل فيديو في `walkthrough/video/` |
| `--headed` | يُظهر المتصفح |
| `--hold 4000` | مدة التوقف في كل مشهد بالمللي ثانية |
| `--channel msedge` | يستعمل Edge المثبّت بدل Chromium |

النص يدخل بكلمة مرور العرض من `.data/secrets.json` ويبدّل المستخدم بتسجيل دخول جديد لكل مشهد؛ أما في العرض الحي فاستعمل
«التصرف باسم».
""")
w('en', 'recording.md', fm('Record a video', "The screen recorder in the demo console, and a Playwright script that plays the script and records it.", 6) + """
## Way 1: the recorder in the console

1. Open `http://localhost:5180/demo/index.html` (or `demo.ps1 console`) in Chrome or Edge.
2. Press **● Record** (or **● record this scene** on a scene card). The browser asks what to share: choose the app's **window** or
   **tab**, and tick "share tab audio" if you want sound.
3. Press **⧉ floating window** for a small always-on-top window with the current scene and Previous / Next / Record buttons, so you
   can present without going back to the console.
4. Press **■ Stop** (or the browser's "Stop sharing"). A file `fajr-demo-<scene>-<time>.webm` is saved to Downloads.

The file is WebM (VP9). Convert to MP4 with `ffmpeg -i in.webm -c:v libx264 -crf 22 out.mp4`. Nothing is uploaded; it all stays on
your machine. The microphone is not recorded: add narration with another tool, or share audio when picking the screen.

## Way 2: scripted run with Playwright

`walkthrough/walkthrough.mjs` plays the scenes in order in a real browser, shows an Arabic caption with the scene's title, saves a
screenshot per scene in `walkthrough/shots/` and, with `--video`, one WebM of the run:

```powershell
cd demo\\arabic-newsroom\\walkthrough
npm install
npx playwright install chromium
node walkthrough.mjs --video --only intro,org,newsroom
```

Options: `--only a,b` (scene ids from `scenes.json`), `--video`, `--headed`, `--hold 4000` (ms per scene) and `--channel msedge`.
The script signs in with the demo password from `.data/secrets.json`, once per scene's person; in a live demo use *Act as* instead.
""")
w('ar', 'troubleshooting.md', fm('استكشاف الأخطاء وما لم يُتحقق منه', 'أعطال شائعة في تشغيل العرض والحلول، وقائمة صريحة بما لم يُختبر.', 90) + """
## أعطال شائعة

| العَرَض | السبب والحل |
| --- | --- |
| `Port ... is in use` | منصة أخرى تعمل على المنفذ نفسه. أوقفها، أو غيّر `-GatewayPort` (الهوية +10 والتطبيق −10). |
| «Docker is not running» | شغّل Docker Desktop ثم أعد الأمر. |
| فشل بناء وحدة | تأكد من `GITHUB_PACKAGES_TOKEN` ومن أن مستودعات الوحدات على إصدارات متوافقة مع `Platform`. |
| توقف الزرع في منتصفه | `demo.ps1 reset -Force` ثم `demo.ps1 start`. لا يستأنف الزرع. |
| «من يحمل القفل؟» لا يظهر | شغّل `demo.ps1 shift` فالقفل يتجدد مع الوردية. |
| لا أحد في «التصرف باسم» | القائمة تعرض من يحملون صلاحيات فقط، وتحتاج الدخول بحساب ليلى (`alfajr-admin`). |
| مشهد الذكاء الاصطناعي يقول «غير متاح» | شغّل Ollama محلياً (`ollama run qwen3:4b`) ثم أعد تحميل الصفحة. |
| لا تصل رسالة التأكيد | افتح Mailpit على `http://localhost:5225`؛ كل البريد يبقى على الجهاز. |
| صفحة الموقع لا تفتح | اكتب العنوان `alfajr.localhost` لا `localhost`. |
| كونسول العرض يعرض «Loading Elsa Studio» | افتح `http://localhost:5180/demo/index.html` بالاسم الكامل؛ العنوان `/demo/` وحده يعيده إلى Elsa Studio. |
| «تعذّر تحميل الوحدة» في مصمم المحتوى | وحدات العميل تُحمَّل عند الحاجة: لا تفتح `/contentdesigner/studio/...` مباشرة. افتح «الحقول» ثم «مصمم المحتوى» من القائمة ثم المنشور. (الإصدار المثبّت.) |
| «لا يملك حسابك صلاحية» في شاشة | كل شخص يرى ما يخصه فقط. استخدم الدور المذكور في المشهد (تبويب «الشخصيات»). |
| التسجيل لا يبدأ | استعمل Chrome أو Edge؛ يلزم اختيار نافذة أو علامة تبويب في نافذة المتصفح المنبثقة. |

## ما لم يُتحقق منه

انظر الصندوق في أعلى كل فصل: **«تحقق منه في المتصفح»** يعني أن الشاشة فُتحت فعلاً بالحساب المذكور وصُوّرت، و**«لم يُتحقق منه كاملاً»**
يعني أن الخطوات مكتوبة من الشيفرة والتوثيق ولم تُجرَّب كاملة. وبوجه عام:

- **الذكاء الاصطناعي** يحتاج Ollama محلياً (غير مثبّت هنا). **القراء/النشرة**: فُتحت الشاشة وصُدّرت المنشورات، لكن الاشتراك والإرسال لم يُجرَّبا. **الإعلانات**: الوحدة غير مثبّتة في هذا العرض لأن Platform المثبّت أقدم مما تحتاجه.
- لم يُجرَّب السيناريو الحي كاملاً بيد بشر؛ المراجعة الآلية فتحت كل شاشة بحسابها وصوّرتها فقط (ما عدا ما ذُكر في الصناديق).
- نصوص الموافقة في وحدة الجمهور مسودة لم يعتمدها قانوني.
""")
w('en', 'troubleshooting.md', fm('Troubleshooting and what was not verified', 'Common faults when running the demo, and an honest list of what was not tested.', 90) + """
## Common faults

| Symptom | Cause and fix |
| --- | --- |
| `Port ... is in use` | Another platform uses the port. Stop it, or change `-GatewayPort` (identity +10, app −10). |
| "Docker is not running" | Start Docker Desktop and run the command again. |
| A module fails to build | Check `GITHUB_PACKAGES_TOKEN`, and that the module repositories match the `Platform` version. |
| The seed stopped half way | `demo.ps1 reset -Force`, then `demo.ps1 start`. The seed does not resume. |
| The lock banner does not show | Run `demo.ps1 shift`; the lock is retaken with the shift. |
| Nobody in *Act as* | It lists only people with rights, and you must be signed in as Laila (`alfajr-admin`). |
| The AI scene says "unavailable" | Run Ollama locally (`ollama run qwen3:4b`) and reload. |
| The confirmation mail never arrives | Open Mailpit at `http://localhost:5225`; all mail stays on the machine. |
| The public site does not open | Use `alfajr.localhost`, not `localhost`. |
| The console shows "Loading Elsa Studio" | Open `http://localhost:5180/demo/index.html` in full; `/demo/` alone falls through to Elsa Studio. |
| "Could not load the module" in the content designer | Client modules load on demand: do not open `/contentdesigner/studio/...` directly. Open Fields, then Content designer from the menu, then the post (pinned versions). |
| "Your account does not have the right" on a screen | Each person sees only their own. Use the role the scene names (the Cast tab). |
| Recording does not start | Use Chrome or Edge, and pick a window or tab in the browser's dialog. |

## What was not verified

See the box at the top of each chapter: **"Checked in a browser"** means the screen was opened with the person named and
captured; **"Not fully verified"** means the steps were written from the code and the docs and not fully played. In general:

- **AI** needs a local Ollama (not installed here). **Readers/newsletter**: the screen opened and the posts were exported, but subscribing and sending were not tried. **Ads**: the module is not installed in this demo because the pinned Platform is older than it needs.
- The live script was not played end to end by a person; the automated run only opened and captured each screen.
- The consent wording in the Audience module is a draft not approved by a lawyer.
""")
exec(open(here / 'tools' / 'extra_pages.py', encoding='utf-8').read())
print('docs written:', len(list((root/'demo').glob('*.md'))), 'ar pages,', len(list((root/'ar'/'demo').glob('*.md'))), 'en... (ar dir)')
