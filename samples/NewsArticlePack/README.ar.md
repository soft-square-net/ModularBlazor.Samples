# حزمة إعداد الخبر الصحفي

[English](README.md)

ليست وحدة: ملف واحد، [`news-article.pack.json`](news-article.pack.json)، يُعِدّ المستأجر لخبر صحفي قصير. ثبّته من
لوحة الإدارة (**الإدارة ← الحزم**) أو عبر بذرة المستأجر.

| ما تجلبه | الوحدة |
| --- | --- |
| حقل المنشور `sample.news-article` (بادئة الرابط `sample-news`) وحقل الكتلة `sample.news-paragraph` | DynamicFields |
| عرض `card` للخبر | DynamicFields |
| قالب الصفحة الافتراضي **News page (sample)** | ContentDesigner |
| قالب الكتلة **Lead** للفقرات على سطح المكتب | ContentDesigner |

تحتاج إلى المنصّة `1.0.0-preview.21` أو أحدث، مع إصدارين من DynamicFields وContentDesigner يشاركان في حزم الإعداد.
تثبيتها مرة أخرى لا يغيّر شيئاً. تبدأ مفاتيحها بـ `sample.` كي لا تتعارض مع المكتبة الأولية.
