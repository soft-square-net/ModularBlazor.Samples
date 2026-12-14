# Hand-written pages of the Demo section: Setup and five tutorials (Arabic and English). Run by gen-docs.py (shares w, fm, root).
SETUP_AR = fm('الإعداد خطوة بخطوة', 'تجهيز الجهاز للعرض: الأدوات والمجلدات والرمز والمنافذ وما يفعله التشغيل الأول ومكان البيانات.', 2) + """
هذه الصفحة تجهّز جهازك **مرة واحدة**؛ بعدها يكفي `demo.ps1 start`. إن كنت تريد الأمر فقط فاقفز إلى [تشغيل العرض](/ar/demo/run/).

## 1. الأدوات

| الأداة | لماذا | كيف تتحقق |
| --- | --- | --- |
| Windows 10/11 وPowerShell | سكربتات العرض بـ PowerShell | `$PSVersionTable.PSVersion` |
| .NET 10 SDK | بناء المنصة والوحدات | `dotnet --version` |
| Docker Desktop (يعمل) | PostgreSQL وRedis وRabbitMQ وOpenSearch وMailpit | `docker info` |
| Node.js 20+ | للمسجّل الآلي (Playwright) فقط | `node --version` |
| Git | لجلب المستودعات | `git --version` |
| Ollama (اختياري) | مشهد الذكاء الاصطناعي، النموذج `qwen3:4b` | `ollama list` |

:::note
قرابة **12 جيجابايت** ذاكرة فارغة تكفي لتشغيل كل الحاويات والتطبيق معاً. أغلق ما لا تحتاجه قبل العرض.
:::

## 2. رمز الحزم

تُسحب الحزم من GitHub Packages، فتحتاج رمزاً بصلاحية `read:packages`:

```powershell
$env:GITHUB_PACKAGES_TOKEN = '<رمزك>'
```

ضعه في متغيرات البيئة الدائمة إن لم تحب إعادة كتابته. لا تضعه في أي ملف داخل مستودع.

## 3. المستودعات

اجعل المستودعات **متجاورة** في مجلد واحد (نسميه مجلد المستودعات). الأسماء مهمة لأن `demo.ps1` يبحث عنها هكذا:

```text
مجلد-المستودعات/
  Platform/            المنصة
  Readers/             خدمة القراء
  Module.Organization/  Module.Shifts/  Module.DynamicFields/  Module.Keywords/
  Module.Taxonomies/    Module.Content/  Module.NewsRoom/       Module.Storage/
  Module.Media/         Module.Archiving/ Module.Seo/           Module.ContentDesigner/
  Module.Site/          Module.Elsa/     Module.Search/         Module.Ai/
  Module.Readers/       Module.Impersonation/
  Module.Audience/      (اختياري)
  ModularBlazor.Samples/   هذا المستودع، وفيه demo/arabic-newsroom
```

ثبّت كل مستودع على الإصدار الذي تريد عرضه (وسم أو فرع). العرض لا يعدّل شيئاً داخل المستودعات: يبني منها فقط، ويضبط منافذ العميل
والهوية بمتغيرات بيئة خاصة به.

:::caution[الإصدارات]
وحدة خادم الإعلانات والنشرة البريدية تحتاجان منصة أحدث من الإصدار المثبّت في بعض الفروع؛ إن لم يدعمها إصدارك تُترك ويبقى مشهدها
اختيارياً. التفاصيل في [استكشاف الأخطاء](/ar/demo/troubleshooting/).
:::

## 4. المنافذ

| المنفذ | الخدمة |
| --- | --- |
| `5170` | تطبيق Blazor (العميل) |
| `5180` | البوابة (API وكونسول العرض والموقع العام) |
| `5190` | الهوية |
| `5225` / `5226` | Mailpit: الواجهة وSMTP |
| `5640` | القراء |

يستعمل العرض منافذ مختلفة عن منصة التطوير العادية (`5070`/`5080`/`5090`) ليعملا معاً. لتغيير المنفذ مرّر `-GatewayPort`؛ فالهوية
تصير +10 والعميل −10.

## 5. ما يفعله التشغيل الأول

```powershell
cd ModularBlazor.Samples\\demo\\arabic-newsroom
powershell -ExecutionPolicy Bypass -File .\\demo.ps1 start -ReposRoot D:\\مسار\\المستودعات
```

1. **يفحص** وجود كل المستودعات ويتذكّر مجلدها في `.data/repos-root.txt`.
2. **ينشئ أسراره** في `.data/secrets.json`: كلمة مرور الحسابات وأسرار الخدمات. تُنشأ بعشوائية على جهازك، فتختلف عن جهاز آخر.
3. **يشغّل المنصة** عبر Aspire: الحاويات ثم خدمات الهوية والنواة والعميل والبوابة وElsa Studio وخدمة القراء.
4. **يبني ويثبّت الوحدات** برفع كل واحدة بترتيب اعتماداتها، ويمنحها حسابات خدمة صلاحياتها الدنيا.
5. **يزرع** الهيكل والأشخاص والتصنيفات والصور وقوالب الخبر وتخطيطات العرض ومسارات العمل والأخبار العربية.
6. **يزرع الإضافات**: يشغّل المسار لأخبار غرفة الأخبار، ويصدّر أخبار الموقع، ويفهرس البحث، ويحفظ إعدادات القراء.
7. **يطبع** الحسابات وكلمات المرور ويكتب `demo-links.html`. افتح الكونسول بـ `demo.ps1 console`.

المرة الأولى 30–50 دقيقة (أغلبها بناء). إن توقف في منتصفه سيطلب `reset -Force` (وإلا قد تبقى بيانات نصف مزروعة).

## 6. أين تبقى البيانات

| ماذا | أين |
| --- | --- |
| قواعد البيانات والفهارس | وحدتا Docker `arabicdemo-data` و`arabicdemo-opensearch` |
| الأسرار وكلمة المرور | `demo/arabic-newsroom/.data/secrets.json` (خارج Git) |
| الروابط المطبوعة | `demo-links.html` و`state.json` (خارج Git) |
| سجلات التشغيل | `apphost.log` و`apphost.err.log` |

`demo.ps1 stop` يوقف كل شيء ويُبقي البيانات. `demo.ps1 reset -Force` يحذف الوحدتين والأسرار فيبدأ التالي من الصفر (وكلمة المرور تتغير).

## 7. اختبار سريع بعد الإعداد

1. افتح `http://localhost:5180/demo/index.html` فيظهر الكونسول بالمشاهد.
2. اضغط المشهد الأول: يفتح التطبيق على `alfajr`.
3. افتح `http://alfajr.localhost:5180/` فتظهر أخبار الموقع العامة.
4. افتح `http://localhost:5225` فيعمل صندوق البريد.

إن نجحت الأربعة فأنت جاهز للانتقال إلى [الدرس الأول](/ar/demo/tutorial-1-first-run/).
"""
SETUP_EN = fm('Setup, step by step', 'Prepare a machine for the demo: tools, folders, token, ports, what the first run does and where data lives.', 2) + """
This page prepares your machine **once**; after it `demo.ps1 start` is enough. If you only want the command, jump to
[Run the demo](/demo/run/).

## 1. Tools

| Tool | Why | How to check |
| --- | --- | --- |
| Windows 10/11 and PowerShell | the demo scripts are PowerShell | `$PSVersionTable.PSVersion` |
| .NET 10 SDK | builds the platform and modules | `dotnet --version` |
| Docker Desktop (running) | PostgreSQL, Redis, RabbitMQ, OpenSearch, Mailpit | `docker info` |
| Node.js 20+ | only for the scripted recorder (Playwright) | `node --version` |
| Git | to fetch the repositories | `git --version` |
| Ollama (optional) | the AI scene, model `qwen3:4b` | `ollama list` |

:::note
About **12 GB** of free memory is enough for all the containers and the app together. Close what you do not need before a demo.
:::

## 2. The package token

Packages come from GitHub Packages, so you need a token with `read:packages`:

```powershell
$env:GITHUB_PACKAGES_TOKEN = '<your token>'
```

Keep it in your permanent environment variables if you do not want to retype it. Never put it in a file in a repository.

## 3. The repositories

Put the repositories **side by side** in one folder (call it the repos root). The names matter, because `demo.ps1` looks for them like this:

```text
repos-root/
  Platform/            the platform
  Readers/             the Readers service
  Module.Organization/  Module.Shifts/  Module.DynamicFields/  Module.Keywords/
  Module.Taxonomies/    Module.Content/  Module.NewsRoom/       Module.Storage/
  Module.Media/         Module.Archiving/ Module.Seo/           Module.ContentDesigner/
  Module.Site/          Module.Elsa/     Module.Search/         Module.Ai/
  Module.Readers/       Module.Impersonation/
  Module.Audience/      (optional)
  ModularBlazor.Samples/   this repository, with demo/arabic-newsroom
```

Pin each repository to the version you want to show (a tag or branch). The demo changes nothing inside the repositories: it builds from them and sets
the client and identity ports with its own environment variables.

:::caution[Versions]
The Ads Server module and the newsletter need a newer platform than the one pinned on some branches; if your version does not support
them they are left out and their scene stays optional. Details in [Troubleshooting](/demo/troubleshooting/).
:::

## 4. Ports

| Port | Service |
| --- | --- |
| `5170` | the Blazor app (client) |
| `5180` | the gateway (API, demo console and the public site) |
| `5190` | identity |
| `5225` / `5226` | Mailpit: UI and SMTP |
| `5640` | Readers |

The demo uses different ports from the normal development platform (`5070`/`5080`/`5090`) so both can run together. To change the port pass
`-GatewayPort`; identity becomes +10 and the client −10.

## 5. What the first run does

```powershell
cd ModularBlazor.Samples\\demo\\arabic-newsroom
powershell -ExecutionPolicy Bypass -File .\\demo.ps1 start -ReposRoot D:\\path\\to\\repos
```

1. **Checks** that every repository is there and remembers the folder in `.data/repos-root.txt`.
2. **Creates its secrets** in `.data/secrets.json`: the accounts' password and the service secrets. They are random per machine, so another machine differs.
3. **Starts the platform** through Aspire: the containers, then identity, core, client, gateway, Elsa Studio and the Readers service.
4. **Builds and installs the modules** by uploading each in dependency order, and gives each a service account with its minimum rights.
5. **Seeds** the structure, people, taxonomies, pictures, story types, design layouts, workflows and the Arabic stories.
6. **Seeds the extras**: runs the workflow for the newsroom items, exports the site's stories, indexes search and saves Readers' settings.
7. **Prints** the accounts and passwords and writes `demo-links.html`. Open the console with `demo.ps1 console`.

The first run takes 30–50 minutes (mostly building). If it stops half way the next start asks for `reset -Force` (otherwise half-seeded data could remain).

## 6. Where the data lives

| What | Where |
| --- | --- |
| Databases and indexes | Docker volumes `arabicdemo-data` and `arabicdemo-opensearch` |
| Secrets and the password | `demo/arabic-newsroom/.data/secrets.json` (outside Git) |
| Printed links | `demo-links.html` and `state.json` (outside Git) |
| Run logs | `apphost.log` and `apphost.err.log` |

`demo.ps1 stop` stops everything and keeps the data. `demo.ps1 reset -Force` deletes the two volumes and the secrets, so the next start begins from
nothing (and the password changes).

## 7. A quick check after setup

1. Open `http://localhost:5180/demo/index.html`: the console shows the scenes.
2. Press the first scene: the app opens on `alfajr`.
3. Open `http://alfajr.localhost:5180/`: the public site shows the stories.
4. Open `http://localhost:5225`: the mailbox works.

If all four work you are ready for the [first tutorial](/demo/tutorial-1-first-run/).
"""
w('ar', 'setup.md', SETUP_AR); w('en', 'setup.md', SETUP_EN)

def tut(n, slug, ar, en):
    w('ar', f'tutorial-{n}-{slug}.md', fm(ar[0], ar[1], 6 + n) + ar[2]); w('en', f'tutorial-{n}-{slug}.md', fm(en[0], en[1], 6 + n) + en[2])

tut(1, 'first-run',
 ('الدرس 1: أول تشغيل في عشر خطوات', 'من مجلد فارغ إلى كونسول يعمل، مع نقطة تحقق بعد كل خطوة.', """
**المدة:** 10 دقائق عملاً + وقت البناء · **المستوى:** مبتدئ · **ما ستتعلمه:** تشغيل العرض والتأكد من سلامته.

| # | افعل | تحقق |
| --- | --- | --- |
| 1 | أنهِ [الإعداد](/ar/demo/setup/) | `docker info` و`dotnet --version` يردّان بلا خطأ |
| 2 | `cd ModularBlazor.Samples\\demo\\arabic-newsroom` | `dir` يُظهر `demo.ps1` |
| 3 | `$env:GITHUB_PACKAGES_TOKEN = '...'` | `$env:GITHUB_PACKAGES_TOKEN.Length` أكبر من صفر |
| 4 | `powershell -ExecutionPolicy Bypass -File .\\demo.ps1 start -ReposRoot <مجلدك>` | تظهر عناوين `== ...` بالتوالي |
| 5 | انتظر `== Ready` (30–50 دقيقة أول مرة) | تُطبع الحسابات و`demo-links.html` يُكتب |
| 6 | شغّل `demo.ps1 console` أو افتح `http://localhost:5180/demo/index.html` | تظهر بطاقات المشاهد |
| 7 | اضغط «افتح الشاشة» في المشهد الأول | يفتح التطبيق على شاشة الدخول للمؤسسة `alfajr` |
| 8 | سجّل الدخول بحساب `alfajr-admin@modular.local` وكلمة المرور المطبوعة | تظهر لوحة التحكم بالعربية من اليمين إلى اليسار |
| 9 | افتح `http://alfajr.localhost:5180/` | الموقع العام يعرض أخباراً عربية |
| 10 | `demo.ps1 stop` ثم `demo.ps1 start` | يعود `== Ready` خلال دقائق وبياناتك كما هي |

:::tip[أين كلمة المرور؟]
تُطبع مرة عند `start` وتبقى في `.data/secrets.json`. هي واحدة لكل حسابات العرض على جهازك.
:::

## إن لم تنجح خطوة

- الخطوة 4: `GITHUB_PACKAGES_TOKEN` فارغ أو بلا `read:packages`. أعد ضبطه في الجلسة نفسها.
- الخطوة 5: توقف عند `Docker`؟ شغّل Docker Desktop. توقف عند «earlier setup stopped half way»؟ `demo.ps1 reset -Force` ثم `start`.
- الخطوة 6: يعرض الكونسول واجهة Elsa بدل الكونسول؟ العنوان يجب أن ينتهي بـ `/demo/index.html` لا `/demo/`.
- الخطوة 8: «بيانات غير صحيحة»؟ تأكد من المؤسسة `alfajr` وانسخ كلمة المرور من `.data/secrets.json`.

انتقل إلى [الدرس 2](/ar/demo/tutorial-2-story/).
"""),
 ('Tutorial 1: first run in ten steps', 'From an empty folder to a working console, with a check after each step.', """
**Time:** 10 minutes of work + build time · **Level:** beginner · **You will learn:** to start the demo and confirm it is healthy.

| # | Do | Check |
| --- | --- | --- |
| 1 | Finish the [Setup](/demo/setup/) | `docker info` and `dotnet --version` answer without errors |
| 2 | `cd ModularBlazor.Samples\\demo\\arabic-newsroom` | `dir` shows `demo.ps1` |
| 3 | `$env:GITHUB_PACKAGES_TOKEN = '...'` | `$env:GITHUB_PACKAGES_TOKEN.Length` is above zero |
| 4 | `powershell -ExecutionPolicy Bypass -File .\\demo.ps1 start -ReposRoot <your folder>` | `== ...` headings appear one after another |
| 5 | Wait for `== Ready` (30–50 minutes the first time) | the accounts are printed and `demo-links.html` is written |
| 6 | Run `demo.ps1 console` or open `http://localhost:5180/demo/index.html` | the scene cards appear |
| 7 | Press the open-screen button on the first scene | the app opens on the sign-in screen for organisation `alfajr` |
| 8 | Sign in as `alfajr-admin@modular.local` with the printed password | the dashboard shows in Arabic, right to left |
| 9 | Open `http://alfajr.localhost:5180/` | the public site shows Arabic stories |
| 10 | `demo.ps1 stop`, then `demo.ps1 start` | `== Ready` returns within minutes and your data is as it was |

:::tip[Where is the password?]
It is printed once by `start` and stays in `.data/secrets.json`. It is one password for all demo accounts on your machine.
:::

## If a step fails

- Step 4: `GITHUB_PACKAGES_TOKEN` is empty or lacks `read:packages`. Set it again in the same session.
- Step 5: stops at Docker? Start Docker Desktop. Stops with "earlier setup stopped half way"? `demo.ps1 reset -Force`, then `start`.
- Step 6: the console shows Elsa's screen instead? The address must end in `/demo/index.html`, not `/demo/`.
- Step 8: "invalid credentials"? Check the organisation is `alfajr` and copy the password from `.data/secrets.json`.

Continue with [Tutorial 2](/demo/tutorial-2-story/).
"""))

tut(2, 'story',
 ('الدرس 2: خبر من الفكرة إلى النشر', 'تتبّع خبراً كاملاً عبر المنصة: اقتراح ثم كتابة ثم مراجعة ثم فحص ثم نشر على الموقع.', """
**المدة:** 20 دقيقة · **المستوى:** متوسط · **ما ستتعلمه:** كيف تعمل الوحدات معاً في رحلة خبر واحد. يفترض أن تكون أنهيت [الدرس 1](/ar/demo/tutorial-1-first-run/).

الفكرة: لا تعرض الوحدات منفصلة، بل **اتبع الخبر**. سجّل الدخول مرة واحدة بحساب ليلى ثم تنقّل بـ«التصرف باسم».

## المحطة 1: الاقتراح (غرفة الأخبار)

1. كليلى، افتح `/newsroom/proposals`. ستجد اقتراحات مزروعة بحالاتها.
2. تصرّف باسم **مراسل** وافتح اقتراحاً جديداً: العنوان والملخص والقسم (محليات).
3. أرسله. يبدأ **مسار Elsa**: ينتظر قرار مدير الديسك ثم يسند الكاتب (في العرض الانتظار 5 ثوانٍ لا 5 دقائق).

**قل:** «لا أحد يسند الخبر بيده؛ القرار والمهلة والمسؤولية في المسار.»

## المحطة 2: القرار والإسناد (Elsa والورديات)

1. تصرّف باسم مدير الديسك وافتح صندوق القرارات.
2. لاحظ أن من يستلم من الوردية الحالية فقط: الشخص الذي ليس في الخدمة لا يُسند إليه. (إن انتهت الوردية فشغّل `demo.ps1 shift`.)

## المحطة 3: الكتابة والقفل (المحتوى)

1. تصرّف باسم **الكاتب المسند** وافتح الخبر في `/contents/posts`.
2. عدّل العنوان والنص. حقول الخبر تأتي من **نوع الخبر** في DynamicFields.
3. في نافذة خاصة اجعل زميلاً آخر يفتح الخبر نفسه: يرى **قفلاً** باسمك فلا يكتب فوقك.

## المحطة 4: المراجعة والفحص (SEO والاعتماد)

1. اطلب المراجعة. المراجع (محرر) يرى الخبر ويعتمده أو يعيده بملاحظة.
2. عند النشر تعمل **فحوص SEO**: غياب الوصف أو النص البديل للصورة يمنع النشر برسالة واضحة. أصلحهما وانشر.

## المحطة 5: التصميم والنشر (مصمم المحتوى والموقع)

1. تصرّف باسم **المصمم** وافتح الخبر في الاستوديو: بدّل بين الجوال والمكتب وAMP والتطبيق.
2. افتح الخبر على `http://alfajr.localhost:5180/ar/` فيظهر في الموقع العام، ثم ابحث عن عنوانه في **البحث**.

:::note
افتح الاستوديو من القائمة الجانبية لا بكتابة العنوان مباشرة، وإلا قد تظهر «تعذّر تحميل الوحدة» (انظر [استكشاف الأخطاء](/ar/demo/troubleshooting/)).
:::

## ما الذي أثبتّه للعميل

- رحلة واحدة عبرت **8 وحدات** بلا نسخ أو لصق.
- كل خطوة باسم صاحبها وفي سجل التدقيق.
- لا يُنشر شيء لا يمر بالفحوص.

التالي: [الدرس 3](/ar/demo/tutorial-3-act-as/).
"""),
 ('Tutorial 2: a story from idea to publication', 'Follow one story through the platform: proposal, writing, review, checks and publication on the site.', """
**Time:** 20 minutes · **Level:** intermediate · **You will learn:** how the modules work together in one story's journey. Assumes [Tutorial 1](/demo/tutorial-1-first-run/) is done.

The idea: do not show modules one by one, **follow the story**. Sign in once as Laila and travel with Act as.

## Stop 1: the proposal (NewsRoom)

1. As Laila open `/newsroom/proposals`. Seeded proposals are there in their states.
2. Act as a **reporter** and open a new proposal: title, summary, section (Local).
3. Submit it. The **Elsa workflow** starts: it waits for the desk manager's decision and then assigns a writer (in the demo the wait is 5 seconds, not 5 minutes).

**Say:** "Nobody assigns the story by hand; the decision, the deadline and the accountability live in the workflow."

## Stop 2: decision and assignment (Elsa and Shifts)

1. Act as the desk manager and open the decisions inbox.
2. Note that only people on the current shift receive work: someone off duty is not assigned. (If the shift ended run `demo.ps1 shift`.)

## Stop 3: writing and locks (Content)

1. Act as the **assigned writer** and open the story in `/contents/posts`.
2. Edit the headline and body. The story's fields come from the **story type** in DynamicFields.
3. In a private window let another colleague open the same story: they see a **lock** in your name and cannot type over you.

## Stop 4: review and checks (SEO and approval)

1. Ask for review. The reviewer (an editor) sees the story and approves it or sends it back with a note.
2. On publish the **SEO checks** run: a missing description or image alt text blocks publication with a clear message. Fix both and publish.

## Stop 5: design and publication (Content Designer and Site)

1. Act as the **designer** and open the story in the studio: switch Mobile, Desktop, AMP and App.
2. Open `http://alfajr.localhost:5180/ar/`: the story appears on the public site; then find its title in **Search**.

:::note
Open the studio from the side menu instead of typing its address, or "could not load the module" may appear (see [Troubleshooting](/demo/troubleshooting/)).
:::

## What you proved to the customer

- One journey crossed **8 modules** with no copy and paste.
- Every step is in its owner's name and in the audit log.
- Nothing is published that skips the checks.

Next: [Tutorial 3](/demo/tutorial-3-act-as/).
"""))

tut(3, 'act-as', ('الدرس 3: التنقل بين الأشخاص بـ«التصرف باسم»', 'كيف تعرض المنصة بعيون كل دور دون خروج أو دخول.', """
**المدة:** 5 دقائق · **المستوى:** مبتدئ · **ما ستتعلمه:** عرض نفس الشاشة بصلاحيات مختلفة بلا تسجيل خروج.

1. سجّل الدخول **مرة واحدة** بحساب `alfajr-admin@modular.local` (ليلى المنصور، مديرة النظام).
2. افتح «التصرف باسم» من القائمة. تظهر قائمة المرشحين (14 شخصاً في العرض).
3. اختر **هالة منصور** (المصممة) واكتب سبباً قصيراً، مثل «عرض للعميل». يظهر **شريط كهرماني** فيه اسمها ومدة الجلسة (30 دقيقة).
4. لاحظ ما تغيّر: القائمة الجانبية تعرض ما تملكه هالة فقط، والشاشات التي لا تملكها ترفض الدخول.
5. اضغط «العودة إليّ». يختفي الشريط وتعود صلاحياتك.
6. جرّب شخصاً آخر (الكاتب ثم المراجع) وقارن القوائم.

## لماذا لا نخرج ونُدخل؟

- يوفّر دقيقة في كل انتقال أمام العميل.
- كل ما تفعله يُسجَّل باسم الشخص **بواسطة** ليلى: السجل صادق حتى في العرض.
- الجلسة تنتهي وحدها بعد 30 دقيقة.

:::note
**ماجد عادل** بلا صلاحيات فلا يظهر بين المرشحين. لعرض «من لا يرى شيئاً» سجّل الدخول باسمه في نافذة خاصة.
:::

## تجربة بالأوامر

الواجهة تستعمل نقاط API لـ Impersonation: بدء جلسة وإنهاؤها. تحققنا منهما بالأوامر (201 عند البدء و204 عند الإنهاء)؛ أما ضغط الأزرار بالفأرة فلم نختبره آلياً.

التالي: [الدرس 4](/ar/demo/tutorial-4-customize/).
"""), ('Tutorial 3: travelling between people with Act as', 'Show the platform through every role without signing out or in.', """
**Time:** 5 minutes · **Level:** beginner · **You will learn:** to show the same screen with different rights, without signing out.

1. Sign in **once** as `alfajr-admin@modular.local` (Laila Al-Mansour, tenant admin).
2. Open *Act as* from the menu. The candidates appear (14 people in the demo).
3. Pick **Hala Mansour** (the designer) and write a short reason, such as "customer demo". An **amber banner** shows her name and the session length (30 minutes).
4. Notice what changed: the side menu shows only what Hala may use, and screens she has no right to refuse her.
5. Press *Return to me*. The banner disappears and your rights are back.
6. Try another person (the writer, then the reviewer) and compare the menus.

## Why not sign out and in?

- It saves a minute for every move in front of a customer.
- Everything you do is recorded in the person's name **acted by** Laila: the audit trail stays honest even in a demo.
- The session ends by itself after 30 minutes.

:::note
**Maged Adel** has no rights, so he is not among the candidates. To show "someone who sees nothing" sign in as him in a private window.
:::

## Trying it from the command line

The screen uses the Impersonation API: start a session and end it. We checked both with commands (201 on start, 204 on end); clicking the buttons with a mouse was not tested automatically.

Next: [Tutorial 4](/demo/tutorial-4-customize/).
"""))

tut(4, 'customize', ('الدرس 4: خصّص العرض لعميلك', 'غيّر الأسماء والأخبار والصحف ثم أعد الزرع.', """
**المدة:** 30 دقيقة · **المستوى:** متقدم · **ما ستتعلمه:** تعديل بيانات العرض ليناسب عميلاً بعينه دون المساس بالمنصة.

كل بيانات العرض ملفات نصية في `demo/arabic-newsroom`، والزرع يقرؤها عند أول `start`:

| ملف | ما فيه |
| --- | --- |
| `cast.json` | الأشخاص: المفتاح والبريد والاسم والدور وما يفعلونه |
| `stories.json` | المؤسسة (`organization`, `units`) والصحف (`press`, `sportPress`) والفئات (`categories`) والأخبار (`public` للمنشور و`newsroom` لمقترحات غرفة الأخبار و`queue`) |
| `keywords.json` | الكلمات المفتاحية |
| `scenes-src.py` ← `scenes.json` | مشاهد السيناريو، تُولَّد منه |
| `AppHost.cs` | الحسابات والصلاحيات الدائمة ومتغيرات البيئة |

## خطوات

1. **أوقف** العرض وانسخ المجلد إلى فرع خاص بك (`git switch -c customer-x`).
2. **غيّر الأسماء** في `cast.json`. إن غيّرت `key` أو `email` فغيّر الحساب المقابل في `AppHost.cs` أيضاً.
3. **غيّر الصحف والأقسام** في `stories.json` (`press` و`units` و`categories`). كل خبر مزروع يشير إلى فئة معرّفة فيه.
4. **أضف أخباراً**: انسخ عنصراً من `public` أو `newsroom` وبدّل العنوان والنص. للنشر الناجح لا بد أن يكون للخبر وصف وصورة بنص بديل (فحص SEO).
5. **أعد توليد المشاهد** إن غيّرت `scenes-src.py`: `python scenes-src.py`.
6. **أعد الزرع**:
   ```powershell
   .\\demo.ps1 reset -Force
   .\\demo.ps1 start
   ```
7. **أعد توليد صفحات التوثيق** (إن أردت) من مجلد المنصة:
   ```powershell
   python demo\\arabic-newsroom\\tools\\gen-docs.py <docs-root>
   ```

:::caution
`reset -Force` يحذف **كل** بيانات العرض ويغيّر كلمة المرور. لا تفعله قبل عرض بساعة؛ جرّب التعديل قبل العرض بيوم.
:::

## نصائح

- غيّر القليل كل مرة وشغّل `start`: تعرف أي تعديل كسر الزرع.
- أخبار قسم غرفة الأخبار تمر بمسار Elsa، فتأخذ دقائق قبل أن تظهر؛ أخبار «المحتوى» تظهر فوراً.
- لا تضع أسماء أو بيانات حقيقية لعملاء في ملفات تُرفع إلى مستودع عام.

التالي: [الدرس 5](/ar/demo/tutorial-5-record/).
"""), ('Tutorial 4: customise the demo for your customer', 'Change the names, stories and titles, then seed again.', """
**Time:** 30 minutes · **Level:** advanced · **You will learn:** to change the demo's data for one customer without touching the platform.

All the demo's data is plain files in `demo/arabic-newsroom`, and the seed reads them at the first `start`:

| File | What it holds |
| --- | --- |
| `cast.json` | the people: key, email, name, role and what they do |
| `stories.json` | the organisation (`organization`, `units`), titles (`press`, `sportPress`), categories (`categories`) and stories (`public` published, `newsroom` proposals, `queue`) |
| `keywords.json` | the keywords |
| `scenes-src.py` → `scenes.json` | the script's scenes, generated from it |
| `AppHost.cs` | the accounts, standing rights and environment variables |

## Steps

1. **Stop** the demo and put the folder on your own branch (`git switch -c customer-x`).
2. **Rename people** in `cast.json`. If you change a `key` or `email`, change the matching account in `AppHost.cs` too.
3. **Change the titles and sections** in `stories.json` (`press`, `units` and `categories`). Each seeded story points at a category defined there.
4. **Add stories**: copy an entry from `public` or `newsroom` and change the title and text. To publish, a story needs a description and a picture with alt text (the SEO check).
5. **Regenerate the scenes** if you changed `scenes-src.py`: `python scenes-src.py`.
6. **Seed again**:
   ```powershell
   .\\demo.ps1 reset -Force
   .\\demo.ps1 start
   ```
7. **Regenerate the docs pages** (if you want) from the platform folder:
   ```powershell
   python demo\\arabic-newsroom\\tools\\gen-docs.py <docs-root>
   ```

:::caution
`reset -Force` deletes **all** demo data and changes the password. Do not do it an hour before a demo; test your changes the day before.
:::

## Tips

- Change a little each time and run `start`: you learn which edit broke the seed.
- Newsroom stories go through the Elsa workflow, so they take minutes to appear; Content stories appear at once.
- Do not put real customers' names or data in files pushed to a public repository.

Next: [Tutorial 5](/demo/tutorial-5-record/).
"""))

tut(5, 'record', ('الدرس 5: سجّل فيديو للعرض', 'من تجربة عشر ثوانٍ إلى ملف WebM جاهز للإرسال.', """
**المدة:** 15 دقيقة · **المستوى:** متوسط · **ما ستتعلمه:** تسجيل العرض يدوياً بالمسجّل العائم، وآلياً بـ Playwright. التفاصيل الكاملة في [تسجيل الفيديو](/ar/demo/recording/).

## أ. التسجيل اليدوي

1. افتح الكونسول في **Chrome أو Edge**: `http://localhost:5180/demo/index.html`.
2. اضغط **● تسجيل** واختر **علامة تبويب** التطبيق (فعّل صوت التبويب إن أردت).
3. اضغط **⧉ نافذة عائمة** فتظهر نافذة صغيرة فوق الباقي فيها المشهد الحالي و«السابق» و«التالي».
4. افتح المشهد من النافذة العائمة وقدّم كما في السيناريو.
5. اضغط **■ إيقاف**. يُحفظ `fajr-demo-<المشهد>-<الوقت>.webm` في التنزيلات.
6. شغّله في المتصفح أو VLC. للتحويل: `ffmpeg -i in.webm -c:v libx264 -crf 22 out.mp4`.

:::tip
جرّب 10 ثوانٍ أولاً وتأكد من الصورة والصوت قبل تسجيل عرض كامل.
:::

## ب. التسجيل الآلي

```powershell
cd demo\\arabic-newsroom\\walkthrough
npm install
npx playwright install chromium
node walkthrough.mjs --video --hold 2500 --only intro,org,newsroom
```

- يفتح كل مشهد بالمستخدم الصحيح، ويكتب شريطاً بعنوانه، ويلتقط صورة في `walkthrough/shots/`.
- الفيديو الكامل لكل المشاهد نحو 10 ميجابايت.
- أضف `--headed` لتراه يعمل، و`--hold 4000` لإبطائه.

## ماذا يغطي كل منهما

| | يدوي | آلي |
| --- | --- | --- |
| تعليق صوتي | ممكن | لا |
| تكرار نفس النتيجة | لا | نعم |
| يستعمل «التصرف باسم» | نعم | لا: يدخل كل مستخدم من جديد |

بعد الدروس الخمسة راجع [السيناريو الكامل](/ar/demo/walkthrough/) واختر المشاهد التي تناسب عميلك.
"""), ('Tutorial 5: record a video of the demo', 'From a ten-second test to a WebM file ready to send.', """
**Time:** 15 minutes · **Level:** intermediate · **You will learn:** to record the demo by hand with the floating recorder, and automatically with Playwright. Full details in [Record a video](/demo/recording/).

## A. Recording by hand

1. Open the console in **Chrome or Edge**: `http://localhost:5180/demo/index.html`.
2. Press **● Record** and choose the app's **tab** (tick tab audio if you want sound).
3. Press **⧉ floating window**: a small always-on-top window shows the current scene with Previous and Next.
4. Open the scene from the floating window and present as in the script.
5. Press **■ Stop**. `fajr-demo-<scene>-<time>.webm` is saved to Downloads.
6. Play it in a browser or VLC. To convert: `ffmpeg -i in.webm -c:v libx264 -crf 22 out.mp4`.

:::tip
Try 10 seconds first and check picture and sound before recording a whole demo.
:::

## B. Recording automatically

```powershell
cd demo\\arabic-newsroom\\walkthrough
npm install
npx playwright install chromium
node walkthrough.mjs --video --hold 2500 --only intro,org,newsroom
```

- It opens each scene as the right user, draws a caption with its title and captures a screenshot in `walkthrough/shots/`.
- The video of all scenes is about 10 MB.
- Add `--headed` to watch it and `--hold 4000` to slow it down.

## What each covers

| | By hand | Automatic |
| --- | --- | --- |
| Voice-over | possible | no |
| Same result each time | no | yes |
| Uses Act as | yes | no: it signs each user in again |

After the five tutorials read [The full script](/demo/walkthrough/) and pick the scenes that suit your customer.
"""))
