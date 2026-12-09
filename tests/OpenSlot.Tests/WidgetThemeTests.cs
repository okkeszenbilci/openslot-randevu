using System.Text.RegularExpressions;
using OpenSlot.Api.Api;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Templates;

namespace OpenSlot.Tests;

/// <summary>Sektöre özel widget tasarımları: sunucudaki liste, şablonlar ve widget CSS'i birbiriyle tutarlı mı.</summary>
public class WidgetThemeTests
{
    private static readonly Lazy<string> WidgetJs = new(() =>
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "src", "OpenSlot.Api", "wwwroot", "widget", "openslot.js");
            if (File.Exists(path)) return File.ReadAllText(path);
        }
        throw new FileNotFoundException("openslot.js bulunamadı");
    });

    public static IEnumerable<object[]> ThemeKeys() => WidgetThemes.All.Select(t => new object[] { t.Key });

    [Fact]
    public void Anahtarlar_benzersiz_ve_varsayilan_listede()
    {
        Assert.Equal(WidgetThemes.All.Count, WidgetThemes.All.Select(t => t.Key).Distinct().Count());
        Assert.NotNull(WidgetThemes.Find(WidgetThemes.Default));
        Assert.Equal("berber", WidgetThemes.Find(" BERBER ")!.Key);
        Assert.Null(WidgetThemes.Find("uzay"));
        Assert.Null(WidgetThemes.Find(null));
    }

    [Theory]
    [MemberData(nameof(ThemeKeys))]
    public void Her_tasarimin_widgette_karsiligi_var(string key)
    {
        var theme = WidgetThemes.Find(key)!;
        Assert.Matches("^#[0-9A-F]{6}$", theme.Color);
        Assert.Equal(3, theme.Swatch.Length);
        // Widget bu anahtarı tanır (THEMES haritası) ve modern dışındakilerin kendi CSS bloğu vardır.
        Assert.Matches(new Regex($@"\b{Regex.Escape(key)}: \{{ surface: '#[0-9a-f]{{6}}'(, dark: true)? \}}"), WidgetJs.Value);
        Assert.Equal(theme.Dark, Regex.IsMatch(WidgetJs.Value, $@"\b{Regex.Escape(key)}: \{{ surface: '#[0-9a-f]{{6}}', dark: true \}}"));
        if (key != WidgetThemes.Default) Assert.Contains($".box.t-{key} {{", WidgetJs.Value);
    }

    [Fact]
    public void Widget_sunucunun_bilmedigi_tasarim_tanimlamaz()
    {
        var map = Regex.Match(WidgetJs.Value, @"const THEMES = \{(.*?)\n  \};", RegexOptions.Singleline).Groups[1].Value;
        var keys = Regex.Matches(map, @"(\w+): \{").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(WidgetThemes.All.Select(t => t.Key).Order(), keys.Order());
    }

    public static IEnumerable<object[]> TemplateKeys() => SectorTemplates.All.Select(t => new object[] { t.Key });

    [Theory]
    [MemberData(nameof(TemplateKeys))]
    public void Her_sektor_sablonu_kendi_tasarimiyla_gelir(string key)
    {
        var template = SectorTemplates.Find(key)!;
        Assert.NotNull(WidgetThemes.Find(template.Theme));
        Assert.NotEqual(WidgetThemes.Default, template.Theme);
        var tenant = new Tenant { Name = "Test", Slug = "test" };
        template.ApplyTo(tenant);
        Assert.Equal(template.Theme, tenant.Theme);
    }

    [Fact]
    public void Sektor_sablonlari_farkli_tasarimlar_kullanir()
    {
        Assert.True(SectorTemplates.All.Count >= 15);
        Assert.Equal(SectorTemplates.All.Count, SectorTemplates.All.Select(t => t.Theme).Distinct().Count());
    }

    [Fact]
    public void Vitrin_isletmeleri_gecerli_ve_benzersiz()
    {
        Assert.All(DemoSeeder.Showcase, x =>
        {
            Assert.NotNull(SectorTemplates.Find(x.Template));
            Assert.Null(Validation.ValidateSlug(x.Slug));
        });
        Assert.Equal(DemoSeeder.Showcase.Count, DemoSeeder.Showcase.Select(x => x.Slug).Distinct().Count());
    }

    [Fact]
    public void Ayarlarda_bilinmeyen_tasarim_reddedilir()
    {
        var dto = new TenantSettingsDto("İşletme", "Europe/Istanbul", "TRY", "#123456");
        Assert.Null(Validation.ValidateTenantSettings(dto));
        Assert.Null(Validation.ValidateTenantSettings(dto with { Theme = "dovme" }));
        Assert.NotNull(Validation.ValidateTenantSettings(dto with { Theme = "yok-boyle-tema" }));
    }
}
