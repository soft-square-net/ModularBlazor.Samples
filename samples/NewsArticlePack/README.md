# News article configuration pack

[العربية](README.ar.md)

Not a module: one file, [`news-article.pack.json`](news-article.pack.json), that sets a tenant up for a short news
story. Install it in the admin area (**Administration → Packs**) or through a tenant seed.

| It brings | Module |
| --- | --- |
| Post field `sample.news-article` (URL prefix `sample-news`) and block field `sample.news-paragraph` | DynamicFields |
| A `card` display of the article | DynamicFields |
| The default page template **News page (sample)** | ContentDesigner |
| The block template **Lead** for paragraphs on desktop | ContentDesigner |

Needs the platform `1.0.0-preview.21` or newer, with DynamicFields and ContentDesigner versions that take part in
configuration packs. Installing it again changes nothing. The keys start with `sample.` so they do not collide with
the starter library.
