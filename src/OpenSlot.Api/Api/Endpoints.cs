using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Plans;
using OpenSlot.Api.Templates;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

public static class Endpoints
{
    public static void MapOpenSlot(this WebApplication app)
    {
        // ------------------------------------------------------------------ Tenants
        // İŞL-01: yalnızca platform yöneticisi işletme listeler ve ekler.
        var tenants = app.MapGroup("/api/tenants").WithTags("Tenants");

        // Widget tasarımları: panelin tasarım seçicisi ve örnek site bu listeyi kullanır (herkese açık, statik).
        app.MapGet("/api/widget-themes", () => WidgetThemes.All.Select(x => new { x.Key, x.Name, x.Description, x.Color, x.Swatch, x.Dark }))
            .WithTags("Widget").RequireRateLimiting(RateLimits.PublicRead);

        tenants.MapGet("/", async (OpenSlotDbContext db) =>
            await db.Tenants.AsNoTracking().OrderBy(t => t.Name)
                .Select(t => new { t.Id, t.Name, t.Slug, t.SuspendedAt, t.SuspensionReason }).ToListAsync())
            .RequireRole(UserRole.PlatformAdmin);

        // İŞL-04: askıya alma / yeniden etkinleştirme. Askıdaki işletme yeni rezervasyon almaz (widget ve panel);
        // mevcut rezervasyonlar, giriş ve görüntüleme etkilenmez.
        tenants.MapPost("/{id:int}/suspend", async (int id, SuspendTenantDto dto, OpenSlotDbContext db, TimeProvider clock) =>
        {
            if (dto.Reason?.Trim().Length > 500)
                return Results.BadRequest(new { error = "Gerekçe en fazla 500 karakter olabilir." });
            var affected = await db.Tenants.Where(t => t.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(t => t.SuspendedAt, t => t.SuspendedAt ?? clock.GetUtcNow().UtcDateTime)
                .SetProperty(t => t.SuspensionReason, Validation.Clean(dto.Reason)));
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "İşletme bulunamadı." });
        }).RequireRole(UserRole.PlatformAdmin);

        tenants.MapPost("/{id:int}/resume", async (int id, OpenSlotDbContext db) =>
        {
            var affected = await db.Tenants.Where(t => t.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(t => t.SuspendedAt, (DateTime?)null)
                .SetProperty(t => t.SuspensionReason, (string?)null));
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "İşletme bulunamadı." });
        }).RequireRole(UserRole.PlatformAdmin);

        // İşletmeyi tüm verisiyle kalıcı olarak siler (deneme/test işletmeleri için). Yanlışlıkla silmeye karşı
        // iki koşul: işletme önce askıya alınmış olmalı ve kısa adı ?confirm= ile aynen yazılmalı.
        tenants.MapDelete("/{id:int}", async (int id, string? confirm, OpenSlotDbContext db) =>
        {
            var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == id)
                .Select(t => new { t.Slug, t.SuspendedAt }).FirstOrDefaultAsync();
            if (tenant is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            if (tenant.SuspendedAt is null)
                return Results.Conflict(new { error = "Silmeden önce işletmeyi askıya alın.", code = "not_suspended" });
            if (!string.Equals(confirm, tenant.Slug, StringComparison.Ordinal))
                return Results.BadRequest(new { error = "Onay için işletmenin kısa adını yazın.", code = "confirm_required" });

            // Bağımlılık sırasıyla (çocuktan ebeveyne) tek işlemde silinir.
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.WebhookDeliveries.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.Webhooks.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.ApiKeys.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.NotificationLogs.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.WaitlistEntries.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.NotificationTemplates.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.Consents.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.Reviews.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.StoredImages.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.SupportAttachments.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.TenantDomains.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.Bookings.Where(x => x.TenantId == id && x.PackageId != null).ExecuteUpdateAsync(s => s.SetProperty(b => b.PackageId, (int?)null));
            await db.CustomerPackages.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.BookingResources.Where(x => db.Bookings.Any(b => b.Id == x.BookingId && b.TenantId == id)).ExecuteDeleteAsync();
            await db.Bookings.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.Customers.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.TimeOffs.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.SpecialHours.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.ServiceRequirements.Where(x => db.Services.Any(s => s.Id == x.ServiceId && s.TenantId == id)).ExecuteDeleteAsync();
            await db.Services.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.WorkingHours.Where(x => db.Resources.Any(r => r.Id == x.ResourceId && r.TenantId == id)).ExecuteDeleteAsync();
            await db.Resources.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.ResourceTypes.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.Users.Where(x => x.TenantId == id).ExecuteDeleteAsync();
            await db.Tenants.Where(x => x.Id == id).ExecuteDeleteAsync();
            await tx.CommitAsync();
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);

        // İŞL-05: yeni işletme için hazır sektör şablonları (özet: ne oluşturulacağı).
        tenants.MapGet("/templates", () => SectorTemplates.All.Select(x => new
        {
            x.Key, x.Name, x.Icon, x.Description, x.Theme,
            Types = x.Types,
            Resources = x.Resources.Select(r => r.Capacity > 1 ? $"{r.Name} ({r.Capacity})" : r.Name),
            Services = x.Services.Select(s => $"{s.Name} · {s.DurationMinutes} dk")
        })).RequireRole(UserRole.PlatformAdmin);

        tenants.MapPost("/", async (CreateTenantDto dto, OpenSlotDbContext db, PasswordService passwords, TimeProvider clock) =>
        {
            if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length > 200)
                return Results.BadRequest(new { error = "İşletme adı zorunlu (en fazla 200 karakter)." });
            if (Validation.ValidateSlug(dto.Slug) is { } slugError)
                return Results.BadRequest(new { error = slugError });
            var template = SectorTemplates.Find(dto.Template);
            if (!string.IsNullOrWhiteSpace(dto.Template) && template is null)
                return Results.BadRequest(new { error = "Bilinmeyen sektör şablonu." });
            var slug = dto.Slug.Trim().ToLowerInvariant();
            if (await db.Tenants.AnyAsync(t => t.Slug == slug))
                return Results.Conflict(new { error = "Bu kısa ad zaten kullanılıyor." });

            // İsteğe bağlı: işletme sahibi hesabı aynı işlemde açılır. Önce doğrula, sonra kaydet.
            string? ownerEmail = null;
            if (dto.OwnerEmail is not null)
            {
                var error = Validation.ValidateEmail(dto.OwnerEmail)
                            ?? Validation.ValidateTenantUser(dto.OwnerName, UserRole.Owner)
                            ?? Validation.ValidatePassword(dto.OwnerPassword)
                            ?? (string.IsNullOrWhiteSpace(dto.OwnerPhone) ? null : Validation.ValidateOwnerPhone(dto.OwnerPhone));
                if (error is not null)
                    return Results.BadRequest(new { error });
                ownerEmail = Validation.NormalizeEmail(dto.OwnerEmail);
                if (await db.Users.AnyAsync(u => u.Email == ownerEmail))
                    return Results.Conflict(new { error = "Bu e-posta adresi zaten kayıtlı." });
            }

            // İşletme ve sahibi birlikte oluşur ya da hiçbiri oluşmaz.
            await using var tx = await db.Database.BeginTransactionAsync();
            // Kendi kendine kayıttaki gibi Pro denemesiyle başlar, web sitesi kapalıdır; paket konsoldan değiştirilir.
            var t = new Tenant
            {
                Name = dto.Name.Trim(), Slug = slug, SitePlan = SitePlan.None,
                Plan = TenantPlan.Trial, PlanUntil = SitePaymentEndpoints.Today(clock).AddDays(PlanRules.TrialDays)
            };
            template?.ApplyTo(t);
            db.Tenants.Add(t);
            await db.SaveChangesAsync();

            User? owner = null;
            if (ownerEmail is not null)
            {
                owner = new User { TenantId = t.Id, Email = ownerEmail, Name = dto.OwnerName!.Trim(), Role = UserRole.Owner,
                    Phone = string.IsNullOrWhiteSpace(dto.OwnerPhone) ? null : dto.OwnerPhone.Trim() };
                owner.PasswordHash = passwords.Hash(owner, dto.OwnerPassword!);
                db.Users.Add(owner);
                await db.SaveChangesAsync();
            }
            await tx.CommitAsync();
            return Results.Created($"/api/t/{t.Slug}", new { t.Id, t.Name, t.Slug, ownerId = owner?.Id });
        }).RequireRole(UserRole.PlatformAdmin);

        // ------------------------------------------------------------------ Tenant kapsamlı uç noktalar
        // Her istek /api/t/{slug}/... altında. TenantFilter slug'ı çözüp HttpContext'e koyar.
        var t = app.MapGroup("/api/t/{slug}").AddEndpointFilter<TenantFilter>();

        // Panel kullanıcıları (işletme sahibi yönetir)
        t.MapUsers();
        t.MapCustomers();
        t.MapWaitlist();
        t.MapAuditAndPrivacy();
        t.MapNotifications();
        t.MapSmsAccount();
        t.MapPanelEvents();
        OpenSlot.Api.Push.PushEndpoints.MapPush(t);
        t.MapReports();
        t.MapCare();
        WhatsApp.WhatsAppEndpoints.MapWhatsAppTenant(t);
        t.MapIntegrations();
        t.MapImageUploads();

        // İŞL-03: işletme ayarları. Personel görebilir, yalnızca işletme sahibi değiştirir.
        t.MapGet("/settings", async (HttpContext http, OpenSlotDbContext db) =>
            await db.Tenants.AsNoTracking().Where(x => x.Id == http.TenantId())
                .Select(x => new
                {
                    x.Id, x.Slug, x.Name, x.TimeZone, x.Currency, x.PrimaryColor, x.Theme,
                    x.LogoUrl, x.ContactPhone, x.ContactEmail, x.Address,
                    x.PrivacyNotice, x.PrivacyNoticeVersion, x.AllowResourceChoice,
                    x.NotificationsEnabled, x.ReminderHours, x.ReviewRequestsEnabled, x.MaxBookingsPerPhonePerDay, x.DataRetentionMonths,
                    x.SuspendedAt, x.SuspensionReason
                }).FirstAsync()).WithTags("Ayarlar").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        t.MapPut("/settings", async (TenantSettingsDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Validation.ValidateTenantSettings(dto) is { } error)
                return Results.BadRequest(new { error });
            var tenant = await db.Tenants.FirstAsync(x => x.Id == http.TenantId());
            tenant.Name = dto.Name.Trim();
            tenant.TimeZone = dto.TimeZone.Trim();
            tenant.Currency = dto.Currency.Trim().ToUpperInvariant();
            tenant.PrimaryColor = dto.PrimaryColor.Trim().ToUpperInvariant();
            tenant.LogoUrl = Validation.Clean(dto.LogoUrl);
            tenant.ContactPhone = Validation.Clean(dto.ContactPhone);
            tenant.ContactEmail = Validation.Clean(dto.ContactEmail) is { } email ? Validation.NormalizeEmail(email) : null;
            tenant.Address = Validation.Clean(dto.Address);
            tenant.AllowResourceChoice = dto.AllowResourceChoice;
            if (dto.NotificationsEnabled is { } notify) tenant.NotificationsEnabled = notify;
            if (dto.ReviewRequestsEnabled is { } reviews) tenant.ReviewRequestsEnabled = reviews;
            if (dto.ReminderHours is { } hours) tenant.ReminderHours = hours;
            if (dto.MaxBookingsPerPhonePerDay is { } max) tenant.MaxBookingsPerPhonePerDay = max;
            if (dto.DataRetentionMonths is { } months) tenant.DataRetentionMonths = months;
            if (dto.Theme is { } theme) tenant.Theme = WidgetThemes.Find(theme)!.Key;
            // KVK-02: metin değişirse sürüm artar; eski rızalar hangi metni onayladıklarını korur.
            var notice = Validation.Clean(dto.PrivacyNotice);
            if (notice != tenant.PrivacyNotice)
            {
                tenant.PrivacyNotice = notice;
                tenant.PrivacyNoticeVersion++;
            }
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithTags("Ayarlar").RequireTenantRole(UserRole.Owner);

        // WİD-01..04: widget'ın açılışta aldığı herkese açık yapılandırma. Yalnızca müşteriye gösterilecek
        // bilgiler döner (kapasite, tampon, kullanıcılar gibi iç ayrıntılar yok).
        t.MapGet("/widget", async (HttpContext http, OpenSlotDbContext db, IEnumerable<INotificationChannel> channels, SmsAccounts sms, WhatsApp.WhatsAppService whatsApp, TimeProvider clock) =>
        {
            var tenantId = http.TenantId();
            var tenant = await db.Tenants.AsNoTracking().FirstAsync(x => x.Id == tenantId);
            var services = await db.Services.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new
                {
                    x.Id, x.Name, x.Description, x.DurationMinutes, x.Price,
                    x.MinNoticeMinutes, x.MaxAdvanceDays, x.CancelNoticeMinutes, x.RequiresApproval,
                    TypeIds = x.Requirements.Select(r => r.ResourceTypeId).ToList()
                }).ToListAsync();
            var resources = await db.Resources.AsNoTracking()
                .Where(r => r.TenantId == tenantId && r.IsActive)
                .OrderBy(r => r.SortOrder).ThenBy(r => r.Id)
                .Select(r => new { r.Id, r.Name, r.Description, r.PhotoUrl, r.ResourceTypeId, Type = r.ResourceType!.Name })
                .ToListAsync();
            var locked = await PlanAccess.LockedResourcesAsync(db, clock, tenantId);
            resources.RemoveAll(r => locked.Contains(r.Id));

            return Results.Ok(new
            {
                tenant.Name, tenant.Slug, tenant.LogoUrl, tenant.PrimaryColor, tenant.Theme, tenant.Currency, tenant.TimeZone,
                tenant.ContactPhone, tenant.ContactEmail, tenant.Address,
                tenant.PrivacyNotice, tenant.PrivacyNoticeVersion,
                Suspended = tenant.SuspendedAt is not null,
                // REZ-11: mesaj gönderilebiliyorsa dolu günlere bekleme listesi açılır.
                Waitlist = tenant.NotificationsEnabled
                    && (channels.Any(c => c.IsConfigured && c.Kind != NotificationChannelKind.Sms) || await sms.SmsAvailableAsync(tenantId)),
                // Onay e-postası gerçekten gidebiliyorsa widget isteğe bağlı e-posta alanını gösterir.
                EmailNotifications = tenant.NotificationsEnabled
                    && channels.Any(c => c.Kind == NotificationChannelKind.Email && c.IsConfigured),
                // İşletme WhatsApp bildirimini açtıysa formda isteğe bağlı izin kutusu görünür.
                WhatsAppNotifications = await whatsApp.ActiveForAsync(tenantId),
                Services = services.Select(x =>
                {
                    // Müşterinin seçebileceği kaynaklar: hizmetin gerektirdiği türlerden birden çok kaynağı olan
                    // (ör. birden çok doktor). İşletme bu adımı kapatabilir.
                    var choice = !tenant.AllowResourceChoice ? null : x.TypeIds
                        .Select(typeId => resources.Where(r => r.ResourceTypeId == typeId).ToList())
                        .Where(list => list.Count > 1)
                        .OrderByDescending(list => list.Count)
                        .FirstOrDefault();
                    return new
                    {
                        x.Id, x.Name, x.Description, x.DurationMinutes, x.Price,
                        x.MinNoticeMinutes, x.MaxAdvanceDays, x.CancelNoticeMinutes, x.RequiresApproval,
                        ResourceChoice = choice is null ? null : new
                        {
                            TypeName = choice[0].Type,
                            Resources = choice.Select(r => new { r.Id, r.Name, r.Description, r.PhotoUrl })
                        }
                    };
                })
            });
        }).WithTags("Widget").RequireRateLimiting(RateLimits.PublicRead);

        // KAY-01: kaynak türleri. Kullanımdaki tür silinemez (kaynaklar ve hizmet gereksinimleri ona bağlı).
        t.MapGet("/resource-types", async (HttpContext http, OpenSlotDbContext db) =>
            await db.ResourceTypes.AsNoTracking().Where(x => x.TenantId == http.TenantId())
                .OrderBy(x => x.Name)
                .Select(x => new
                {
                    x.Id, x.Name,
                    ResourceCount = x.Resources.Count,
                    ServiceCount = db.ServiceRequirements.Count(r => r.ResourceTypeId == x.Id)
                }).ToListAsync()).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.CatalogRead);

        t.MapPost("/resource-types", async (CreateResourceTypeDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Validation.ValidateResourceType(dto.Name) is { } error)
                return Results.BadRequest(new { error });
            var tenantId = http.TenantId();
            var name = dto.Name.Trim();
            if (await db.ResourceTypes.AnyAsync(x => x.TenantId == tenantId && x.Name == name))
                return Results.Conflict(new { error = "Bu adda bir kaynak türü zaten var." });
            var rt = new ResourceType { TenantId = tenantId, Name = name };
            db.ResourceTypes.Add(rt);
            await db.SaveChangesAsync();
            return Results.Ok(new { rt.Id, rt.Name });
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        t.MapPut("/resource-types/{id:int}", async (int id, CreateResourceTypeDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Validation.ValidateResourceType(dto.Name) is { } error)
                return Results.BadRequest(new { error });
            var tenantId = http.TenantId();
            var rt = await db.ResourceTypes.FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId);
            if (rt is null)
                return Results.NotFound(new { error = "Kaynak türü bulunamadı." });
            var name = dto.Name.Trim();
            if (await db.ResourceTypes.AnyAsync(x => x.TenantId == tenantId && x.Name == name && x.Id != id))
                return Results.Conflict(new { error = "Bu adda bir kaynak türü zaten var." });
            rt.Name = name;
            await db.SaveChangesAsync();
            return Results.Ok(new { rt.Id, rt.Name });
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        t.MapDelete("/resource-types/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var rt = await db.ResourceTypes.FirstOrDefaultAsync(x => x.Id == id && x.TenantId == http.TenantId());
            if (rt is null)
                return Results.NotFound(new { error = "Kaynak türü bulunamadı." });
            if (await db.Resources.AnyAsync(r => r.ResourceTypeId == id)
                || await db.ServiceRequirements.AnyAsync(r => r.ResourceTypeId == id))
                return Results.Conflict(new { error = "Bu türde kaynak veya bu türü gerektiren hizmet var; önce onları değiştirin." });
            db.ResourceTypes.Remove(rt);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        // Kaynaklar
        // Locked: kaynak aktif, ama işletmenin paketi (Ücretsiz) yüzünden yeni randevu almıyor.
        t.MapGet("/resources", async (HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var locked = await PlanAccess.LockedResourcesAsync(db, clock, http.TenantId());
            return await db.Resources.AsNoTracking().Where(x => x.TenantId == http.TenantId())
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                .Select(x => new
                {
                    x.Id, x.Name, x.ResourceTypeId, Type = x.ResourceType!.Name, x.Capacity, x.BufferMinutes, x.IsActive, Locked = locked.Contains(x.Id),
                    x.Description, x.PhotoUrl, x.SortOrder,
                    WorkingHours = x.WorkingHours.OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartTime)
                        .Select(w => new WorkingHourDto(w.DayOfWeek, w.StartTime, w.EndTime)).ToList()
                }).ToListAsync();
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.CatalogRead);

        t.MapPost("/resources", async (CreateResourceDto dto, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var tenantId = http.TenantId();
            var error = Validation.ValidateResource(dto.Name, dto.Capacity, dto.BufferMinutes, dto.WorkingHours)
                        ?? Validation.ValidateDescription(dto.Description)
                        ?? Validation.ValidateImageUrl(dto.PhotoUrl, "Fotoğraf adresi");
            if (error is not null)
                return Results.BadRequest(new { error });
            if (!await db.ResourceTypes.AnyAsync(x => x.Id == dto.ResourceTypeId && x.TenantId == tenantId))
                return Results.BadRequest(new { error = "Kaynak türü bulunamadı." });
            if (await PlanAccess.CheckResourceLimitAsync(db, clock, tenantId, dto.ResourceTypeId) is { } limit) return limit;

            var r = new Resource
            {
                TenantId = tenantId,
                ResourceTypeId = dto.ResourceTypeId,
                Name = dto.Name.Trim(),
                Capacity = dto.Capacity,
                BufferMinutes = dto.BufferMinutes,
                Description = Validation.Clean(dto.Description),
                PhotoUrl = Validation.Clean(dto.PhotoUrl),
                SortOrder = dto.SortOrder,
                WorkingHours = (dto.WorkingHours ?? new())
                    .Select(w => new WorkingHour { DayOfWeek = w.DayOfWeek, StartTime = w.StartTime, EndTime = w.EndTime }).ToList()
            };
            db.Resources.Add(r);
            await db.SaveChangesAsync();
            return Results.Ok(new { r.Id, r.Name });
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        // KAY-03: kaynağı düzenle / pasife al. Pasif kaynak yeni rezervasyona atanmaz
        // (BookingEngine aday kaynakları IsActive ile filtreler).
        t.MapPut("/resources/{id:int}", async (int id, UpdateResourceDto dto, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var tenantId = http.TenantId();
            var r = await db.Resources.Include(x => x.WorkingHours)
                .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId);
            if (r is null)
                return Results.NotFound(new { error = "Kaynak bulunamadı." });

            var error = Validation.ValidateResource(dto.Name, dto.Capacity, dto.BufferMinutes, dto.WorkingHours)
                        ?? Validation.ValidateDescription(dto.Description)
                        ?? Validation.ValidateImageUrl(dto.PhotoUrl, "Fotoğraf adresi");
            if (error is not null)
                return Results.BadRequest(new { error });

            if (dto.ResourceTypeId != r.ResourceTypeId)
            {
                if (!await db.ResourceTypes.AnyAsync(x => x.Id == dto.ResourceTypeId && x.TenantId == tenantId))
                    return Results.BadRequest(new { error = "Kaynak türü bulunamadı." });
                // Geçmiş rezervasyonlar bu kaynağı eski türün birimi olarak kullandı; tür değişirse kayıtlar anlamsızlaşır.
                if (await db.BookingResources.AnyAsync(br => br.ResourceId == id))
                    return Results.Conflict(new { error = "Rezervasyon geçmişi olan kaynağın türü değiştirilemez. Yeni bir kaynak ekleyin." });
            }

            // Zaten aktif olan kaynağın adı, saatleri değişebilir; sınır yalnızca yeni bir kaynak devreye girerken bakılır.
            if (dto.IsActive && (!r.IsActive || dto.ResourceTypeId != r.ResourceTypeId)
                && await PlanAccess.CheckResourceLimitAsync(db, clock, tenantId, dto.ResourceTypeId, id) is { } limit) return limit;

            r.ResourceTypeId = dto.ResourceTypeId;
            r.Name = dto.Name.Trim();
            r.Capacity = dto.Capacity;
            r.BufferMinutes = dto.BufferMinutes;
            r.IsActive = dto.IsActive;
            r.Description = Validation.Clean(dto.Description);
            r.PhotoUrl = Validation.Clean(dto.PhotoUrl);
            r.SortOrder = dto.SortOrder;
            if (dto.WorkingHours is not null)
            {
                r.WorkingHours.Clear();
                r.WorkingHours.AddRange(dto.WorkingHours.Select(w =>
                    new WorkingHour { DayOfWeek = w.DayOfWeek, StartTime = w.StartTime, EndTime = w.EndTime }));
            }
            await db.SaveChangesAsync();

            // Mevcut rezervasyonlar otomatik iptal edilmez; panel bu sayıyla kullanıcıyı uyarabilir.
            var future = await FutureResourceBookingsAsync(db, id, http.TenantNow());
            return Results.Ok(new { r.Id, r.Name, r.IsActive, futureBookings = future });
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        // Ücretsiz pakette aynı türden birden fazla aktif kaynak kaldıysa (deneme bitti) yeni randevuları hangisi alsın?
        // Seçilen kaynak türünün başına geçer; diğerleri silinmez, Pro'ya geçilince hepsi yeniden randevu alır.
        t.MapPost("/resources/{id:int}/keep-open", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var r = await db.Resources.FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId);
            if (r is null) return Results.NotFound(new { error = "Kaynak bulunamadı." });
            if (!r.IsActive) return Results.BadRequest(new { error = "Pasif kaynak seçilemez; önce aktif yapın." });
            var first = await db.Resources.Where(x => x.TenantId == tenantId && x.ResourceTypeId == r.ResourceTypeId && x.Id != id)
                .MinAsync(x => (int?)x.SortOrder);
            if (first is { } f && r.SortOrder >= f) r.SortOrder = f - 1;
            await db.SaveChangesAsync();
            return Results.Ok(new { r.Id, r.Name });
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        // KAY-04: rezervasyon geçmişi olan kaynak silinmez, pasife alınır. Hiç kullanılmamışsa silinir.
        t.MapDelete("/resources/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var r = await db.Resources.Include(x => x.WorkingHours)
                .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == http.TenantId());
            if (r is null)
                return Results.NotFound(new { error = "Kaynak bulunamadı." });

            if (!await db.BookingResources.AnyAsync(br => br.ResourceId == id))
            {
                db.Resources.Remove(r);
                await db.SaveChangesAsync();
                return Results.Ok(new RemoveResult(id, Deleted: true, Deactivated: false, FutureBookings: 0, "Kaynak silindi."));
            }

            r.IsActive = false;
            await db.SaveChangesAsync();
            var future = await FutureResourceBookingsAsync(db, id, http.TenantNow());
            return Results.Ok(new RemoveResult(id, Deleted: false, Deactivated: true, future,
                "Kaynağın rezervasyon geçmişi olduğu için silinmedi, pasife alındı."));
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        // Hizmetler. Varsayılan olarak yalnızca aktif hizmetler döner (müşteri görünümü, HİZ-03);
        // yönetim paneli pasifleri de görmek için ?includeInactive=true gönderir.
        t.MapGet("/services", async (bool? includeInactive, HttpContext http, OpenSlotDbContext db) =>
        {
            if (includeInactive == true
                && await AccessCheck.CheckAsync(http, [UserRole.Owner, UserRole.Staff], tenantScoped: true) is { } denied)
                return denied;
            return Results.Ok(await db.Services.AsNoTracking()
                .Where(x => x.TenantId == http.TenantId() && (includeInactive == true || x.IsActive))
                .Select(x => new
                {
                    x.Id, x.Name, x.DurationMinutes, x.SlotStepMinutes, x.IsActive,
                    x.MinNoticeMinutes, x.MaxAdvanceDays, x.CancelNoticeMinutes, x.Price, x.Description, x.RequiresApproval,
                    Requirements = x.Requirements.Select(r => new { r.ResourceTypeId, Type = r.ResourceType!.Name, r.Quantity }).ToList()
                }).ToListAsync());
        }).WithTags("Hizmetler").RequireRateLimiting(RateLimits.PublicRead);

        t.MapPost("/services", async (CreateServiceDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var error = Validation.ValidateService(dto.Name, dto.DurationMinutes, dto.SlotStepMinutes, dto.Requirements,
                dto.MinNoticeMinutes, dto.MaxAdvanceDays, dto.CancelNoticeMinutes)
                        ?? Validation.ValidatePrice(dto.Price) ?? Validation.ValidateDescription(dto.Description);
            if (error is not null)
                return Results.BadRequest(new { error });
            if (!await RequirementTypesBelongToTenantAsync(db, tenantId, dto.Requirements))
                return Results.BadRequest(new { error = "Gereksinimlerde geçersiz kaynak türü var." });

            var s = new Service
            {
                TenantId = tenantId,
                Name = dto.Name.Trim(),
                DurationMinutes = dto.DurationMinutes,
                SlotStepMinutes = dto.SlotStepMinutes,
                MinNoticeMinutes = dto.MinNoticeMinutes,
                MaxAdvanceDays = dto.MaxAdvanceDays,
                CancelNoticeMinutes = dto.CancelNoticeMinutes,
                Price = dto.Price,
                Description = Validation.Clean(dto.Description),
                RequiresApproval = dto.RequiresApproval,
                Requirements = dto.Requirements
                    .Select(r => new ServiceRequirement { ResourceTypeId = r.ResourceTypeId, Quantity = r.Quantity }).ToList()
            };
            db.Services.Add(s);
            await db.SaveChangesAsync();
            return Results.Ok(new { s.Id, s.Name });
        }).WithTags("Hizmetler").RequireTenantRole(UserRole.Owner);

        // Hizmeti düzenle / pasife al. Pasif hizmet müşteriye listelenmez ve rezervasyon almaz.
        // Mevcut rezervasyonlar etkilenmez: bitiş saatleri ve atanan kaynaklar kayıtta saklıdır.
        t.MapPut("/services/{id:int}", async (int id, UpdateServiceDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var s = await db.Services.Include(x => x.Requirements)
                .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId);
            if (s is null)
                return Results.NotFound(new { error = "Hizmet bulunamadı." });

            var error = Validation.ValidateService(dto.Name, dto.DurationMinutes, dto.SlotStepMinutes, dto.Requirements,
                dto.MinNoticeMinutes, dto.MaxAdvanceDays, dto.CancelNoticeMinutes)
                        ?? Validation.ValidatePrice(dto.Price) ?? Validation.ValidateDescription(dto.Description);
            if (error is not null)
                return Results.BadRequest(new { error });
            if (!await RequirementTypesBelongToTenantAsync(db, tenantId, dto.Requirements))
                return Results.BadRequest(new { error = "Gereksinimlerde geçersiz kaynak türü var." });

            s.Name = dto.Name.Trim();
            s.DurationMinutes = dto.DurationMinutes;
            s.SlotStepMinutes = dto.SlotStepMinutes;
            s.IsActive = dto.IsActive;
            s.MinNoticeMinutes = dto.MinNoticeMinutes;
            s.MaxAdvanceDays = dto.MaxAdvanceDays;
            s.CancelNoticeMinutes = dto.CancelNoticeMinutes;
            s.Price = dto.Price;
            s.Description = Validation.Clean(dto.Description);
            s.RequiresApproval = dto.RequiresApproval;
            s.Requirements.Clear();
            s.Requirements.AddRange(dto.Requirements.Select(r =>
                new ServiceRequirement { ResourceTypeId = r.ResourceTypeId, Quantity = r.Quantity }));
            await db.SaveChangesAsync();

            var future = await FutureServiceBookingsAsync(db, id, http.TenantNow());
            return Results.Ok(new { s.Id, s.Name, s.IsActive, futureBookings = future });
        }).WithTags("Hizmetler").RequireTenantRole(UserRole.Owner);

        // Rezervasyon geçmişi olan hizmet silinmez, pasife alınır. Hiç kullanılmamışsa silinir.
        t.MapDelete("/services/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var s = await db.Services.Include(x => x.Requirements)
                .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == http.TenantId());
            if (s is null)
                return Results.NotFound(new { error = "Hizmet bulunamadı." });

            if (!await db.Bookings.AnyAsync(b => b.ServiceId == id))
            {
                db.Services.Remove(s);
                await db.SaveChangesAsync();
                return Results.Ok(new RemoveResult(id, Deleted: true, Deactivated: false, FutureBookings: 0, "Hizmet silindi."));
            }

            s.IsActive = false;
            await db.SaveChangesAsync();
            var future = await FutureServiceBookingsAsync(db, id, http.TenantNow());
            return Results.Ok(new RemoveResult(id, Deleted: false, Deactivated: true, future,
                "Hizmetin rezervasyon geçmişi olduğu için silinmedi, pasife alındı."));
        }).WithTags("Hizmetler").RequireTenantRole(UserRole.Owner);

        // resourceId: müşteri belirli bir kaynak seçtiyse (WİD-02), o türde yalnızca o kaynak kullanılır.
        t.MapGet("/services/{serviceId:int}/availability", async (int serviceId, DateOnly date, int? resourceId, HttpContext http, BookingEngine engine) =>
        {
            var slots = await engine.GetAvailabilityAsync(http.TenantId(), serviceId, date, resourceId);
            return slots is null ? Results.NotFound(new { error = "Hizmet bulunamadı." }) : Results.Ok(slots);
        }).WithTags("Rezervasyon").RequireRateLimiting(RateLimits.PublicRead);

        // Widget'ın aylık takvimi: aralıktaki boş saati olan günler (en fazla 62 gün).
        t.MapGet("/services/{serviceId:int}/available-days", async (int serviceId, DateOnly from, DateOnly to, int? resourceId,
            HttpContext http, BookingEngine engine) =>
        {
            if (to < from || to.DayNumber - from.DayNumber > 61)
                return Results.BadRequest(new { error = "Aralık 1-62 gün olmalı." });
            var days = await engine.GetAvailableDaysAsync(http.TenantId(), serviceId, from, to, resourceId);
            return days is null ? Results.NotFound(new { error = "Hizmet bulunamadı." }) : Results.Ok(days);
        }).WithTags("Rezervasyon").RequireRateLimiting(RateLimits.PublicRead);

        // Rezervasyonlar
        // KVK-01/02: müşteri (girişsiz) rezervasyonunda güncel aydınlatma metni onaylanmış olmalı; rıza
        // zaman damgası, metin sürümü ve IP ile saklanır. Panelden (personel, telefonla alınan randevu) gerekmez.
        t.MapPost("/bookings", async (BookingRequest req, HttpContext http, BookingEngine engine, OpenSlotDbContext db) =>
        {
            ConsentInfo? consent = null;
            // Personel veya bookings:write yetkili API anahtarı: rıza ve günlük sınır uygulanmaz (müşteri adına giriş).
            var denied = await AccessCheck.CheckAsync(http, [UserRole.Owner, UserRole.Staff], tenantScoped: true);
            var viaApiKey = http.Items.ContainsKey(ApiKeyAuthenticationHandler.InvalidKeyItem) || http.User.HasClaim(c => c.Type == Claims.ApiKeyId);
            if (denied is not null && viaApiKey) return denied; // anahtar geçersiz veya yetkisiz: müşteri gibi devam etmesin
            if (denied is not null)
            {
                var version = await db.Tenants.Where(x => x.Id == http.TenantId()).Select(x => x.PrivacyNoticeVersion).FirstAsync();
                if (req.ConsentVersion != version)
                    return Results.BadRequest(new
                    {
                        error = "Rezervasyon için aydınlatma metnini okuyup onaylamanız gerekiyor.",
                        code = "consent_required",
                        privacyNoticeVersion = version
                    });
                var ip = http.Connection.RemoteIpAddress;
                if (ip is { IsIPv4MappedToIPv6: true }) ip = ip.MapToIPv4(); // "::ffff:1.2.3.4" → "1.2.3.4"
                consent = new ConsentInfo(version, ip?.ToString());

                // MÜŞ-04: engellenen müşteri çevrimiçi rezervasyon yapamaz (gerekçe müşteriye gösterilmez).
                var key = BookingEngine.PhoneKey(req.CustomerPhone);
                if (key.Length > 0 && await db.Customers.AnyAsync(c => c.TenantId == http.TenantId() && c.PhoneKey == key && c.BlockedAt != null))
                    return Results.Json(new
                    {
                        error = "Bu telefon numarasıyla çevrimiçi rezervasyon yapılamıyor. Lütfen işletmeyle iletişime geçin.",
                        code = "customer_blocked"
                    }, statusCode: StatusCodes.Status403Forbidden);
            }
            return ToHttp(await engine.CreateAsync(http.TenantId(), req, consent));
        }).WithTags("Rezervasyon").RequireRateLimiting(RateLimits.PublicWrite).AllowApiKey(ApiScopes.BookingsWrite);

        // Demo modu: kilitsiz uç nokta açılır ve yük testinin kullandığı teşhis uç noktası girişsiz çalışır.
        var demoMode = app.Configuration.GetValue<bool>("Demo:EnableNaiveEndpoint");
        if (demoMode)
        {
            t.MapPost("/bookings/naive", async (BookingRequest req, HttpContext http, BookingEngine engine) =>
                ToHttp(await engine.CreateNaiveAsync(http.TenantId(), req)))
                .WithTags("Demo").WithSummary("KİLİTSİZ yöntem — sadece yük testi karşılaştırması için");
        }

        // PAN-01, PAN-05: takvim ve filtrelenebilir liste aynı uç noktayı kullanır.
        // date = tek gün; from/to = tarih aralığı (to dahil). En fazla `limit` kayıt döner (varsayılan 500);
        // kesilirse X-Truncated: true başlığı eklenir.
        t.MapGet("/bookings", async (DateOnly? date, DateOnly? from, DateOnly? to, int? serviceId, int? resourceId,
            BookingStatus? status, string? q, int? limit, HttpContext http, OpenSlotDbContext db) =>
        {
            if (date is { } d) (from, to) = (d, d);
            if (from is { } f1 && to is { } t1 && t1 < f1)
                return Results.BadRequest(new { error = "Bitiş tarihi başlangıçtan önce olamaz." });

            var query = db.Bookings.AsNoTracking().Where(b => b.TenantId == http.TenantId());
            if (from is { } f) { var fromDt = f.ToDateTime(TimeOnly.MinValue); query = query.Where(b => b.End > fromDt); }
            if (to is { } t2) { var toDt = t2.AddDays(1).ToDateTime(TimeOnly.MinValue); query = query.Where(b => b.Start < toDt); }
            if (serviceId is { } sid) query = query.Where(b => b.ServiceId == sid);
            if (resourceId is { } rid) query = query.Where(b => b.Resources.Any(r => r.ResourceId == rid));
            if (status is { } st) query = query.Where(b => b.Status == st);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(b => b.CustomerName.Contains(term) || b.CustomerPhone.Contains(term));
            }

            var take = Math.Clamp(limit ?? 500, 1, 2000);
            var rows = await query.OrderBy(b => b.Start).ThenBy(b => b.Id).Take(take + 1)
                .Select(b => new BookingView(b.Id, b.ServiceId, b.Service!.Name, b.Start, b.End, b.CustomerName,
                    b.CustomerPhone, b.Note, b.Status.ToString(),
                    b.Resources.Select(r => new BookingResourceView(r.ResourceId, r.Resource!.Name, r.Quantity)).ToList(),
                    b.CreatedAt, b.Code, b.CustomerId, b.CustomerEmail, b.CancelReason, b.SeriesId, b.PackageId,
                    b.Package != null ? b.Package.Name : null, b.Package != null ? b.Package.Sessions : null,
                    b.Package != null ? b.Package.Bookings.Count(x => x.Status != BookingStatus.Cancelled) : null,
                    b.Review != null ? b.Review.Rating : null))
                .ToListAsync();
            if (rows.Count > take)
            {
                rows.RemoveAt(rows.Count - 1);
                http.Response.Headers["X-Truncated"] = "true";
            }
            return Results.Ok(rows);
        }).WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsRead);

        // İşletme/personel iptali: iptal politikası uygulanmaz (K10). Kimlik doğrulama gelince personele kısıtlanacak.
        t.MapPost("/bookings/{id:int}/cancel", async (int id, HttpContext http, BookingEngine engine) =>
        {
            if (!await engine.CancelAsync(http.TenantId(), id)) return Results.NotFound();
            await http.NotifyWaitlistAsync(); // REZ-11
            return Results.NoContent();
        })
            .WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsWrite);

        // HİZ-07: onay bekleyen talebi onayla / reddet. Onayda müşteriye onay bildirimi, retde iptal bildirimi gider.
        t.MapPost("/bookings/{id:int}/approve", async (int id, HttpContext http, BookingEngine engine) =>
            await engine.DecideAsync(http.TenantId(), id, approve: true, null) switch
            {
                true => Results.NoContent(),
                false => Results.Conflict(new { error = "Yalnızca onay bekleyen ve saati geçmemiş talepler onaylanabilir." }),
                null => Results.NotFound(new { error = "Rezervasyon bulunamadı." })
            }).WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsWrite);

        t.MapPost("/bookings/{id:int}/reject", async (int id, RejectBookingDto? dto, HttpContext http, BookingEngine engine) =>
        {
            if (dto?.Reason?.Trim().Length > 500) return Results.BadRequest(new { error = "Gerekçe en fazla 500 karakter olabilir." });
            var outcome = await engine.DecideAsync(http.TenantId(), id, approve: false, dto?.Reason);
            if (outcome == true) await http.NotifyWaitlistAsync(); // REZ-11: reddedilen talebin saati boşaldı
            return outcome switch
            {
                true => Results.NoContent(),
                false => Results.Conflict(new { error = "Yalnızca onay bekleyen talepler reddedilebilir." }),
                null => Results.NotFound(new { error = "Rezervasyon bulunamadı." })
            };
        }).WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsWrite);

        // REZ-08: Tamamlandı / Gelmedi. Yalnızca başlangıç saati geldikten sonra; iptal edilmiş rezervasyon değiştirilemez.
        t.MapMethods("/bookings/{id:int}/status", ["PATCH"], async (int id, UpdateBookingStatusDto dto, HttpContext http, BookingEngine engine) =>
        {
            var (found, error) = await engine.UpdateStatusAsync(http.TenantId(), id, dto.Status);
            if (!found) return Results.NotFound(new { error = "Rezervasyon bulunamadı." });
            return error is null ? Results.NoContent() : Results.Conflict(new { error });
        }).WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsWrite);

        // REZ-07: personel saat değişikliği (atomik). Rezervasyon kodu değişmez.
        t.MapPost("/bookings/{id:int}/reschedule", async (int id, RescheduleDto dto, HttpContext http, BookingEngine engine) =>
        {
            var result = await engine.RescheduleAsync(http.TenantId(), id, dto.Start, dto.PreferredResourceIds);
            if (result.Success) await http.NotifyWaitlistAsync(); // eski saat boşaldı
            return ToHttp(result, created: false);
        })
            .WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsWrite);

        // REZ-07: müşteri kod + telefonla saatini değiştirir; iptal süresi (K10) geçmemiş olmalı.
        t.MapPost("/bookings/customer-reschedule", async (CustomerRescheduleDto dto, HttpContext http, BookingEngine engine) =>
        {
            var result = await engine.CustomerRescheduleAsync(http.TenantId(), dto.Code, dto.CustomerPhone, dto.Start, dto.PreferredResourceId);
            if (result.Success) await http.NotifyWaitlistAsync();
            return ToHttp(result, created: false);
        })
            .WithTags("Rezervasyon").RequireRateLimiting(RateLimits.PublicWrite);

        // Müşteri iptali: telefon eşleşmeli ve hizmetin iptal süresi geçmemiş olmalı (K10).
        // REZ-09: müşteri rezervasyonunu kod + telefonla görür. Telefon URL'de görünmesin diye POST.
        t.MapPost("/bookings/lookup", async (CustomerBookingDto dto, HttpContext http, BookingEngine engine) =>
        {
            var b = await engine.FindForCustomerAsync(http.TenantId(), dto.Code, dto.CustomerPhone);
            if (b is null)
                return Results.NotFound(new { error = "Bu kod ve telefonla eşleşen rezervasyon bulunamadı." });
            return Results.Ok(new CustomerBookingView(b.Code, b.Service!.Name, b.Start, b.End, b.Status.ToString(),
                b.Resources.Select(r => r.Resource!.Name).ToList(), b.CustomerName,
                await engine.CanCustomerCancelAsync(http.TenantId(), b), b.ServiceId,
                b.Resources.Select(r => r.ResourceId).ToList()));
        }).WithTags("Rezervasyon").RequireRateLimiting(RateLimits.PublicWrite);

        // Müşteri iptali: kod + telefon eşleşmeli ve hizmetin iptal süresi geçmemiş olmalı (K10).
        t.MapPost("/bookings/customer-cancel", async (CustomerBookingDto dto, HttpContext http, BookingEngine engine) =>
        {
            var outcome = await engine.CustomerCancelAsync(http.TenantId(), dto.Code, dto.CustomerPhone);
            if (outcome == CancelOutcome.Cancelled) await http.NotifyWaitlistAsync(); // REZ-11
            return outcome switch
            {
                CancelOutcome.Cancelled => Results.NoContent(),
                CancelOutcome.TooLate => Results.Conflict(new { error = "İptal süresi geçti. Lütfen işletmeyle iletişime geçin." }),
                _ => Results.NotFound(new { error = "Rezervasyon bulunamadı." })
            };
        }).WithTags("Rezervasyon").RequireRateLimiting(RateLimits.PublicWrite);

        // ------------------------------------------------------------------ Kapalı dönemler (K11, ÇAL-03/04)
        t.MapGet("/time-offs", async (DateTime? from, DateTime? to, int? resourceId, bool? includeExternal, HttpContext http, OpenSlotDbContext db) =>
        {
            var q = db.TimeOffs.AsNoTracking().Where(x => x.TenantId == http.TenantId());
            // TAK-02: dış takvimden gelen meşgul aralıklar varsayılan olarak dahildir (takvimde görünsün); listede gizlenebilir.
            if (includeExternal == false) q = q.Where(x => !x.IsExternal);
            if (from is { } f) q = q.Where(x => x.End > f);
            if (to is { } tt) q = q.Where(x => x.Start < tt);
            // Bir kaynağın kapalı dönemleri istenirse işletme geneli tatiller de dahil edilir.
            if (resourceId is { } rid) q = q.Where(x => x.ResourceId == rid || x.ResourceId == null);
            return await q.OrderBy(x => x.Start)
                .Select(x => new TimeOffView(x.Id, x.ResourceId, x.Resource != null ? x.Resource.Name : null, x.Start, x.End, x.Reason, x.IsExternal))
                .ToListAsync();
        }).WithTags("Kapalı dönemler").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.CatalogRead);

        t.MapPost("/time-offs", async (CreateTimeOffDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var error = Validation.ValidateTimeOff(dto.Start, dto.End, dto.Reason);
            if (error is not null)
                return Results.BadRequest(new { error });
            if (dto.ResourceId is { } rid && !await db.Resources.AnyAsync(r => r.Id == rid && r.TenantId == tenantId))
                return Results.BadRequest(new { error = "Kaynak bulunamadı." });

            var off = new TimeOff
            {
                TenantId = tenantId,
                ResourceId = dto.ResourceId,
                Start = dto.Start,
                End = dto.End,
                Reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim()
            };
            db.TimeOffs.Add(off);
            await db.SaveChangesAsync();

            // Mevcut rezervasyonlar otomatik iptal edilmez; panel bu listeyle kullanıcıyı uyarır.
            var conflicting = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tenantId && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending)
                            && b.Start < off.End && b.End > off.Start
                            && (off.ResourceId == null || b.Resources.Any(r => r.ResourceId == off.ResourceId)))
                .OrderBy(b => b.Start).Select(b => b.Id).ToListAsync();

            return Results.Created($"time-offs/{off.Id}", new { off.Id, conflictingBookingIds = conflicting });
        }).WithTags("Kapalı dönemler").RequireTenantRole(UserRole.Owner);

        // ÇAL-04: resmi tatiller listesi ve hızlı ekleme (işletme geneli kapalı dönem). Eklenmiş olanlar işaretlenir.
        t.MapGet("/time-offs/holidays", async (int? year, HttpContext http, OpenSlotDbContext db) =>
        {
            var y = year ?? http.TenantNow().Year;
            if (y is < 2000 or > 2100) return Results.BadRequest(new { error = "Geçersiz yıl." });
            var holidays = PublicHolidays.ForYear(y);
            var existing = await TenantWideOffsAsync(db, http.TenantId(), y);
            var now = http.TenantNow();
            return Results.Ok(new
            {
                Year = y,
                HasReligiousHolidays = PublicHolidays.HasReligiousHolidays(y),
                Items = holidays.Select(h => new
                {
                    h.Key, h.Name, h.Start, h.End, h.HalfDay,
                    Added = existing.Contains((h.Start, h.End)),
                    Past = h.End <= now
                })
            });
        }).WithTags("Kapalı dönemler").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        t.MapPost("/time-offs/holidays", async (AddHolidaysDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var selected = PublicHolidays.ForYear(dto.Year).Where(h => dto.Keys?.Contains(h.Key) == true).ToList();
            if (selected.Count == 0) return Results.BadRequest(new { error = "En az bir tatil seçin." });
            var existing = await TenantWideOffsAsync(db, tenantId, dto.Year);
            var toAdd = selected.Where(h => !existing.Contains((h.Start, h.End)))
                .Select(h => new TimeOff { TenantId = tenantId, ResourceId = null, Start = h.Start, End = h.End, Reason = h.Name })
                .ToList();
            db.TimeOffs.AddRange(toAdd);
            await db.SaveChangesAsync();

            // Mevcut rezervasyonlar otomatik iptal edilmez; panel bunları uyarı olarak gösterir.
            var conflicting = new List<int>();
            foreach (var off in toAdd)
                conflicting.AddRange(await db.Bookings.AsNoTracking()
                    .Where(b => b.TenantId == tenantId && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending) && b.Start < off.End && b.End > off.Start)
                    .Select(b => b.Id).ToListAsync());
            return Results.Ok(new { added = toAdd.Count, skipped = selected.Count - toAdd.Count, conflictingBookingIds = conflicting.Distinct() });
        }).WithTags("Kapalı dönemler").RequireTenantRole(UserRole.Owner);

        t.MapDelete("/time-offs/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            if (await db.TimeOffs.AnyAsync(x => x.Id == id && x.TenantId == http.TenantId() && x.IsExternal))
                return Results.Conflict(new { error = "Bu aralık kişinin dış takviminden geliyor; orada silinince bir sonraki eşitlemede kalkar.", code = "external" });
            var affected = await db.TimeOffs.Where(x => x.Id == id && x.TenantId == http.TenantId()).ExecuteDeleteAsync();
            if (affected == 1) await http.NotifyWaitlistAsync(); // REZ-11: kapanan saatler yeniden açıldı
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "Kapalı dönem bulunamadı." });
        }).WithTags("Kapalı dönemler").RequireTenantRole(UserRole.Owner);

        // ------------------------------------------------------------------ Özel çalışma saatleri (ÇAL-05)
        t.MapGet("/special-hours", async (DateOnly? from, DateOnly? to, HttpContext http, OpenSlotDbContext db) =>
        {
            var q = db.SpecialHours.AsNoTracking().Where(x => x.TenantId == http.TenantId());
            if (from is { } f) q = q.Where(x => x.Date >= f);
            if (to is { } tt) q = q.Where(x => x.Date <= tt);
            var rows = await q.OrderBy(x => x.Date).ThenBy(x => x.ResourceId).ThenBy(x => x.StartTime)
                .Select(x => new { x.ResourceId, ResourceName = x.Resource != null ? x.Resource.Name : null, x.Date, x.Note, x.StartTime, x.EndTime })
                .ToListAsync();
            return rows.GroupBy(x => (x.ResourceId, x.Date))
                .Select(g => new SpecialHoursView(g.Key.ResourceId, g.First().ResourceName, g.Key.Date, g.First().Note,
                    g.Select(x => new TimeRangeDto(x.StartTime, x.EndTime)).ToList()))
                .ToList();
        }).WithTags("Özel saatler").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.CatalogRead);

        // Aynı (kapsam, tarih) için önceki aralıkların yerine geçer (idempotent PUT).
        t.MapPut("/special-hours", async (SpecialHoursDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var error = Validation.ValidateSpecialHours(dto.Intervals, dto.Note);
            if (error is not null) return Results.BadRequest(new { error });
            if (dto.ResourceId is { } rid && !await db.Resources.AnyAsync(r => r.Id == rid && r.TenantId == tenantId))
                return Results.BadRequest(new { error = "Kaynak bulunamadı." });

            var note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.SpecialHours.Where(x => x.TenantId == tenantId && x.ResourceId == dto.ResourceId && x.Date == dto.Date).ExecuteDeleteAsync();
            db.SpecialHours.AddRange(dto.Intervals!.OrderBy(i => i.Start).Select(i => new SpecialHour
            {
                TenantId = tenantId, ResourceId = dto.ResourceId, Date = dto.Date, StartTime = i.Start, EndTime = i.End, Note = note
            }));
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            // Yeni saatlerin dışında kalan onaylı rezervasyonlar otomatik iptal edilmez; panel uyarır.
            var dayStart = dto.Date.ToDateTime(TimeOnly.MinValue);
            var dayBookings = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tenantId && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending) && b.Start >= dayStart && b.Start < dayStart.AddDays(1)
                            && (dto.ResourceId == null || b.Resources.Any(r => r.ResourceId == dto.ResourceId)))
                .Select(b => new { b.Id, b.Start, b.End }).ToListAsync();
            var outside = dayBookings
                .Where(b => !dto.Intervals!.Any(i => i.Start <= TimeOnly.FromDateTime(b.Start)
                    && (b.End.Date > b.Start.Date ? i.End == TimeOnly.MaxValue : TimeOnly.FromDateTime(b.End) <= i.End)))
                .OrderBy(b => b.Start).Select(b => b.Id).ToList();
            await http.NotifyWaitlistAsync(); // REZ-11: özel saat günü açmış / genişletmiş olabilir
            return Results.Ok(new { conflictingBookingIds = outside });
        }).WithTags("Özel saatler").RequireTenantRole(UserRole.Owner);

        t.MapDelete("/special-hours", async (DateOnly date, int? resourceId, HttpContext http, OpenSlotDbContext db) =>
        {
            var affected = await db.SpecialHours
                .Where(x => x.TenantId == http.TenantId() && x.ResourceId == resourceId && x.Date == date).ExecuteDeleteAsync();
            if (affected > 0) await http.NotifyWaitlistAsync();
            return affected > 0 ? Results.NoContent() : Results.NotFound(new { error = "Özel gün bulunamadı." });
        }).WithTags("Özel saatler").RequireTenantRole(UserRole.Owner);

        // Teşhis: kapasitesi aşılmış kaynak var mı? (Demo modunda girişsiz; aksi halde yalnızca işletme sahibi.) (Yük testinden sonra çift rezervasyonu kanıtlamak için)
        var diagnostics = t.MapGet("/diagnostics/conflicts", async (HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var rows = await db.BookingResources.AsNoTracking()
                .Where(br => br.Booking!.TenantId == tenantId && (br.Booking.Status == BookingStatus.Confirmed || br.Booking.Status == BookingStatus.Pending))
                .Select(br => new
                {
                    br.ResourceId, ResourceName = br.Resource!.Name, br.Resource.Capacity, br.Resource.BufferMinutes,
                    br.BookingId, br.Booking!.Start, br.Booking.End, br.Quantity
                }).ToListAsync();

            var conflicts = new List<ConflictView>();
            foreach (var g in rows.GroupBy(r => r.ResourceId))
            {
                // Her rezervasyonun başlangıç anında kullanılan toplam kapasiteye bak.
                foreach (var b in g)
                {
                    var buffer = TimeSpan.FromMinutes(b.BufferMinutes);
                    var active = g.Where(o => o.Start <= b.Start && o.End + buffer > b.Start).ToList();
                    var used = active.Sum(o => o.Quantity);
                    if (used > b.Capacity && !conflicts.Any(c => c.ResourceId == b.ResourceId && c.At == b.Start))
                        conflicts.Add(new ConflictView(b.ResourceId, b.ResourceName, b.Capacity, used, b.Start,
                            active.Select(o => o.BookingId).ToList()));
                }
            }
            return Results.Ok(new { conflictCount = conflicts.Count, conflicts });
        }).WithTags("Demo");
        if (!demoMode)
            diagnostics.RequireTenantRole(UserRole.Owner);
    }

    private static async Task<bool> RequirementTypesBelongToTenantAsync(OpenSlotDbContext db, int tenantId, List<RequirementDto> reqs)
    {
        var typeIds = reqs.Select(r => r.ResourceTypeId).Distinct().ToList();
        var valid = await db.ResourceTypes.CountAsync(x => x.TenantId == tenantId && typeIds.Contains(x.Id));
        return valid == typeIds.Count;
    }

    private static Task<int> FutureResourceBookingsAsync(OpenSlotDbContext db, int resourceId, DateTime now)
    {
        return db.BookingResources.CountAsync(br => br.ResourceId == resourceId
            && (br.Booking!.Status == BookingStatus.Confirmed || br.Booking.Status == BookingStatus.Pending) && br.Booking.Start >= now);
    }

    private static Task<int> FutureServiceBookingsAsync(OpenSlotDbContext db, int serviceId, DateTime now)
    {
        return db.Bookings.CountAsync(b => b.ServiceId == serviceId
            && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending) && b.Start >= now);
    }

    /// <summary>Yıla değen işletme geneli kapalı dönemler (aynı tatil iki kez eklenmesin).</summary>
    private static async Task<HashSet<(DateTime, DateTime)>> TenantWideOffsAsync(OpenSlotDbContext db, int tenantId, int year)
    {
        var from = new DateTime(year, 1, 1);
        var rows = await db.TimeOffs.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ResourceId == null && x.End > from && x.Start < from.AddYears(1))
            .Select(x => new { x.Start, x.End }).ToListAsync();
        return rows.Select(x => (x.Start, x.End)).ToHashSet();
    }

    private static IResult ToHttp(BookingResult r, bool created = true)
    {
        if (r.Success)
        {
            var body = new
            {
                r.Booking!.Id, r.Booking.Code, r.Booking.Start, r.Booking.End, Status = r.Booking.Status.ToString(),
                Resources = r.Booking.Resources.Select(x => new { x.ResourceId, x.Quantity })
            };
            return created ? Results.Created($"bookings/{r.Booking.Id}", body) : Results.Ok(body);
        }
        return r.Error switch
        {
            BookingError.ServiceNotFound or BookingError.NotFound => Results.NotFound(new { error = r.Message }),
            BookingError.NoAvailableResource => Results.Conflict(new { error = r.Message }),
            BookingError.TooLate => Results.Conflict(new { error = r.Message, code = "too_late" }),
            BookingError.DailyLimit => Results.Json(new { error = r.Message, code = "daily_limit" }, statusCode: StatusCodes.Status429TooManyRequests),
            BookingError.TenantSuspended => Results.Json(new { error = r.Message, code = "tenant_suspended" }, statusCode: StatusCodes.Status403Forbidden),
            _ => Results.BadRequest(new { error = r.Message })
        };
    }
}

/// <summary>/api/t/{slug} altındaki her istekte tenant'ı bulur. Yoksa 404.</summary>
public class TenantFilter(OpenSlotDbContext db) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var slug = ctx.HttpContext.GetRouteValue("slug")?.ToString()?.ToLowerInvariant();
        var tenant = await db.Tenants.AsNoTracking().Where(t => t.Slug == slug)
            .Select(t => new { t.Id, t.TimeZone }).FirstOrDefaultAsync();
        if (tenant is null)
            return Results.NotFound(new { error = $"'{slug}' adlı işletme bulunamadı." });
        ctx.HttpContext.Items["TenantId"] = tenant.Id;
        ctx.HttpContext.Items["TenantTimeZone"] = tenant.TimeZone;
        return await next(ctx);
    }
}

public static class HttpContextExtensions
{
    public static int TenantId(this HttpContext http) => (int)http.Items["TenantId"]!;

    /// <summary>İşletmenin saat dilimindeki şu an (TenantFilter'dan sonra kullanılır).</summary>
    public static DateTime TenantNow(this HttpContext http) =>
        TenantTime.LocalNow(http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow(), http.Items["TenantTimeZone"] as string);
}
