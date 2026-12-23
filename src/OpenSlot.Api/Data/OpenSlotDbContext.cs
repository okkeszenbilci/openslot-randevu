using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Data;

public class OpenSlotDbContext(DbContextOptions<OpenSlotDbContext> options) : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<ResourceType> ResourceTypes => Set<ResourceType>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<WorkingHour> WorkingHours => Set<WorkingHour>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceRequirement> ServiceRequirements => Set<ServiceRequirement>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingResource> BookingResources => Set<BookingResource>();
    public DbSet<TimeOff> TimeOffs => Set<TimeOff>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Consent> Consents => Set<Consent>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<Webhook> Webhooks => Set<Webhook>();
    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();
    public DbSet<NotificationTemplateOverride> NotificationTemplates => Set<NotificationTemplateOverride>();
    public DbSet<PlatformEmailTemplate> PlatformEmailTemplates => Set<PlatformEmailTemplate>();
    public DbSet<OpenSlot.Api.Telegram.TelegramSettings> TelegramSettings => Set<OpenSlot.Api.Telegram.TelegramSettings>();
    public DbSet<OpenSlot.Api.Telegram.TelegramMessage> TelegramMessages => Set<OpenSlot.Api.Telegram.TelegramMessage>();
    public DbSet<OpenSlot.Api.WhatsApp.WhatsAppSettings> WhatsAppSettings => Set<OpenSlot.Api.WhatsApp.WhatsAppSettings>();
    public DbSet<OpenSlot.Api.WhatsApp.WhatsAppTemplate> WhatsAppTemplates => Set<OpenSlot.Api.WhatsApp.WhatsAppTemplate>();
    public DbSet<OpenSlot.Api.WhatsApp.WhatsAppContact> WhatsAppContacts => Set<OpenSlot.Api.WhatsApp.WhatsAppContact>();
    public DbSet<OpenSlot.Api.Sites.SalesContact> SalesContact => Set<OpenSlot.Api.Sites.SalesContact>();
    public DbSet<OpenSlot.Api.Legal.LegalInfo> LegalInfo => Set<OpenSlot.Api.Legal.LegalInfo>();
    public DbSet<SpecialHour> SpecialHours => Set<SpecialHour>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PanelEvent> PanelEvents => Set<PanelEvent>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<PlatformSecret> PlatformSecrets => Set<PlatformSecret>();
    public DbSet<SignupRequest> SignupRequests => Set<SignupRequest>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<TenantSmsAccount> TenantSmsAccounts => Set<TenantSmsAccount>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<SupportAttachment> SupportAttachments => Set<SupportAttachment>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<CustomerPackage> CustomerPackages => Set<CustomerPackage>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<StoredImage> StoredImages => Set<StoredImage>();
    public DbSet<TenantDomain> TenantDomains => Set<TenantDomain>();
    public DbSet<SitePayment> SitePayments => Set<SitePayment>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Tenant>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.TimeZone).HasMaxLength(64).IsRequired().HasDefaultValue(Tenant.DefaultTimeZone);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired().HasDefaultValue("TRY");
            e.Property(x => x.LogoUrl).HasMaxLength(500);
            e.Property(x => x.PrimaryColor).HasMaxLength(7).IsRequired().HasDefaultValue("#2563EB");
            e.Property(x => x.Theme).HasMaxLength(30).IsRequired().HasDefaultValue("modern");
            e.Property(x => x.ContactPhone).HasMaxLength(30);
            e.Property(x => x.ContactEmail).HasMaxLength(256);
            e.Property(x => x.RequestedDomain).HasMaxLength(253).IsUnicode(false);
            e.Property(x => x.RequestedDomainStatus).HasConversion<byte>();
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.PrivacyNotice).HasMaxLength(8000);
            e.Property(x => x.PrivacyNoticeVersion).HasDefaultValue(1);
            e.Property(x => x.AllowResourceChoice).HasDefaultValue(true);
            e.Property(x => x.NotificationsEnabled).HasDefaultValue(true);
            e.Property(x => x.ReminderHours).HasDefaultValue(24);
            e.Property(x => x.MaxBookingsPerPhonePerDay).HasDefaultValue(0);
            e.Property(x => x.SuspensionReason).HasMaxLength(500);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Tenant_MaxBookingsPerPhone", "[MaxBookingsPerPhonePerDay] BETWEEN 0 AND 50");
                t.HasCheckConstraint("CK_Tenant_NoticeVersion", "[PrivacyNoticeVersion] >= 1");
                t.HasCheckConstraint("CK_Tenant_ReminderHours", "[ReminderHours] BETWEEN 0 AND 168");
                t.HasCheckConstraint("CK_Tenant_Retention", "[DataRetentionMonths] BETWEEN 0 AND 120");
            });
        });

        b.Entity<Consent>(e =>
        {
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasOne(x => x.Booking).WithMany()
                .HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.BookingId);
        });

        b.Entity<ResourceType>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        });

        b.Entity<Resource>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.PhotoUrl).HasMaxLength(500);
            e.Property(x => x.ExternalCalendarUrl).HasMaxLength(1000);
            e.Property(x => x.ExternalCalendarError).HasMaxLength(300);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Resource_Capacity", "[Capacity] >= 1");
                t.HasCheckConstraint("CK_Resource_Buffer", "[BufferMinutes] >= 0");
            });
            e.HasOne(x => x.ResourceType).WithMany(x => x.Resources)
                .HasForeignKey(x => x.ResourceTypeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CalendarToken).HasMaxLength(64).IsUnicode(false);
            e.HasIndex(x => x.CalendarToken).IsUnique().HasFilter("[CalendarToken] IS NOT NULL");
        });

        b.Entity<WorkingHour>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_WorkingHour_Range", "[EndTime] > [StartTime]"));
        });

        b.Entity<Service>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Price).HasPrecision(10, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Service_Price", "[Price] IS NULL OR [Price] >= 0");
                t.HasCheckConstraint("CK_Service_Duration", "[DurationMinutes] > 0");
                t.HasCheckConstraint("CK_Service_Step", "[SlotStepMinutes] > 0");
                t.HasCheckConstraint("CK_Service_MinNotice", "[MinNoticeMinutes] >= 0");
                t.HasCheckConstraint("CK_Service_MaxAdvance", "[MaxAdvanceDays] IS NULL OR [MaxAdvanceDays] >= 1");
                t.HasCheckConstraint("CK_Service_CancelNotice", "[CancelNoticeMinutes] >= 0");
            });
        });

        b.Entity<User>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            e.Property(x => x.Role).HasConversion<byte>();
            e.Property(x => x.Phone).HasMaxLength(30);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.TenantId);
            // Platform yöneticisi hiçbir işletmeye bağlı olmaz; diğer roller mutlaka bir işletmeye bağlıdır.
            e.ToTable(t => t.HasCheckConstraint("CK_User_RoleTenant",
                "([Role] = 1 AND [TenantId] IS NULL) OR ([Role] <> 1 AND [TenantId] IS NOT NULL)"));
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TimeOff>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(200);
            e.ToTable(t => t.HasCheckConstraint("CK_TimeOff_Range", "[End] > [Start]"));
            e.HasIndex(x => new { x.ResourceId, x.IsExternal });
            // Kaynak silinirse kapalı dönemleri de silinir. Tenant FK'si NO ACTION: SQL Server
            // Tenant → Resource → TimeOff ile Tenant → TimeOff arasında iki cascade yoluna izin vermez.
            e.HasOne(x => x.Resource).WithMany()
                .HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.TenantId, x.Start });
        });

        b.Entity<CustomerPackage>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Note).HasMaxLength(500);
            e.Property(x => x.Price).HasPrecision(10, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_CustomerPackage_Sessions", "[Sessions] BETWEEN 1 AND 500");
                t.HasCheckConstraint("CK_CustomerPackage_Price", "[Price] IS NULL OR [Price] >= 0");
            });
            e.HasOne(x => x.Customer).WithMany(c => c.Packages).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.TenantId, x.CustomerId });
        });

        b.Entity<StoredImage>(e =>
        {
            e.Property(x => x.ContentType).HasMaxLength(32);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.TenantId);
        });

        b.Entity<Review>(e =>
        {
            e.Property(x => x.Comment).HasMaxLength(1000);
            e.ToTable(t => t.HasCheckConstraint("CK_Review_Rating", "[Rating] BETWEEN 1 AND 5"));
            e.HasOne(x => x.Booking).WithOne(x => x.Review).HasForeignKey<Review>(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.BookingId).IsUnique();
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
        });

        b.Entity<ServiceRequirement>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_ServiceRequirement_Qty", "[Quantity] >= 1"));
            e.HasOne(x => x.ResourceType).WithMany()
                .HasForeignKey(x => x.ResourceTypeId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Booking>(e =>
        {
            e.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CustomerPhone).HasMaxLength(30).IsRequired();
            e.Property(x => x.Price).HasPrecision(10, 2);
            e.Property(x => x.CustomerEmail).HasMaxLength(256);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.Status).HasConversion<byte>();
            e.HasOne(x => x.Customer).WithMany(c => c.Bookings)
                .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.CustomerId);
            e.Property(x => x.Code).HasMaxLength(12).IsUnicode(false).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.Property(x => x.CancelReason).HasMaxLength(500);
            e.ToTable(t => t.HasCheckConstraint("CK_Booking_Range", "[End] > [Start]"));
            e.HasOne(x => x.Service).WithMany()
                .HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.TenantId, x.Start });
            e.HasIndex(x => x.SeriesId).HasFilter("[SeriesId] IS NOT NULL");
            e.HasOne(x => x.Package).WithMany(p => p.Bookings)
                .HasForeignKey(x => x.PackageId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.PackageId).HasFilter("[PackageId] IS NOT NULL");
            e.Property(x => x.ReviewToken).HasMaxLength(64).IsUnicode(false);
            e.HasIndex(x => x.ReviewToken).IsUnique().HasFilter("[ReviewToken] IS NOT NULL");
        });

        b.Entity<Customer>(e =>
        {
            e.Property(x => x.PhoneKey).HasMaxLength(40).IsUnicode(false).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(30).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.BlockReason).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantId, x.PhoneKey }).IsUnique();
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
        });

        // Masaüstü bildirimleri: panel "şu id'den sonraki olaylar" diye sorar; eski kayıtlar tarihe göre silinir.
        // Rezervasyona yabancı anahtar yok: olay, silinen/anonimleştirilen rezervasyonu tutmaz (okurken atlanır).
        b.Entity<PanelEvent>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Id });
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => x.PushedAt);
        });

        // Web Push: kullanıcı silinince abonelikleri de gider. İşletme yalnızca sorgu için (yabancı anahtar yok:
        // SQL Server'da işletme → kullanıcı → abonelik ile ikinci bir silme yolu oluşur).
        b.Entity<PushSubscription>(e =>
        {
            e.Property(x => x.Endpoint).HasMaxLength(2000).IsRequired();
            e.Property(x => x.EndpointHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.P256dh).HasMaxLength(100).IsRequired();
            e.Property(x => x.Auth).HasMaxLength(40).IsRequired();
            e.Property(x => x.PasswordStamp).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.EndpointHash).IsUnique();
            e.HasIndex(x => x.TenantId);
            e.HasIndex(x => x.UserId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PlatformSecret>(e =>
        {
            e.HasKey(x => x.Name);
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Value).HasMaxLength(2000).IsRequired();
        });

        b.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Actor).HasMaxLength(256).IsRequired();
            e.Property(x => x.Action).HasMaxLength(200).IsUnicode(false).IsRequired();
            e.Property(x => x.Path).HasMaxLength(400).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(50);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasIndex(x => x.CreatedAt);
        });

        b.Entity<PasswordResetToken>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64).IsUnicode(false).IsFixedLength().IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TenantDomain>(e =>
        {
            e.Property(x => x.Host).HasMaxLength(253).IsUnicode(false).IsRequired();
            e.Property(x => x.LastError).HasMaxLength(500);
            // Bir alan adı yalnızca bir işletmeye ait olabilir.
            e.HasIndex(x => x.Host).IsUnique();
            e.HasIndex(x => x.TenantId);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<SitePayment>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasIndex(x => x.TenantId);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Tenant>().Property(x => x.TermsVersion).HasMaxLength(20).IsUnicode(false);

        b.Entity<TenantSmsAccount>(e =>
        {
            e.HasKey(x => x.TenantId);
            e.Property(x => x.UserCode).HasMaxLength(50).IsRequired();
            e.Property(x => x.Header).HasMaxLength(11).IsRequired();
            e.Property(x => x.ProtectedPassword).HasMaxLength(2000).IsUnicode(false).IsRequired();
            e.HasOne<Tenant>().WithOne().HasForeignKey<TenantSmsAccount>(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<DataProtectionKey>(e =>
        {
            e.Property(x => x.FriendlyName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Xml).IsRequired();
        });
        b.Entity<SupportTicket>(e =>
        {
            e.Property(x => x.Subject).HasMaxLength(SupportRules.MaxSubject).IsRequired();
            e.Property(x => x.Category).HasConversion<byte>();
            e.Property(x => x.Status).HasConversion<byte>();
            e.HasIndex(x => new { x.TenantId, x.LastMessageAt });
            e.HasIndex(x => new { x.Status, x.LastMessageAt });
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Messages).WithOne().HasForeignKey(m => m.TicketId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<SupportAttachment>(e =>
        {
            e.Property(x => x.FileName).HasMaxLength(OpenSlot.Api.Api.SupportAttachments.MaxNameLength).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(40).IsRequired();
            e.HasOne<SupportMessage>().WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasIndex(x => new { x.MessageId, x.CreatedAt });
        });
        b.Entity<SupportMessage>(e =>
        {
            e.Property(x => x.Body).HasMaxLength(SupportRules.MaxBody).IsRequired();
            e.Property(x => x.AuthorName).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.TicketId, x.CreatedAt });
        });
        b.Entity<SignupRequest>(e =>
        {
            e.Property(x => x.TermsVersion).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.BusinessName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            e.Property(x => x.Template).HasMaxLength(50);
            e.Property(x => x.OwnerName).HasMaxLength(200).IsRequired();
            e.Property(x => x.OwnerPhone).HasMaxLength(30);
            e.Property(x => x.RequestedDomain).HasMaxLength(253).IsUnicode(false);
            e.Property(x => x.RequestedDomainStatus).HasConversion<byte>();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            e.Property(x => x.TokenHash).HasMaxLength(64).IsUnicode(false).IsFixedLength().IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasIndex(x => x.TokenHash).IsUnique();
            // Aynı e-posta ve aynı kısa ad için aynı anda tek bekleyen istek.
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.ExpiresAt);
        });

        b.Entity<WaitlistEntry>(e =>
        {
            e.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CustomerPhone).HasMaxLength(30).IsRequired();
            e.Property(x => x.PhoneKey).HasMaxLength(40).IsUnicode(false).IsRequired();
            e.Property(x => x.CustomerEmail).HasMaxLength(256);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.Property(x => x.Status).HasConversion<byte>();
            e.HasIndex(x => new { x.TenantId, x.ServiceId, x.Date, x.PhoneKey }).IsUnique();
            e.HasIndex(x => new { x.Status, x.Date });
            e.Property(x => x.HoldResources).HasMaxLength(200).IsUnicode(false);
            e.Property(x => x.HoldToken).HasMaxLength(64).IsUnicode(false);
            e.HasIndex(x => x.HoldToken).IsUnique().HasFilter("[HoldToken] IS NOT NULL");
            e.HasIndex(x => new { x.TenantId, x.Status, x.HoldUntil });
            e.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<SpecialHour>(e =>
        {
            e.Property(x => x.Note).HasMaxLength(200);
            e.HasIndex(x => new { x.TenantId, x.Date });
            e.HasOne(x => x.Resource).WithMany().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            e.ToTable(t => t.HasCheckConstraint("CK_SpecialHour_Range", "[EndTime] > [StartTime]"));
        });

        b.Entity<OpenSlot.Api.Sites.SalesContact>(e =>
        {
            e.ToTable("SalesContact", t => t.HasCheckConstraint("CK_SalesContact_Single", "[Id] = 1"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Email).HasMaxLength(OpenSlot.Api.Sites.SalesContactEndpoints.MaxEmail);
        });

        b.Entity<OpenSlot.Api.Legal.LegalInfo>(e =>
        {
            e.ToTable("LegalInfo", t => t.HasCheckConstraint("CK_LegalInfo_Single", "[Id] = 1"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CompanyName).HasMaxLength(200);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.TaxOffice).HasMaxLength(100);
            e.Property(x => x.TaxNumber).HasMaxLength(20);
            e.Property(x => x.Mersis).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Kep).HasMaxLength(200);
            e.Property(x => x.Court).HasMaxLength(100);
        });
        b.Entity<OpenSlot.Api.Telegram.TelegramSettings>(e =>
        {
            e.ToTable("TelegramSettings", t => t.HasCheckConstraint("CK_TelegramSettings_Single", "[Id] = 1"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ProtectedToken).HasMaxLength(2000).IsRequired();
            e.Property(x => x.BotName).HasMaxLength(100).IsRequired();
            e.Property(x => x.ChatName).HasMaxLength(200);
            e.Property(x => x.LastError).HasMaxLength(300);
        });
        b.Entity<OpenSlot.Api.Telegram.TelegramMessage>(e =>
        {
            e.ToTable("TelegramMessages");
            e.Property(x => x.Text).HasMaxLength(1000).IsRequired();
            e.HasIndex(x => x.NextAttemptAt);
        });
        b.Entity<OpenSlot.Api.WhatsApp.WhatsAppSettings>(e =>
        {
            e.ToTable("WhatsAppSettings", t => t.HasCheckConstraint("CK_WhatsAppSettings_Single", "[Id] = 1"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.PhoneNumberId).HasMaxLength(40).IsUnicode(false).IsRequired();
            e.Property(x => x.BusinessAccountId).HasMaxLength(40).IsUnicode(false).IsRequired();
            e.Property(x => x.ProtectedToken).HasMaxLength(4000).IsUnicode(false).IsRequired();
            e.Property(x => x.ProtectedAppSecret).HasMaxLength(2000).IsUnicode(false).IsRequired();
            e.Property(x => x.VerifyToken).HasMaxLength(100).IsUnicode(false).IsRequired();
            e.Property(x => x.DisplayPhone).HasMaxLength(40).IsRequired();
            e.Property(x => x.VerifiedName).HasMaxLength(200).IsRequired();
            e.Property(x => x.PhoneStatus).HasMaxLength(40).IsRequired();
            e.Property(x => x.LastError).HasMaxLength(500);
        });
        b.Entity<OpenSlot.Api.WhatsApp.WhatsAppTemplate>(e =>
        {
            e.ToTable("WhatsAppTemplates");
            e.HasKey(x => x.Kind);
            e.Property(x => x.Kind).HasConversion<byte>().ValueGeneratedNever();
            e.Property(x => x.Status).HasMaxLength(40).IsRequired();
            e.Property(x => x.Category).HasMaxLength(40).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(300);
        });
        b.Entity<OpenSlot.Api.WhatsApp.WhatsAppContact>(e =>
        {
            e.ToTable("WhatsAppContacts");
            e.HasKey(x => x.Phone);
            e.Property(x => x.Phone).HasMaxLength(20).IsUnicode(false);
        });
        b.Entity<PlatformEmailTemplate>(e =>
        {
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(40);
            e.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            e.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        });
        b.Entity<NotificationTemplateOverride>(e =>
        {
            e.ToTable("NotificationTemplates");
            e.Property(x => x.Kind).HasConversion<byte>();
            e.Property(x => x.Channel).HasConversion<byte>();
            e.Property(x => x.Subject).HasMaxLength(200);
            e.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Kind, x.Channel }).IsUnique();
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<NotificationLog>(e =>
        {
            e.Property(x => x.Kind).HasConversion<byte>();
            e.Property(x => x.Channel).HasConversion<byte>();
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.Recipient).HasMaxLength(256).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(300);
            e.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            e.Property(x => x.LastError).HasMaxLength(1000);
            e.Property(x => x.TemplateValues).HasMaxLength(1500);
            e.Property(x => x.ExternalId).HasMaxLength(300).IsUnicode(false);
            e.HasIndex(x => x.ExternalId).HasFilter("[ExternalId] IS NOT NULL");
            e.HasOne(x => x.Booking).WithMany()
                .HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.WaitlistEntry).WithMany()
                .HasForeignKey(x => x.WaitlistEntryId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.WaitlistEntryId);
            // Bildirim ya bir rezervasyona ya bir bekleme kaydına aittir (REZ-11).
            e.ToTable(t => t.HasCheckConstraint("CK_NotificationLog_Target",
                "([BookingId] IS NOT NULL AND [WaitlistEntryId] IS NULL) OR ([BookingId] IS NULL AND [WaitlistEntryId] IS NOT NULL)"));
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            // Aynı rezervasyona aynı türde, aynı kanaldan tek onay / iptal / hatırlatma (hatırlatma iki kez gitmez).
            // Saat değişikliği (4) birden çok kez olabileceği için kapsam dışı.
            e.HasIndex(x => new { x.BookingId, x.Kind, x.Channel }).IsUnique().HasFilter("[Kind] IN (1, 2, 3, 5)");
            // Arka plan görevi: "zamanı gelmiş bekleyenler".
            e.HasIndex(x => new { x.Status, x.NextAttemptAt });
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
        });

        b.Entity<ApiKey>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
            e.Property(x => x.KeyHash).HasMaxLength(64).IsFixedLength().IsRequired();
            e.Property(x => x.Scopes).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Prefix).IsUnique();
            e.HasIndex(x => x.TenantId);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Webhook>(e =>
        {
            e.Property(x => x.Url).HasMaxLength(500).IsRequired();
            e.Property(x => x.Events).HasMaxLength(200).IsRequired();
            e.Property(x => x.Secret).HasMaxLength(100).IsUnicode(false).IsRequired();
            e.HasIndex(x => x.TenantId);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<WebhookDelivery>(e =>
        {
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.Event).HasMaxLength(40).IsRequired();
            e.Property(x => x.Payload).IsRequired();
            e.Property(x => x.LastError).HasMaxLength(1000);
            e.HasOne(x => x.Webhook).WithMany().HasForeignKey(x => x.WebhookId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.Status, x.NextAttemptAt });
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
        });

        b.Entity<BookingResource>(e =>
        {
            e.HasKey(x => new { x.BookingId, x.ResourceId });
            e.ToTable(t => t.HasCheckConstraint("CK_BookingResource_Qty", "[Quantity] >= 1"));
            e.HasOne(x => x.Resource).WithMany()
                .HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Restrict);
            // Çakışma sorgusu "bu kaynağın rezervasyonları" diye arar: ResourceId önde olan index şart.
            e.HasIndex(x => new { x.ResourceId, x.BookingId });
        });
    }
}
