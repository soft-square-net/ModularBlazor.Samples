using System.Text.Json;
using System.Text.Json.Nodes;
using soft.square.net.DynamicFields.Rendering.Catalog;
using soft.square.net.DynamicFields.Rendering.Host;
using soft.square.net.DynamicFields.Rendering.Model;

namespace soft.square.net.SeoFlow.Golden.Tests;

/// <summary>
/// What the golden files render: the starter fields as the DynamicFields API serves them (Fixtures/starter-fields.json,
/// <c>GET /api/dynamicfields/fields/{key}/versions/{latest}</c> of each starter field: the post kinds at version 2, whose
/// blocks sit in one <c>block.body</c>), a sample content of every field in
/// English and Arabic, the images, files, concepts and authors those samples name, and the page they are shown on.
/// </summary>
public static class Samples
{
    public static IReadOnlyList<RenderField> Fields { get; } = LoadFields();

    public static RenderField Field(string key) => Fields.Single(f => f.Key == key);

    /// <summary>Every starter field at its latest version; displays come from the renderer's starter library (no tenant display).</summary>
    public static RenderCatalog Catalog()
    {
        var catalog = new RenderCatalog();
        foreach (var field in Fields) catalog.Add(field);
        return catalog;
    }

    private static IReadOnlyList<RenderField> LoadFields()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "starter-fields.json");
        if (!File.Exists(path)) path = Path.Combine(Here(), "Fixtures", "starter-fields.json");
        return JsonSerializer.Deserialize<List<RenderField>>(File.ReadAllText(path), RenderJson.Options)!;
    }

    internal static string Here([System.Runtime.CompilerServices.CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    // ---- Contents ----

    /// <summary>
    /// A sample content of a field in a language: every value the field has (but members, which need a directory, and the
    /// seo group's own overrides, so the head shows what it derives), and one child of each kind the field accepts. A post's
    /// blocks are under its body, so blocks are two levels down.
    /// </summary>
    public static RenderContent Content(string fieldKey, string culture, int depth = 0, string id = "root")
    {
        var field = Field(fieldKey);
        var values = new JsonObject();
        foreach (var p in field.Properties)
            if (Value(field, p, culture) is { } v) values[p.Key] = v;

        List<RenderContent>? children = null;
        if (field.Children is { Count: > 0 } rules && depth < 3)
        {
            children = [];
            var n = 0;
            foreach (var rule in rules)
            {
                // A section holds a section: one level is enough to show the outline.
                if (rule.FieldKey == fieldKey && depth > 0) continue;
                children.Add(Content(rule.FieldKey, culture, depth + 1, $"{id}-{++n}"));
                if (fieldKey == "block.gallery") children.Add(Content(rule.FieldKey, culture, depth + 1, $"{id}-{++n}"));
            }
        }

        return new RenderContent(fieldKey, field.Version, JsonSerializer.SerializeToElement(values), default, children, id);
    }

    private static JsonNode? Value(RenderField field, RenderProperty p, string culture)
    {
        var ar = culture == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var isPost = field.CanBeRoot;
        var isGalleryImage = field.Key == "block.image";

        return (p.Key, p.Kind) switch
        {
            // The post's own values.
            ("headline", _) => T($"Cairo opens metro Line 4 ({Kind(field)})", $"افتتاح الخط الرابع لمترو القاهرة ({Kind(field)})"),
            ("description", _) when isPost => T("The new line links Giza to New Cairo and will carry a million riders a day.",
                "يربط الخط الجديد الجيزة بالقاهرة الجديدة ويخدم مليون راكب يوميا."),
            ("description", _) => T("A short description of this part.", "وصف قصير لهذا الجزء."),
            ("image", _) when isPost => "img-lead",
            ("image", _) => isGalleryImage ? "img-station" : "img-lead",
            ("imageAlt", _) => T("A train at a Line 4 platform", "قطار على رصيف محطة الخط الرابع"),
            ("author", _) => new JsonArray(T("Sara Adel", "سارة عادل")),
            ("datePublished", _) => "2026-11-30T08:00:00+02:00",
            ("dateModified", _) => "2026-11-30T10:30:00+02:00",
            ("uploadDate", _) => "2026-11-29T18:00:00+02:00",
            ("section", _) => "term-cities",
            ("keywords", _) => new JsonArray("kw-metro", "kw-transport"),
            ("about", _) => new JsonArray("kw-metro"),
            ("dateline", _) => T("CAIRO", "القاهرة"),
            ("isAccessibleForFree", _) => true,
            ("itemReviewed", _) => T("The Line 4 trains", "قطارات الخط الرابع"),
            ("reviewRating", _) => 4.5,
            ("embedUrl", _) => "https://player.example.test/line-4",
            // The seo group: only the social image, so og:image differs from the lead image; the rest is derived.
            ("ogImage", _) => "img-social",
            ({ } k, _) when p.Group == "seo" => null,
            // Blocks.
            ("text", PropertyKind.RichText) => T("<p>Line 4 opened <strong>today</strong>.</p>", "<p>افتتح <strong>الخط الرابع</strong> اليوم.</p>"),
            ("text", _) when field.Key == "block.heading" => T("The stations", "المحطات"),
            ("text", _) when field.Key == "block.quote" => T("It is a great day for the city", "إنه يوم عظيم للمدينة"),
            ("text", _) => T("Read the timetable before you travel.", "اقرأ جدول المواعيد قبل السفر."),
            ("saidBy", _) => T("The minister of transport", "وزير النقل"),
            ("source", _) => "https://news.example.test/en/news/minister",
            ("alt", _) => T("A new station", "محطة جديدة"),
            ("caption", _) => T("Giza station", "محطة الجيزة"),
            ("credit", _) => "Photo: M. Ali",
            ("video", _) => "vid-ride",
            ("audio", _) => "aud-interview",
            ("thumbnail", _) => "img-station",
            ("title", _) => field.Key switch
            {
                "block.gallery" => T("Pictures", "صور"),
                "block.audio" => T("The interview", "المقابلة"),
                _ => T("A ride on Line 4", "جولة في الخط الرابع")
            },
            ("duration", _) => "PT4M30S",
            ("transcript", _) => T("<p>Welcome aboard.</p>", "<p>أهلا بكم.</p>"),
            ("heading", _) => T("The digging", "الحفر"),
            ("anchor", _) => "digging",
            // Members need the platform's directory; anything else is left empty.
            _ => null
        };
    }

    private static string Kind(RenderField field) => field.Key.Split('.')[1];

    // ---- What the samples name ----

    private static readonly int[] Widths = [320, 640, 960, 1200, 1280, 1920];

    private static readonly (string Name, double Ratio)[] Ratios =
        [("16:9", 16 / 9.0), ("4:3", 4 / 3.0), ("1:1", 1), ("1.91:1", 40 / 21.0), ("3:4", 0.75)];

    /// <summary>An image as Storage's info route describes it (<c>GET /api/storage/images/{tenant}/{fileId}</c>), read the way hosts read it.</summary>
    public static RenderImage Image(string id, int width, int height, string slug)
    {
        var crops = new JsonArray
        {
            Crop("original", Math.Round(width / (double)height, 4), Widths.Where(w => w <= width).Select(w => (w, (int)Math.Round(w * height / (double)width))))
        };
        foreach (var (name, ratio) in Ratios)
        {
            var maxWidth = Math.Min(width, (int)(height * ratio));
            crops.Add(Crop(name, Math.Round(ratio, 4), Widths.Where(w => w <= maxWidth).Select(w => (w, (int)Math.Round(w / ratio)))));
        }
        var info = new JsonObject
        {
            ["fileId"] = id, ["name"] = slug + ".jpg", ["width"] = width, ["height"] = height, ["focalX"] = 0.5, ["focalY"] = 0.5,
            ["hasFocalPoint"] = false, ["version"] = "v1abc", ["slug"] = slug, ["formats"] = new JsonArray("webp", "jpg"),
            ["path"] = $"/api/storage/public/acme/{id}", ["crops"] = crops
        };
        return RenderImage.FromStorage(JsonSerializer.SerializeToElement(info));

        static JsonObject Crop(string name, double ratio, IEnumerable<(int W, int H)> sizes) => new()
        {
            ["name"] = name, ["ratio"] = ratio,
            ["sizes"] = new JsonArray([.. sizes.Select(s => (JsonNode)new JsonObject { ["width"] = s.W, ["height"] = s.H })])
        };
    }

    public static RenderSources Sources(string culture) => new()
    {
        AssetOrigin = "https://api.example.test",
        Images = new Dictionary<string, RenderImage>
        {
            ["img-lead"] = Image("img-lead", 2400, 1600, "cairo-metro-line-4"),
            ["img-station"] = Image("img-station", 1600, 1067, "station"),
            ["img-social"] = Image("img-social", 1920, 1080, "metro-social")
        },
        Files = new Dictionary<string, RenderFile>
        {
            ["vid-ride"] = new("https://api.example.test/api/storage/public/acme/vid-ride/ride.mp4", "ride.mp4", "video/mp4", 1920, 1080),
            ["aud-interview"] = new("https://api.example.test/api/storage/public/acme/aud-interview/interview.mp3", "interview.mp3", "audio/mpeg")
        },
        Concepts = new Dictionary<string, RenderConcept>
        {
            ["kw-metro"] = new(culture == "ar" ? "مترو القاهرة" : "Cairo Metro", "Organization", null,
                ["https://www.wikidata.org/wiki/Q11887"], $"https://news.example.test/{culture}/tags/cairo-metro"),
            ["kw-transport"] = new(culture == "ar" ? "النقل" : "Transport", Url: $"https://news.example.test/{culture}/tags/transport"),
            ["term-cities"] = new(culture == "ar" ? "مدن" : "Cities", Url: $"https://news.example.test/{culture}/cities")
        },
        Authors = new Dictionary<string, RenderPerson>
        {
            ["Sara Adel"] = new("Sara Adel", "https://news.example.test/en/authors/sara-adel"),
            ["سارة عادل"] = new("سارة عادل", "https://news.example.test/ar/authors/sara-adel")
        }
    };

    /// <summary>The post's page: published in both languages, AMP on, as Content's render endpoint describes it.</summary>
    public static PageInfo Page(string fieldKey, string culture) => new()
    {
        Url = $"https://news.example.test/{culture}/{Kind(Field(fieldKey))}/line-4",
        AmpUrl = $"https://news.example.test/{culture}/{Kind(Field(fieldKey))}/line-4/amp",
        AmpEnabled = true,
        Translations = new Dictionary<string, string>
        {
            ["en"] = $"https://news.example.test/en/{Kind(Field(fieldKey))}/line-4",
            ["ar"] = $"https://news.example.test/ar/{Kind(Field(fieldKey))}/line-4"
        },
        OriginalLanguage = "en",
        SiteName = culture == "ar" ? "أخبار المثال" : "Example News",
        TitleTemplates = new Dictionary<string, string> { ["en"] = "{title} | {site}", ["ar"] = "{title} - {site}" },
        XSite = "examplenews",
        Publisher = new RenderPublisher("Example News", "https://news.example.test", "https://news.example.test/logo.png", 600, 60),
        Now = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero)
    };
}
