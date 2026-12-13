# Source of scenes.json (and of the docs pages): python scenes-src.py > scenes.json   (UTF-8)
import json,sys
S=[]
def sc(id,mod,who,path,t_ar,t_en,steps_ar,steps_en,say_ar,say_en,minutes=3,optional=False):
    S.append(dict(id=id,module=mod,who=who,path=path,title={'ar':t_ar,'en':t_en},steps={'ar':steps_ar,'en':steps_en},say={'ar':say_ar,'en':say_en},minutes=minutes,optional=optional))
sc('intro','Platform','alfajr-admin','/','الصورة الكبيرة: غرفة أخبار كاملة على منصة واحدة','The big picture: a whole newsroom on one platform',
 ['سجّل الدخول باسم «ليلى المنصور» (alfajr-admin@modular.local) واكتب المؤسسة: alfajr.','افتح القائمة الجانبية وأشر إلى الوحدات: المؤسسة، الورديات، غرفة الأخبار، المحتوى، المصمم، البحث، القراء…','بدّل اللغة من قائمة الحساب بين العربية والإنجليزية ولاحظ انعكاس الواجهة.'],
 ['Sign in as Laila Al-Mansour (alfajr-admin@modular.local), organisation alfajr.','Open the side menu and point at the modules.','Switch the language from the account menu and watch the layout mirror.'],
 ['هذه صحيفة «الفجر» ومعها «الفجر الرياضي». كل ما سنراه وحدات مستقلة تعمل معاً: كل وحدة تُثبَّت وتُفعَّل بلا إعادة نشر المنصة.','لن نخرج ولن ندخل بكلمات مرور أخرى: سننتقل بين الزملاء بخاصية «التصرف باسم».'],
 ['This is Al-Fajr and its sport title. Every module installs and activates on its own.','We will never sign out: we travel between colleagues with Act as.'],2)
sc('actas','Impersonation','alfajr-admin','/impersonation','التصرف باسم: السفر بين الزملاء','Act as: travelling between colleagues',
 ['افتح «التصرف باسم» وانظر قائمة من يمكن التصرف باسمهم (من يحملون صلاحيات فقط).','اختر «وفاء كريم»، اكتب سبباً («عرض: مرحلة الكتابة») وأبقِ 30 دقيقة.','لاحظ الشريط الكهرماني أسفل الشاشة، ثم اضغط «العودة إليّ».'],
 ['Open Act as and read who can be acted as.','Pick Wafa Karim, give a reason, keep 30 minutes.','See the amber banner, then press Return to me.'],
 ['كل ما يُغيَّر أثناء التصرف يُسجَّل باسم الشخص «بواسطة» المدير، ويصل الشخص إشعار.','لا يمكن التصرف باسم مدير آخر، ولا يمكن فتح سجل التدقيق أثناء التصرف.'],
 ['Everything done while acting is recorded as that person, acted by the admin.','Nobody can act as another administrator.'],3)
sc('org','Organization','alfajr-admin','/organization','المؤسسة: الهيكل والمناصب','Organization: structure and positions',
 ['افتح الشجرة: المجموعة ← قطاع التحرير ← ديسك الأخبار ← الأقسام (المحليات، الاقتصاد، الرياضة).','افتح قسم المحليات: أعضاؤه ومناصبهم ( «مجدي ناصر» مدير القسم).','افتح «المناصب»: المنصب يحمل صلاحيات تسري في وحدته فقط.'],
 ['Open the tree: group, sector, newsdesk, sections.','Open Local News: people and positions.','Open Positions: a position carries rights for its unit only.'],
 ['مكان واحد يعرّف من ينتمي إلى أين؛ منه تتبع الورديات والموافقات والصلاحيات.','أعطِ شخصاً منصباً يحصل على صلاحياته في وحدته فقط، بلا تذكرة لقسم التقنية.'],
 ['One place defines who belongs where; shifts, approvals and rights follow it.','Give someone a position and they get its rights in that unit only.'],3)
sc('shifts','Shifts','manager','/shifts','الورديات: من في الخدمة الآن','Shifts: who is on duty',
 ['تصرّف باسم «مجدي ناصر» وافتح «الورديات»: وردية المحليات اليوم وجدولها.','تصرّف باسم «وفاء كريم» وافتح «ورديّاتي»: مسجّلة الحضور بدور «كاتب».','لاحظ أن صلاحية الكتابة تأتي من دور الوردية لهذه الوردية فقط.'],
 ['Act as Magdi Nasser and open Shifts.','Act as Wafa Karim and open My shifts: checked in as Writer.','The right to write comes from the shift role.'],
 ['العمل يذهب لمن هم في الوردية؛ وعند انتهائها تنتهي صلاحياتهم العملية معها.'],
 ['Work goes to whoever is on shift; when it ends, so do their working rights.'],3)
sc('keywords','Keywords + Taxonomies','designer','/keywords','الكلمات المفتاحية والتصنيفات','Keywords and taxonomies',
 ['تصرّف باسم «هالة منصور» وافتح «الكلمات المفتاحية»: مفاهيم بأسماء عربية وإنجليزية وبديلة ومخفية (الإسكندرية، الكورنيش…).','افتح مفهوماً: الاسم المفضل بكل لغة والمرادفات.','افتح «التصنيفات» (/taxonomies) وأشر إلى مخطط الأقسام.'],
 ['Act as Hala Mansour and open Keywords.','Open a concept: preferred names per language and aliases.','Open Taxonomies.'],
 ['الكلمات المفتاحية ثروة الأرشيف: بها يجد القارئ والبحث والإعلانات الخبر.'],
 ['Keywords are the archive’s wealth: readers, search and ads find stories through them.'],3)
sc('files','Storage + Media','writer','/files','الملفات والوسائط','Files and media',
 ['تصرّف باسم «وفاء كريم» وافتح «الملفات»: مجلد «غرفة الأخبار ← مكتب الصور» مشارك معها.','افتح ملف بيان صحفي له نسختان وارجع بين نسخه.','افتح «الوسائط» (/media): وصف الصورة وحقوقها وكلماتها.'],
 ['Act as Wafa Karim and open Files.','Open a press release with two versions.','Open Media: description, rights, keywords.'],
 ['مستكشف الملفات هو المكان الوحيد للرفع والتنزيل؛ باقي الوحدات تفتحه لاختيار الملف.','سؤال ماجد (بلا صلاحيات) لا يرى المجلد: جرّبه بـ«التصرف باسم».'],
 ['The file explorer is the only place to upload and download; other modules open it to pick a file.'],4)
sc('newsroom','NewsRoom','reporter','/newsroom/proposals','غرفة الأخبار: من الفكرة إلى المشروع','NewsRoom: from idea to project',
 ['تصرّف باسم «يوسف الحداد»: «غرفة الأخبار ← مقترح جديد» بعنوان وملخص لقسم المحليات ثم أرسله.','تصرّف باسم «منى الشريف»: «قائمة الاعتماد» فيها ثلاثة مقترحات وحدها.','افتح مقترحاً، اختر نوع الخبر «خبر تحريري»، ثم مسار العمل (يظهر المسموح لهذا القسم فقط) واعتمد.','افتح «المشاريع»: المرحلة والمهلة المحسوبة من زمن معالجة القسم.'],
 ['Act as Youssef: New proposal for Local News, submit.','Act as Mona: the moderation queue.','Open one proposal, choose the post kind and workflow, approve.','Open Projects: stage and end time.'],
 ['لكل خبر مالك ومرحلة ومهلة؛ لا أحد يسأل أين المادة.'],
 ['Every story has an owner, a stage and a deadline.'],5)
sc('workflows','Elsa workflows','moderator','/my-work','مسارات العمل (Elsa): قرارات ومهل ومساءلة','Elsa workflows: decisions, deadlines, accountability',
 ['تصرّف باسم «منى»، افتح «عملي»: مهمة «سلّم» لخبر الترام: اقرأ ما سيحدث بكل إجابة ثم أجب.','تصرّف باسم «رنا عزيز»: مهمة المراجعة لخبر العيادة: اعتمد.','تصرّف باسم «دينا فاروق»: مهمة النشر: انشر الآن أو جدول أو أعد بسبب.','الصق عنوان مهمة بغير صاحبها: تظهر رسالة «هذا السؤال ليس موجهاً إليك».','تصرّف باسم «منى»: مهمة فريق السباحة متأخرة، وتُعلَّم ولا تُنشر تلقائياً.','كمدير: افتح Elsa Studio من صفحة الروابط: التعريفات والتشغيلات بالعربية.'],
 ['Act as Mona: My work, answer the Hand in task.','Act as Rana: approve the review task.','Act as Dina: publish, schedule or send back with a reason.','Open a task as the wrong person: refused.','The sport task is overdue: flagged, never auto-published.','Open Elsa Studio.'],
 ['العملية مرسومة لا مبرمجة: الناس يتلقون سؤالاً واضحاً بعواقبه، وكل خطوة قابلة للتتبع.'],
 ['The process is drawn, not hard-coded; every step is traceable.'],8)
sc('locks','Content','desk','/contents/posts/{locked}','المحتوى: الكتابة والأقفال والمراجعة','Content: writing, locks and review',
 ['تصرّف باسم «وفاء»: افتح «المخبز القديم يتحول إلى مطبخ مجتمعي»: المحتوى مقفل باسمها.','عُد وتصرّف باسم «دينا»: افتح الخبر نفسه: شريط يخبرها من يحمل القفل وحتى متى.','افتح خبراً منشوراً: السجل يبيّن كل خطوة ومن فعلها ومن تصرف نيابة عنه.'],
 ['Act as Wafa: the bakery story is locked to her.','Act as Dina: the banner says who holds the lock.','Open a published post: the history.'],
 ['الكتّاب يكتبون، والمراجعون يراجعون، والديسك ينشر، والسجل يحفظ من فعل ماذا.'],
 ['Writers write, reviewers review, the desk publishes, the record shows who did what.'],4)
sc('designer','Content Designer','designer','/contentdesigner/studio-new/{post}','مصمم المحتوى: خبر واحد بأربع واجهات','Content Designer: one story, four layouts',
 ['تصرّف باسم «هالة منصور» وافتح «مهرجان الكورنيش» في الاستوديو.','بدّل بين الجوال والمكتب وAMP والتطبيق: التخطيط لكل عرض.','حرّك الصورة فوق الملخص وشاهد فحوص الصحة والسرعة.','احفظ تخطيطاً كقالب («خبر تتقدمه الصورة») وانشر التصميم.','بدّل من «المصمم» إلى «الكاتب» أعلى الاستوديو: صفحة كتابة هادئة، وقائمة «جاهز للإرسال»، وشريط جانبي (إضافة، وسائط، ذكاء اصطناعي، تحسين البحث، ملاحظات).'],
 ['Act as Hala: open the festival story in the studio.','Switch Mobile, Desktop, AMP, App.','Move the picture and watch the checks.','Save as a template and publish the design.','Switch from Designer to Writer at the top of the studio: a quiet writing page, the "Ready to send" list and the side rail.'],
 ['المحرر يضع التخطيط بلا مطوّر، والفحوص تحفظ الصفحات صحيحة وسريعة.'],
 ['Editors lay out stories without a developer; the checks keep pages valid and fast.'],5)
sc('dynamicfields','DynamicFields','designer','/dynamicfields','الحقول الديناميكية: نوع الخبر وحقوله','DynamicFields: the story type and its fields',
 ['افتح «الحقول الديناميكية»: نوع «خبر تحريري» وحقوله.','افتح المنشئ (/dynamicfields/build): أضف حقلاً وشاهد معاينة النموذج.','أشر إلى العروض (teaser وfull) وقواعد التحقق.'],
 ['Open DynamicFields: the story kind.','Open the builder: add a field and preview the form.','Point at the displays and validation.'],
 ['كل نوع محتوى يُصمَّم من الواجهة؛ النموذج والعرض وJSON-LD يولَّدون منه.'],
 ['Every content type is designed in the UI; form, display and JSON-LD come from it.'],4)
sc('seo','SEO','editor','/seo/policy','تحسين محركات البحث','SEO',
 ['تصرّف باسم «إيهاب السيد» وافتح «سياسة التحسين» (/seo/policy): قواعد وملفات تعريف.','افتح «التحويلات» (/seo/redirects): تحويل 301 لعنوان قديم.','افتح خبراً وانظر لوحة SEO واقتراحات الروابط الداخلية.'],
 ['Act as Ehab: the SEO policy.','Redirects: a 301.','Open a post and read the SEO panel.'],
 ['القواعد تُطبَّق قبل النشر لا بعده.'],
 ['Rules apply before publishing, not after.'],3)
sc('search','Search','reporter','/search','البحث','Search',
 ['تصرّف باسم «يوسف» وافتح «البحث» (/search) واكتب «الكورنيش».','جرّب بحثاً عربياً مع اختلاف الهمزات والتشكيل.','افتح «مشابه» لخبر.'],
 ['Act as Youssef, open Search, type Corniche.','Try Arabic spelling variants.','Open Similar.'],
 ['بحث نصي ودلالي على كل محتوى المؤسسة، ويحترم صلاحيات كل مستخدم.'],
 ['Text and semantic search over everything, respecting each user’s rights.'],3)
sc('ai','AI','alfajr-admin','/ai','الذكاء الاصطناعي المساعد','AI assistance',
 ['تصرّف باسم «وفاء» وافتح خبراً: «اقترح عنواناً/وصفاً» من لوحة الذكاء.','افتح «الخصوصية» (/ai/privacy): ما يُرسَل وما لا يُرسَل.','كمدير: «مزودو الذكاء» والاستخدام.'],
 ['Act as Wafa: ask AI to suggest a headline.','Open the privacy page.','As admin: providers and usage.'],
 ['الذكاء اقتراح لا قرار: يظهر مسوّدة يوافق عليها الإنسان.','يحتاج Ollama محلياً (النموذج qwen3:4b)؛ بدونه تُعرض شاشة «غير متاح».'],
 ['AI proposes; a human decides. Needs a local Ollama; without it the screens say unavailable.'],4,True)
sc('site','Site','desk','site:{story}','الموقع العام (بلا تسجيل دخول)','The public site',
 ['افتح صفحة خبر منشور من تبويب «روابط» في الكونسول (عنوانها /ar/news/التاريخ/المعرّف).','اعرض مصدر الصفحة: JSON-LD وhreflang، ثم نسخة AMP.','عُد للمصمم: غيّر ترتيب العناصر وانشر، ثم حدّث الصفحة.'],
 ['Open the story from the links page.','View source: JSON-LD, hreflang, AMP.','Change the design and publish; refresh.'],
 ['ما يُنشر في الاستوديو يظهر فوراً بنفس التصميم وبيانات منظّمة للمحركات.'],
 ['What is published in the studio shows up at once with structured data.'],4)
sc('readers','Readers + Audience','audience','/readers','القراء والنشرة البريدية','Readers and newsletter',
 ['تصرّف باسم «نادين رشدي» وافتح «القراء» (/readers): الأخبار المصدَّرة لخدمة القراء.','في الموقع العام اشترك بالنشرة بنموذج «النشرة» بإيميل تجريبي.','افتح صندوق Mailpit: رسالة تأكيد الاشتراك (double opt-in)، اضغط الرابط.','افتح «الجمهور» (/audience): المشترك والموافقات. موافقة معرّف الإعلان منفصلة وغير مفعّلة افتراضياً.','أرسل «تنبيهاً عاجلاً» من خبر.'],
 ['Act as Nadine, open Readers.','Subscribe on the public site.','Open Mailpit: confirm.','Open Audience: subscriber and consents.','Send a breaking alert.'],
 ['لا موافقة مسبقة التحديد؛ لا IP ولا بصمة جهاز؛ والبريد لا يُسجَّل في السجلات.','نص الموافقة مسودة لم يعتمدها قانونيّ بعد.'],
 ['No pre-ticked consent; no IP or device data; wording is a draft not yet lawyer-approved.'],5,True)
sc('ads','Ads Server','ads','/ads','خادم الإعلانات','Ads Server',
 ['تصرّف باسم «طارق الجمال» وافتح «الإعلانات» (/ads): مواضع الإعلان (slots) والأقسام.','افتح «الأسعار» و«السجل» و«التقارير».','في الموقع العام: مساحة إعلان داخل الخبر.'],
 ['Act as Tarek: open Ads.','Slots, pricing, history.','The ad slot in a story.'],
 ['الإعلان وحدة مثل غيرها: مساحاته تُعرَّف من الواجهة وتظهر في صفحات الموقع.'],
 ['Ads is a module like the others: slots are defined in the UI and appear on the site.'],4,True)
sc('archiving','Archiving','alfajr-admin','/archiving','الأرشفة','Archiving',
 ['افتح «الأرشيف» (/archiving): سجل الخبر المنشور ولقطاته.','افتح لقطة واقرأ تفاصيلها.','أشر إلى الاحتفاظ والحجز القانوني.'],
 ['Open Archiving: the record and its snapshots.','Open a snapshot.','Retention and legal hold.'],
 ['كل ما نُشر يُحفظ كما ظهر وقت النشر.'],
 ['Everything published is kept as it appeared at publish time.'],3)
sc('admin','Admin + Layouts','alfajr-admin','/','الإدارة والتخطيط: الوحدات والمظهر','Admin and layouts: modules and look',
 ['من «وحدات الخادم» و«وحدات العميل»: كل الوحدات مثبتة وفعّالة.','أشر إلى القوائم والتخطيط (Layouts) وهوية الصحيفة.','ختام: ما رأيناه وحدات تُركَّب كما يشاء العميل.'],
 ['Host modules and client modules: all active.','Menus, layouts, branding.','Closing.'],
 ['كل وحدة تُشترى أو تُبنى بمفردها وتنضم إلى المنصة بلا تعديل في الباقي.'],
 ['Every module is bought or built on its own and joins without touching the rest.'],3)
json.dump(S,sys.stdout,ensure_ascii=False,indent=1)
