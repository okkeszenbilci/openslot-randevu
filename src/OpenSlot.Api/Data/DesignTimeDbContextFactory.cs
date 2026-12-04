using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpenSlot.Api.Data;

/// <summary>
/// "dotnet ef migrations ..." komutları için. Uygulamayı (JWT anahtarı, ilk yönetici vb.) başlatmadan
/// DbContext oluşturur; migration üretmek için veritabanına bağlanmak gerekmez.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<OpenSlotDbContext>
{
    public OpenSlotDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<OpenSlotDbContext>()
            .UseSqlServer("Server=localhost;Database=OpenSlot_DesignTime;Trusted_Connection=True")
            .Options);
}
