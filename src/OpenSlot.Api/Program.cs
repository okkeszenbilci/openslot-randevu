using OpenSlot.Api.Legal;
using OpenSlot.Api.Sites;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerUI;
using OpenSlot.Api.Api;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Data;
using OpenSlot.Api.Hosting;

var builder = WebApplication.CreateBuilder(args);
// Production:Strict=true (docker-compose.prod.yml) ise demo/geliştirme değerleriyle açılmaz.
Deployment.EnsureProductionReady(builder.Configuration);

builder.Services.AddDbContext<OpenSlotDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("OpenSlot")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<BookingEngine>();
builder.Services.AddScoped<WaitlistNotifier>();
// HİZ-08: saati gelmiş, onaylanmamış talepleri kapatır.
builder.Services.AddHostedService<PendingExpiryWorker>();
// KVK-04: saklama süresi (otomatik anonimleştirme).
builder.Services.AddScoped<OpenSlot.Api.Privacy.RetentionService>();
builder.Services.AddHostedService<OpenSlot.Api.Privacy.RetentionWorker>();

// ------------------------------------------------------------------ Bildirimler (BİL-01..05)
// Kanallar eklenti (adapter): yapılandırılmış olanlar kullanılır. E-posta: Notifications__Email__Host;
// SMS: Notifications__Sms__Provider=log (sahte sağlayıcı). Arka plan görevi hatırlatır ve yeniden dener.
builder.Services.Configure<OpenSlot.Api.Notifications.NotificationOptions>(builder.Configuration.GetSection("Notifications"));
builder.Services.AddSingleton<OpenSlot.Api.Notifications.INotificationChannel, OpenSlot.Api.Notifications.SmtpEmailChannel>();
builder.Services.AddSingleton<OpenSlot.Api.Notifications.INotificationChannel, OpenSlot.Api.Notifications.LogSmsChannel>();
// BİL-03: gerçek SMS işletmenin panelden bağladığı kendi Netgsm hesabıyla gider (SmsAccounts + NetgsmClient); WhatsApp (Notifications__WhatsApp__Provider=cloud | log).
builder.Services.AddHttpClient(nameof(OpenSlot.Api.Notifications.CloudWhatsAppChannel), c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddSingleton<OpenSlot.Api.Notifications.INotificationChannel, OpenSlot.Api.Notifications.LogWhatsAppChannel>();
builder.Services.AddSingleton<OpenSlot.Api.Notifications.INotificationChannel, OpenSlot.Api.Notifications.CloudWhatsAppChannel>();
builder.Services.AddScoped<OpenSlot.Api.Notifications.NotificationOutbox>();
// İşletmenin kendi Netgsm hesabı: şifre Data Protection ile şifreli; anahtarlar veritabanında (güncellemede kaybolmaz).
OpenSlot.Api.Notifications.SmsAccountsServiceCollection.AddSmsAccounts(builder.Services);
builder.Services.AddHostedService<OpenSlot.Api.Notifications.NotificationWorker>();
// ENT-02: webhook giden kutusu ve gönderim görevi.
builder.Services.Configure<OpenSlot.Api.Signup.SignupOptions>(builder.Configuration.GetSection("Signup"));
builder.Services.AddSingleton<OpenSlot.Api.Signup.SignupMailer>();
builder.Services.AddSingleton(new OpenSlot.Api.Notifications.EmailPreviews());
// İşletme siteleri: müşterinin kendi alan adı, DNS doğrulaması (Sites bölümü).
builder.Services.Configure<OpenSlot.Api.Sites.SiteOptions>(builder.Configuration.GetSection("Sites"));
builder.Services.Configure<OpenSlot.Api.Sites.PricingOptions>(builder.Configuration.GetSection("Pricing"));
builder.Services.Configure<OpenSlot.Api.Api.SupportOptions>(builder.Configuration.GetSection("Support"));
builder.Services.AddSingleton<OpenSlot.Api.Sites.IDomainResolver, OpenSlot.Api.Sites.DnsDomainResolver>();
builder.Services.AddSingleton<OpenSlot.Api.Sites.DomainVerifier>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient(OpenSlot.Api.Sites.LiveDomainRegistry.ClientName, c => c.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddSingleton<OpenSlot.Api.Sites.IDomainRegistry, OpenSlot.Api.Sites.LiveDomainRegistry>();
builder.Services.Configure<OpenSlot.Api.Integrations.WebhookOptions>(builder.Configuration.GetSection("Webhooks"));
builder.Services.AddScoped<OpenSlot.Api.Integrations.WebhookOutbox>();
builder.Services.AddSingleton<OpenSlot.Api.Integrations.WebhookSender>();
builder.Services.AddHostedService<OpenSlot.Api.Integrations.WebhookWorker>();
// TAK-02: dış takvim (Google / Outlook / Apple iCal) eşitlemesi.
builder.Services.Configure<OpenSlot.Api.Integrations.CalendarSyncOptions>(builder.Configuration.GetSection("CalendarSync"));
builder.Services.AddSingleton<OpenSlot.Api.Integrations.ICalendarFetcher, OpenSlot.Api.Integrations.HttpCalendarFetcher>();
builder.Services.AddScoped<OpenSlot.Api.Integrations.CalendarSyncService>();
builder.Services.AddHostedService<OpenSlot.Api.Integrations.CalendarSyncWorker>();
// Web Push: pencere kapalıyken masaüstü bildirimi. VAPID anahtarı ilk ihtiyaçta üretilip veritabanında saklanır.
builder.Services.Configure<OpenSlot.Api.Push.PushOptions>(builder.Configuration.GetSection("Push"));
builder.Services.AddSingleton<OpenSlot.Api.Push.VapidKeys>();
builder.Services.AddScoped<OpenSlot.Api.Push.PushSender>();
builder.Services.AddHttpClient(OpenSlot.Api.Push.PushSender.ClientName, c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddHostedService<OpenSlot.Api.Push.PushWorker>();
// Paketler: deneme bitiyor / bitti, eski koşullar bitiyor, aylık randevu sayısı aşıldı e-postaları.
builder.Services.AddHostedService<OpenSlot.Api.Plans.PlanWorker>();
// Platform yöneticisine Telegram bildirimi (yeni üyelik, destek talebi, paket isteği); bot konsoldan bağlanır.
OpenSlot.Api.Telegram.TelegramServices.AddTelegram(builder.Services);

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// ------------------------------------------------------------------ Kimlik doğrulama (YET-01..04)
// Anahtar koda yazılmaz: Jwt__Key ortam değişkeninden gelir. Yoksa uygulama açılmaz.
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
var tokenValidation = jwt.ValidationParameters();
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<PasswordService>();
// Varsayılan şema isteğe göre seçer: X-Api-Key başlığı varsa API anahtarı (ENT-01), yoksa JWT.
builder.Services.AddAuthentication("Smart")
    .AddPolicyScheme("Smart", "JWT veya API anahtarı", o => o.ForwardDefaultSelector = ctx =>
        ctx.Request.Headers.ContainsKey(ApiKeyFormat.HeaderName) ? ApiKeyAuthenticationHandler.SchemeName : JwtBearerDefaults.AuthenticationScheme)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SchemeName, null)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // claim adları token'daki gibi kalsın: sub, role, tenant_id
        o.TokenValidationParameters = tokenValidation;
        o.Events = new JwtBearerEvents
        {
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { error = "Bu işlem için giriş yapmalısınız." });
            }
        };
    });
builder.Services.AddAuthorization();

// ------------------------------------------------------------------ Hız sınırı (YET-05)
// IP başına dakikalık sabit pencere. Ters vekil arkasında gerçek istemci IP'si için ReverseProxy__Enabled (aşağıda).
var limits = builder.Configuration.GetSection("RateLimit");
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = async (ctx, ct) =>
        await ctx.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Çok fazla istek. Lütfen biraz sonra tekrar deneyin." }, ct);

    void PerIp(string name, int permitPerMinute) => o.AddPolicy(name, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitPerMinute, Window = TimeSpan.FromMinutes(1) }));

    PerIp(RateLimits.Login, limits.GetValue("LoginPerMinute", 10));
    PerIp(RateLimits.Refresh, limits.GetValue("RefreshPerMinute", 60));
    PerIp(RateLimits.PublicRead, limits.GetValue("PublicReadPerMinute", 120));
    PerIp(RateLimits.PublicWrite, limits.GetValue("PublicWritePerMinute", 20));
    PerIp(RateLimits.Signup, limits.GetValue("SignupPerMinute", 5));
    o.AddPolicy(RateLimits.TestEmail, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst(OpenSlot.Api.Auth.Claims.UserId)?.Value is { } uid ? $"u:{uid}" : $"ip:{http.Connection.RemoteIpAddress}",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = limits.GetValue("TestEmailPerMinute", 5), Window = TimeSpan.FromMinutes(1) }));
});

// ------------------------------------------------------------------ Canlı ortam
// Ters vekil (Caddy/Nginx) arkasında: X-Forwarded-For/Proto yalnızca güvenilen ağlardan kabul edilir.
builder.Services.AddReverseProxy(builder.Configuration);
builder.Services.AddOpenSlotHealthChecks();
builder.Services.AddHsts(o => { o.MaxAge = TimeSpan.FromDays(365); o.IncludeSubDomains = false; });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new()
    {
        Title = "OpenSlot API",
        Version = "v1",
        // Swagger arayüzünün üst kartında gösterilir (Markdown).
        Description =
            "Çok işletmeli randevu ve rezervasyon platformunun REST API'si. " +
            "Müşteriye açık uçlar (widget, rezervasyon) kimlik istemez; yönetim uçları için iki yol vardır:\n\n" +
            "- **Panel oturumu** — `POST /api/auth/login` yanıtındaki token, `Authorization: Bearer …` olarak.\n" +
            "- **Entegrasyon anahtarı** — Ayarlar → Entegrasyon'da oluşturulan `osk_…` anahtarı, `X-Api-Key` başlığında.\n\n" +
            "Denemek için sağdaki **Authorize** düğmesine token ya da anahtarı yapıştırın."
    });
    // Swagger arayüzünde "Authorize" düğmesi: /api/auth/login'den alınan token yapıştırılır.
    var bearer = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "POST /api/auth/login yanıtındaki token",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    o.AddSecurityDefinition("Bearer", bearer);
    // ENT-01: entegrasyonlar için API anahtarı (Ayarlar → Entegrasyon'da oluşturulur).
    var apiKey = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = ApiKeyFormat.HeaderName,
        Description = "Ayarlar → Entegrasyon'da oluşturulan anahtar (osk_…)",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "ApiKey" }
    };
    o.AddSecurityDefinition("ApiKey", apiKey);
    // Ayrı gereksinimler = "biri yeterli" (aynı gereksinimde ikisi birden istenirdi).
    o.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearer] = Array.Empty<string>() });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement { [apiKey] = Array.Empty<string>() });
});

// Widget'ın başka sitelere gömülebilmesi için CORS (üretimde izinli alan adları ayarlanmalı).
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// En başta: sonraki her şey (hız sınırı, denetim kaydındaki IP, https algısı) gerçek istemciyi görsün.
if (Deployment.ReverseProxyEnabled(app.Configuration))
{
    app.UseForwardedHeaders();
    // Yalnızca https isteklerine eklenir; localhost hariç tutulur.
    app.UseHsts();
}

app.UseSwagger();
app.UseSwaggerUI(o =>
{
    // Ürünün renkleriyle özel tema (wwwroot/swagger-ui/openslot.css); varsayılan üst çubuk gizlenir.
    o.DocumentTitle = "OpenSlot API · Belgeler";
    // HeadContent önce atanmalı: InjectStylesheet bağlantıyı HeadContent'in sonuna ekler.
    o.HeadContent = """<meta name="viewport" content="width=device-width, initial-scale=1"><link rel="icon" href="/favicon.svg" type="image/svg+xml"><meta name="theme-color" content="#6d28d9">""";
    o.InjectStylesheet("/swagger-ui/openslot.css");
    o.InjectJavascript("/swagger-ui/openslot.js");
    o.DocExpansion(DocExpansion.None);   // bölümler kapalı başlar: ilk bakışta tüm başlıklar görünür
    o.EnableFilter();                    // etiket araması
    o.DisplayRequestDuration();
    o.DefaultModelsExpandDepth(0);
    o.EnablePersistAuthorization();      // sayfa yenilenince yapıştırılan token kaybolmasın
});

// Kısa müşteri bağlantıları (SMS'e sığsın): /d#kod → değerlendirme, /b#kod → bekleme listesi onayı.
// Kod # kısmında kalır (sunucuya gelmez); yalnızca sayfa yolu eşlenir.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path == "/d") ctx.Request.Path = "/degerlendir.html";
    else if (ctx.Request.Path == "/b") ctx.Request.Path = "/bekleme.html";
    await next();
});

// Yönetim paneli (wwwroot/panel): statik dosyalar. Panel yalnızca kendi kaynaklarını yükler;
// katı CSP, kullanıcı verisinin (müşteri adı vb.) betik olarak çalıştırılmasına karşı ikinci savunma hattıdır.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/panel"))
    {
        ctx.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: blob: https:; connect-src 'self'; frame-src 'self' blob:; frame-ancestors 'none'; base-uri 'none'; form-action 'self'"; // blob: destek ekindeki PDF önizlemesi
        ctx.Response.Headers.XContentTypeOptions = "nosniff";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
        // Panel güncellenince eski JS/CSS kullanılmasın: her açılışta ETag ile doğrulanır (değişmediyse 304).
        ctx.Response.Headers.CacheControl = "no-cache";
    }
    else if (ctx.Request.Path == "/" || ctx.Request.Path == "/index.html" || ctx.Request.Path == "/degerlendir.html" || ctx.Request.Path == "/bekleme.html"
             || ctx.Request.Path == "/gelistirici.html"
             || ctx.Request.Path.StartsWithSegments("/site") || ctx.Request.Path.StartsWithSegments("/yasal"))
    {
        // Tanıtım sayfası (wwwroot/index.html + wwwroot/site): panelle aynı katı CSP, yalnızca kendi kaynakları.
        // Tek istisna: site tasarımlarının canlı önizlemesi (onizleme.{site alan adı}) çerçeve içinde açılabilir.
        var preview = ctx.RequestServices.GetRequiredService<IOptionsMonitor<SiteOptions>>().CurrentValue.PreviewOrigin;
        ctx.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; "
            + (preview is null ? "" : $"frame-src {preview}; ")
            + "frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
        ctx.Response.Headers.XContentTypeOptions = "nosniff";
        ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        // Sürümlü dosya (?v=içerik özeti, tanıtım sayfası ekler) içerik değişince adresi de değişir: bir yıl önbellekte kalır.
        // Görseller ve video bir gün; sayfalar ve sürümsüz dosyalar her açılışta doğrulanır (ETag ile, değişmediyse 304).
        ctx.Response.Headers.CacheControl = ctx.Request.Path.StartsWithSegments("/site") && ctx.Request.Query.ContainsKey("v")
            ? "public, max-age=31536000, immutable"
            : ctx.Request.Path.StartsWithSegments("/site/media") ? "public, max-age=86400" : "no-cache";
    }
    else if (ctx.Request.Path.StartsWithSegments("/widget"))
    {
        // Gömülebilir widget (WİD-01): başka sitelerden <script> ile yüklenir. Güncellemeler hemen yayılsın.
        ctx.Response.Headers.XContentTypeOptions = "nosniff";
        ctx.Response.Headers.CacheControl = "no-cache";
    }
    await next();
});
// Tanıtım sayfasındaki paylaşım etiketleri (og:image vb.) mutlak adres ister: __PUBLIC_BASE__ yerine kurulumun
// dışarıdan görünen adresi (Signup:PublicBaseUrl) ya da isteğin adresi yazılır.
string? landingHtml = null;
app.Use(async (ctx, next) =>
{
    if (HttpMethods.IsGet(ctx.Request.Method) && (ctx.Request.Path == "/" || ctx.Request.Path == "/index.html"))
    {
        if (app.Environment.IsDevelopment()) landingHtml = null; // geliştirmede değişiklik hemen görünsün
        landingHtml ??= await LandingAssets.VersionAsync(app.Environment.WebRootPath,
            await File.ReadAllTextAsync(Path.Combine(app.Environment.WebRootPath, "index.html")));
        var configured = app.Configuration["Signup:PublicBaseUrl"];
        var baseUrl = (Uri.TryCreate(configured, UriKind.Absolute, out _) ? configured! : $"{ctx.Request.Scheme}://{ctx.Request.Host}").TrimEnd('/');
        ctx.Response.ContentType = "text/html; charset=utf-8";
        await ctx.Response.WriteAsync(landingHtml.Replace("__PUBLIC_BASE__", System.Net.WebUtility.HtmlEncode(baseUrl)));
        return;
    }
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAudit(); // KVK-05

// Veritabanını oluştur (migration'lar), ilk platform yöneticisini aç ve istenirse demo veriyi yükle.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
    var passwords = scope.ServiceProvider.GetRequiredService<PasswordService>();
    // Birden fazla sunucu aynı anda açılırsa migration ve demo verisi yalnızca birinde çalışsın; diğerleri bekler.
    // Kilit veritabanının içinde tutulduğu için ilk kurulumda önce (boş) veritabanı oluşturulur.
    await DistributedLock.EnsureDatabaseAsync(db);
    await using var startupLock = await DistributedLock.TryAcquireAsync(db, DistributedLock.Names.Startup, TimeSpan.FromMinutes(5))
        ?? throw new InvalidOperationException("Açılış kilidi 5 dakika içinde alınamadı (başka bir sunucu migration çalıştırıyor olabilir).");
    await db.Database.MigrateAsync();
    await Bootstrap.EnsurePlatformAdminAsync(db, passwords, app.Configuration, app.Logger);
    if (app.Configuration.GetValue<bool>("Demo:Seed"))
    {
        await DemoSeeder.SeedAsync(db, passwords, app.Configuration["Demo:UserPassword"]);
        await DemoSeeder.FillShowcaseAsync(db);
    }
}

// "/" → wwwroot/index.html (tanıtım sayfası; UseDefaultFiles ile).
app.MapOpenSlotHealthChecks();
app.MapAuth();
app.MapSignup();
app.MapLegal();
app.MapPasswordReset();
OpenSlot.Api.Notifications.EmailPreviewEndpoints.MapEmailPreview(app);
app.MapCarePublic();
app.MapWaitlistHolds();
app.MapAdmin();
app.MapPlatformEmails();
app.MapLegalAdmin();
OpenSlot.Api.Telegram.TelegramAdminEndpoints.MapTelegramAdmin(app);
app.MapSites();
app.MapSitePayments();
OpenSlot.Api.Plans.PlanEndpoints.MapPlans(app);
app.MapSupport();
app.MapOpenSlot();
app.MapImages();
if (app.Configuration.GetValue<bool>("Demo:EnableNaiveEndpoint")) app.MapDemoWebhookInbox();

app.Run();

/// <summary>
/// Tanıtım sayfasının stil ve betik dosyalarına içerik özeti ekler (/site/site.css?v=ab12cd34): dosya değişince adres de
/// değişir, böylece tarayıcı onları uzun süre önbellekte tutabilir ve her ziyarette sunucuya yeniden sormaz.
/// </summary>
static class LandingAssets
{
    public static async Task<string> VersionAsync(string webRoot, string html)
    {
        foreach (var path in new[] { "/site/site.css", "/site/site.js" })
        {
            var file = Path.Combine(webRoot, path.TrimStart('/'));
            if (!File.Exists(file)) continue;
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(file)))[..10].ToLowerInvariant();
            html = html.Replace($"\"{path}\"", $"\"{path}?v={hash}\"");
        }
        return html;
    }
}
