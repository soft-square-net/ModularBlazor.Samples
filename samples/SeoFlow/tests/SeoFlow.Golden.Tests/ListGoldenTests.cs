using System.Text.Json.Nodes;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using soft.square.net.DynamicFields.Rendering;
using soft.square.net.DynamicFields.Rendering.JsonLd;
using soft.square.net.DynamicFields.Rendering.Lists;
using soft.square.net.DynamicFields.Rendering.Model;
using soft.square.net.DynamicFields.Rendering.Starters;

namespace soft.square.net.SeoFlow.Golden.Tests;

/// <summary>
/// Golden files for the list displays as a section page and a tag page show them (SEO phase 3): every starter post kind
/// in one list, through <see cref="DisplayPageRenderer.RenderListAsync"/> as Content's public lists render their items,
/// with each list display, in English and Arabic. One file per display and language,
/// Golden/list.{display}.{language}.json: each item's SEO facts, then the JSON-LD of the section page's second page and of
/// the tag page (DynamicFields.Rendering's <see cref="SiteJsonLd"/>, which Module.Site's shapes follow).
/// </summary>
public sealed class ListGoldenTests
{
    private static readonly ServiceProvider Services = new ServiceCollection().AddLogging().BuildServiceProvider();

    private const string Origin = "https://news.example.test";

    public static TheoryData<string, string> DisplaysAndLanguages()
    {
        var data = new TheoryData<string, string>();
        foreach (var display in StarterListDisplays.All)
            foreach (var culture in GoldenTests.Languages)
                data.Add(display.Key, culture);
        return data;
    }

    /// <summary>The address of a post of a kind in a language's folder, news dated by the first publish (Content's addresses).</summary>
    private static string Address(string post, string culture) => post == "post.news"
        ? $"{Origin}/{culture}/news/2026/11/30/line-4"
        : $"{Origin}/{culture}/{post.Split('.')[1]}/line-4";

    private static RenderedList Render(string display, string culture, int level = 2) =>
        new DisplayPageRenderer(Services, NullLoggerFactory.Instance).RenderListAsync(new DisplayListRequest(
            [.. StarterDisplays.Posts.Select(p => new DisplayListItem(Samples.Content(p, culture), Address(p, culture)))],
            Samples.Catalog(), display, level, Device.Default, culture, Samples.Sources(culture),
            Samples.Page("post.news", culture))).GetAwaiter().GetResult();

    [Theory]
    [MemberData(nameof(DisplaysAndLanguages))]
    public void A_list_display_matches_its_golden_file(string display, string culture)
    {
        var list = Render(display, culture);
        var ar = culture == "ar";
        var sources = Samples.Sources(culture);
        var home = $"{Origin}/{culture}/";
        var homeCrumb = (ar ? "الرئيسية" : "Home", (string?)home);
        var site = ar ? "أخبار المثال" : "Example News";

        var section = $"{home}cities?page=2";
        var sectionName = ar ? "مدن – صفحة 2" : "Cities – page 2";
        var tag = $"{home}tags/cairo-metro";
        var concept = sources.Concept("kw-metro")!;

        var file = new JsonObject
        {
            ["display"] = list.Display,
            ["headingLevel"] = list.HeadingLevel,
            ["items"] = new JsonArray([.. list.Items.Select(i => (JsonNode)Facts(i))]),
            ["sectionPage"] = SiteJsonLd.CollectionPage(
                new CollectionPageInfo(section, sectionName, ar ? "أخبار المدن" : "News from the cities", culture,
                    SiteUrl: home, SiteName: site),
                list.ItemList(startPosition: 21),
                SiteJsonLd.BreadcrumbList(homeCrumb, (ar ? "مدن" : "Cities", null))),
            ["tagPage"] = SiteJsonLd.CollectionPage(
                new CollectionPageInfo(tag, concept.Name, null, culture, concept, home, site),
                list.ItemList(),
                SiteJsonLd.BreadcrumbList(homeCrumb, (concept.Name, null)))
        };
        GoldenTests.Golden($"list.{display}.{culture}", file);
    }

    /// <summary>What every item of a list keeps, whatever the kind and display.</summary>
    [Theory]
    [MemberData(nameof(DisplaysAndLanguages))]
    public void A_list_keeps_the_seo_rules(string display, string culture)
    {
        var list = Render(display, culture, level: 3);
        list.Items.Count.ShouldBe(StarterDisplays.Posts.Count());
        foreach (var item in list.Items)
        {
            // The item's title at the list's level and never an h1: the page has its own.
            var levels = SeoFacts.HeadingLevels(item.Html);
            levels.ShouldNotBeEmpty(item.Url);
            levels[0].ShouldBe(3, item.Url);
            levels.ShouldAllBe(l => l >= 3);

            var body = SeoFacts.Body(item.Html);
            body.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")).ShouldContain(item.Url);
            foreach (var img in body.QuerySelectorAll("img"))
            {
                img.GetAttribute("loading").ShouldBe("lazy", item.Url);
                img.HasAttribute("width").ShouldBeTrue();
                img.HasAttribute("height").ShouldBeTrue();
                img.HasAttribute("alt").ShouldBeTrue();
                img.HasAttribute("srcset").ShouldBeTrue($"{item.Url}: {img.GetAttribute("src")} has no srcset");
                img.HasAttribute("sizes").ShouldBeTrue();
            }
        }
    }

    private static JsonObject Facts(RenderedListItem item)
    {
        var body = new HtmlParser().ParseDocument($"<html><body>{item.Html}</body></html>").Body!;
        var images = new JsonArray();
        foreach (var img in body.QuerySelectorAll("img"))
        {
            var o = new JsonObject();
            foreach (var attr in (string[])["src", "width", "height", "alt", "loading", "sizes"])
                if (img.GetAttribute(attr) is { } v) o[attr] = v;
            if (img.GetAttribute("srcset") is { } srcset)
            {
                var parts = srcset.Split(", ");
                o["srcset"] = parts.Length == 1 ? parts[0] : $"{parts.Length}: {parts[0]} … {parts[^1]}";
            }
            images.Add(o);
        }
        return new JsonObject
        {
            ["url"] = item.Url,
            ["display"] = item.Report.StarterLayout ? "starter layout" : $"{item.Report.Display}{(item.Report.StarterDisplay ? " (starter)" : $" r{item.Report.Revision}")}",
            ["headings"] = new JsonArray([.. body.QuerySelectorAll("h1,h2,h3,h4,h5,h6").Select(h => (JsonNode)$"{h.LocalName}: {h.TextContent.Trim()}")]),
            ["summary"] = new JsonArray([.. body.QuerySelectorAll("[data-df-property=description]").Select(t => (JsonNode)t.TextContent.Trim())]),
            ["images"] = images,
            ["times"] = new JsonArray([.. body.QuerySelectorAll("time").Select(t => (JsonNode)$"{t.GetAttribute("data-df-property")}: {t.GetAttribute("datetime")} \"{t.TextContent.Trim()}\"")])
        };
    }
}
