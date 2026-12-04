using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Auth;

public static class Bootstrap
{
    /// <summary>
    /// İlk platform yöneticisi ortam değişkenlerinden açılır (Bootstrap__AdminEmail, Bootstrap__AdminPassword).
    /// Bu e-postayla kullanıcı zaten varsa hiçbir şey yapılmaz; şifre sonradan değiştirilebilir.
    /// </summary>
    public static async Task EnsurePlatformAdminAsync(OpenSlotDbContext db, PasswordService passwords, IConfiguration config, ILogger logger)
    {
        var email = config["Bootstrap:AdminEmail"];
        var password = config["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            if (!await db.Users.AnyAsync(u => u.Role == UserRole.PlatformAdmin))
                logger.LogWarning("Platform yöneticisi yok. Bootstrap__AdminEmail ve Bootstrap__AdminPassword ortam değişkenlerini ayarlayın.");
            return;
        }

        var error = Validation.ValidateEmail(email) ?? Validation.ValidatePassword(password);
        if (error is not null)
            throw new InvalidOperationException($"Bootstrap yönetici ayarı geçersiz: {error}");

        var normalized = Validation.NormalizeEmail(email);
        if (await db.Users.AnyAsync(u => u.Email == normalized))
            return;

        var admin = new User { Email = normalized, Name = config["Bootstrap:AdminName"] ?? "Platform Yöneticisi", Role = UserRole.PlatformAdmin };
        admin.PasswordHash = passwords.Hash(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        logger.LogInformation("Platform yöneticisi oluşturuldu: {Email}", normalized);
    }
}
