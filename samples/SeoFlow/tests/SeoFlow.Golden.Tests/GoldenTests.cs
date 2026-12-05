using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using soft.square.net.DynamicFields.Rendering;
using soft.square.net.DynamicFields.Rendering.Model;
using soft.square.net.DynamicFields.Rendering.Starters;

namespace soft.square.net.SeoFlow.Golden.Tests;

/// <summary>
/// Golden files for the starter displays: every display of <see cref="StarterDisplays.All"/>, in every device and in
/// English and Arabic. A post kind's displays render as the post's page (<c>full</c>, as Content's render endpoint and
/// Module.Seo's checks do, and the reader formats <c>full-{name}</c>) or in a list (card, teaser, list item); a block's
/// in a list. One file per field and language,
/// Golden/{field}.{language}.json: display → device → SEO facts, where a device whose facts equal Default's says so.
/// <c>UPDATE_GOLDEN=1</c> rewrites the files; a missing file is written and fails the test.
/// </summary>
public sealed class GoldenTests
{
    private static readonly ServiceProvider Services = new ServiceCollection().AddLogging().BuildServiceProvider();

    public static readonly string[] Languages = ["en", "ar"];

    public static TheoryData<string, string> FieldsAndLanguages()
    {
        var data = new TheoryData<string, string>();
        foreach (var field in StarterDisplays.All.Select(d => d.Field).Distinct().Order(StringComparer.Ordinal))
            foreach (var culture in Languages)
                data.Add(field, culture);
        return data;
    }

    public static TheoryData<string, string, Device> PostPages()
    {
        var data = new TheoryData<string, string, Device>();
        foreach (var post in StarterDisplays.Posts)
            foreach (var culture in Languages)
                foreach (var device in Enum.GetValues<Device>())
                    data.Add(post, culture, device);
        return data;
    }

    public static RenderedDisplay Render(string field, string key, string culture, Device device)
    {
        var page = Samples.Field(field).CanBeRoot && (key == "full" || key.StartsWith("full-", StringComparison.Ordinal));
        var request = new DisplayRenderRequest(Samples.Content(field, culture), Samples.Catalog(), key, device, culture,
            page ? RenderMode.Page : RenderMode.List, Samples.Sources(culture), Samples.Page(field, culture));
        return new DisplayPageRenderer(Services, NullLoggerFactory.Instance).RenderAsync(request).GetAwaiter().GetResult();
    }

    [Fact]
    public void Every_starter_field_is_in_the_fixtures()
    {
        foreach (var display in StarterDisplays.All)
            Samples.Fields.ShouldContain(f => f.Key == display.Field, $"{display.Field} is not in Fixtures/starter-fields.json");
    }

    [Theory]
    [MemberData(nameof(FieldsAndLanguages))]
    public void Starter_displays_match_their_golden_file(string field, string culture)
    {
        var file = new JsonObject();
        foreach (var display in StarterDisplays.All.Where(d => d.Field == field).OrderBy(d => d.Key, StringComparer.Ordinal))
        {
            var devices = new JsonObject();
            JsonObject? byDefault = null;
            foreach (var device in Enum.GetValues<Device>())
            {
                var rendered = Render(field, display.Key, culture, device);
                rendered.Report.StarterDisplay.ShouldBeTrue($"{field} {display.Key} {device}: the starter display was not used");
                var facts = SeoFacts.Of(rendered);
                if (byDefault is null) byDefault = facts;
                else if (JsonNode.DeepEquals(Without(facts, "tree"), Without(byDefault, "tree")))
                {
                    devices[Name(device)] = $"same as default ({rendered.Report.Tree} tree)";
                    continue;
                }
                devices[Name(device)] = facts;
            }
            file[display.Key] = devices;
        }
        Golden($"{field}.{culture}", file);
    }

    /// <summary>The "Done means" of the SEO rollout, on every post kind's page in every device and language.</summary>
    [Theory]
    [MemberData(nameof(PostPages))]
    public void A_post_page_keeps_the_seo_rules(string post, string culture, Device device)
    {
        var rendered = Render(post, "full", culture, device);
        var body = SeoFacts.Body(rendered.Html);

        // One h1, the headline; heading levels never skip on the way down.
        var levels = SeoFacts.HeadingLevels(rendered.Html);
        levels.Count(l => l == 1).ShouldBe(1);
        levels[0].ShouldBe(1);
        for (var i = 1; i < levels.Count; i++)
            levels[i].ShouldBeLessThanOrEqualTo(levels[i - 1] + 1, $"heading {i} skips a level");

        // Images: size and alternative text always; srcset and sizes on the web (AMP has its own responsive layout).
        var images = body.QuerySelectorAll("img, amp-img").ToList();
        images.ShouldNotBeEmpty();
        foreach (var img in images)
        {
            img.HasAttribute("width").ShouldBeTrue();
            img.HasAttribute("height").ShouldBeTrue();
            img.HasAttribute("alt").ShouldBeTrue();
            img.HasAttribute("srcset").ShouldBeTrue($"{img.GetAttribute("src")} has no srcset");
            if (!rendered.Amp) img.HasAttribute("sizes").ShouldBeTrue($"{img.GetAttribute("src")} has no sizes");
        }

        // The head: title, description, canonical, hreflang for both languages, Open Graph and X, JSON-LD.
        var head = rendered.Head.ShouldNotBeNull();
        var html = head.ToHtml();
        html.ShouldContain("<title>");
        head.Meta("description").ShouldNotBeNull();
        head.Links("canonical").Count().ShouldBe(1);
        head.Links("alternate").Select(l => l["hreflang"]).ShouldBe(["ar", "en", "x-default"]);
        head.Meta("og:title").ShouldNotBeNull();
        head.Meta("og:image").ShouldNotBeNull();
        head.Meta("twitter:card").ShouldNotBeNull();
        var jsonLd = head.JsonLd.ShouldNotBeNull();
        jsonLd.ToJsonString().ShouldContain("\"@context\"");
    }

    private static string Name(Device device) => device.ToString().ToLowerInvariant();

    private static JsonObject Without(JsonObject facts, string key)
    {
        var copy = (JsonObject)facts.DeepClone();
        copy.Remove(key);
        return copy;
    }

    internal static void Golden(string name, JsonObject facts)
    {
        var path = Path.Combine(Samples.Here(), "Golden", name + ".json");
        var actual = SeoFacts.Pretty(facts).ReplaceLineEndings("\n") + "\n";
        if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual);
            return;
        }
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual);
            Assert.Fail($"Golden file {name}.json was missing and has been written; review it and run again.");
        }
        File.ReadAllText(path).ReplaceLineEndings("\n").ShouldBe(actual, $"Golden file {name}.json differs (UPDATE_GOLDEN=1 rewrites it).");
    }
}
