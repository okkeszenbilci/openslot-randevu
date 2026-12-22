using System.Text.Json;
using OpenSlot.Api.Telegram;

namespace OpenSlot.Tests;

public class TelegramTests
{
    [Theory]
    [InlineData("123456789:AAFakeTokenForUnitTests_0123456789-abc", true)]
    [InlineData("123456789", false)]
    [InlineData("123456789:kisa", false)]
    [InlineData("123456789:AAFakeTokenForUnitTests_0123456789/../x", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Anahtar_bicimi(string? token, bool ok) => Assert.Equal(ok, TelegramClient.LooksLikeToken(token));

    [Fact]
    public void Sohbetler_en_yeni_once_tekrarsiz_ve_cikarilan_grup_yok()
    {
        var chats = TelegramClient.ParseChats(JsonDocument.Parse("""
            [
              {"update_id":1,"message":{"chat":{"id":7,"type":"private","first_name":"Ali","last_name":"Can","username":"alican"},"text":"merhaba"}},
              {"update_id":2,"message":{"chat":{"id":-5,"type":"group","title":"Eski ekip"}}},
              {"update_id":3,"my_chat_member":{"chat":{"id":-9,"type":"supergroup","title":"Ekip"},"new_chat_member":{"status":"member"}}},
              {"update_id":4,"my_chat_member":{"chat":{"id":-5,"type":"group","title":"Eski ekip"},"new_chat_member":{"status":"left"}}},
              {"update_id":5,"channel_post":{"chat":{"id":-1,"type":"channel","title":"Kanal"}}},
              {"update_id":6,"message":{"chat":{"id":7,"type":"private","first_name":"Ali","last_name":"Can","username":"alican"}}}
            ]
            """).RootElement);
        Assert.Equal([new TelegramChat(7, "Ali Can (@alican)", false), new TelegramChat(-9, "Ekip", true)], chats);
    }

    [Fact]
    public void Mesaj_metni_tek_satir_ve_kisa()
    {
        Assert.Equal("🎉 Yeni işletme: Lal Güzellik · Güzellik merkezi · Pro istiyor", TelegramAlerts.SignupText("Lal\n Güzellik", "Güzellik merkezi", "Pro"));
        Assert.Equal("🎉 Yeni işletme: Lal", TelegramAlerts.SignupText("Lal", null, null));
        Assert.Equal(120, TelegramAlerts.Short(new string('a', 500)).Length);
    }

    [Fact]
    public void Dort_kez_yeniden_denenir_sonra_vazgecilir()
    {
        Assert.Equal([1, 5, 30, 120], Enumerable.Range(1, 4).Select(n => TelegramWorker.RetryAfter(n)!.Value.TotalMinutes));
        Assert.Null(TelegramWorker.RetryAfter(5));
    }
}
