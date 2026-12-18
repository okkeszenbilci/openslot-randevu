using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenSlot.Api.Push;

namespace OpenSlot.IntegrationTests;

/// <summary>Web Push şifrelemesi (RFC 8291) ve VAPID imzası (RFC 8292). Sunucu gerektirmez.</summary>
public class WebPushCryptoTests
{
    // RFC 8291, Ek A: ara değerlerle birlikte verilen örnek.
    private const string Plaintext = "V2hlbiBJIGdyb3cgdXAsIEkgd2FudCB0byBiZSBhIHdhdGVybWVsb24";
    private const string AsPrivate = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
    private const string AsPublic = "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string UaPublic = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Salt = "DGv6ra1nlYgDCS1FRnbzlw";
    private const string AuthSecret = "BTBZMqHH6r4Tts7J_aSIgg";
    private const string Header = "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string Ciphertext = "8pfeW0KbunFT06SuDKoJH9Ql87S1QUrdirN6GcG7sFz1y1sqLgVi1VhjVkHsUoEsbI_0LpXMuGvnzQ";

    [Fact]
    public void Rfc8291_ornek_verisiyle_birebir_ayni_govde()
    {
        using var asKey = WebPushCrypto.ImportP256(Base64Url.Decode(AsPrivate), Base64Url.Decode(AsPublic));
        var body = WebPushCrypto.Encrypt(Base64Url.Decode(Plaintext), Base64Url.Decode(UaPublic), Base64Url.Decode(AuthSecret),
            asKey, Base64Url.Decode(Salt));
        var expected = Base64Url.Decode(Header).Concat(Base64Url.Decode(Ciphertext)).ToArray();
        Assert.Equal(Convert.ToHexString(expected), Convert.ToHexString(body));
        Assert.Equal(86 + 41 + 1 + 16, body.Length); // başlık + düz metin + 0x02 + GCM etiketi
    }

    [Fact]
    public void Vapid_basligi_es256_ile_imzali_ve_dogru_iddialari_tasir()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(false);
        var publicKey = new byte[] { 4 }.Concat(p.Q.X!).Concat(p.Q.Y!).ToArray();
        var expires = DateTimeOffset.UtcNow.AddHours(12);

        var header = WebPushCrypto.VapidHeader("https://fcm.googleapis.com", "https://openslot.test", key, publicKey, expires);

        var parts = header["vapid ".Length..].Split(", ").ToDictionary(x => x[..x.IndexOf('=')], x => x[(x.IndexOf('=') + 1)..]);
        Assert.Equal(Base64Url.Encode(publicKey), parts["k"]);
        var jwt = parts["t"].Split('.');
        Assert.Equal(3, jwt.Length);
        using var verifier = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = p.Q });
        Assert.True(verifier.VerifyData(Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), Base64Url.Decode(jwt[2]), HashAlgorithmName.SHA256));
        var head = JsonDocument.Parse(Base64Url.Decode(jwt[0])).RootElement;
        Assert.Equal("ES256", head.GetProperty("alg").GetString());
        var claims = JsonDocument.Parse(Base64Url.Decode(jwt[1])).RootElement;
        Assert.Equal("https://fcm.googleapis.com", claims.GetProperty("aud").GetString());
        Assert.Equal("https://openslot.test", claims.GetProperty("sub").GetString());
        Assert.Equal(expires.ToUnixTimeSeconds(), claims.GetProperty("exp").GetInt64());
    }

    [Fact]
    public void Sifrelenen_govde_alici_anahtariyla_cozulur()
    {
        using var ua = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var asKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var auth = RandomNumberGenerator.GetBytes(16);
        var plain = Encoding.UTF8.GetBytes("{\"title\":\"Yeni randevu\",\"body\":\"Ayşe Kaya · Saç kesimi\"}");
        var body = WebPushCrypto.Encrypt(plain, WebPushCrypto.PublicKeyBytes(ua), auth, asKey, RandomNumberGenerator.GetBytes(16));
        Assert.Equal(plain, WebPushTestDecryptor.Decrypt(body, ua, auth));
    }
}

/// <summary>Test tarafı: tarayıcının yapacağı gibi aes128gcm gövdesini çözer (RFC 8291).</summary>
public static class WebPushTestDecryptor
{
    public static byte[] Decrypt(byte[] body, ECDiffieHellman ua, byte[] auth)
    {
        var salt = body[..16];
        var idLen = body[20];
        var asPublic = body[21..(21 + idLen)];
        var cipher = body[(21 + idLen)..];
        var uaPublic = WebPushCrypto.PublicKeyBytes(ua);
        using var peer = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = asPublic[1..33], Y = asPublic[33..65] }
        });
        var secret = ua.DeriveRawSecretAgreement(peer.PublicKey);
        var keyInfo = Encoding.ASCII.GetBytes("WebPush: info\0").Concat(uaPublic).Concat(asPublic).ToArray();
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, auth, keyInfo);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));
        var plain = new byte[cipher.Length - 16];
        using var gcm = new AesGcm(cek, 16);
        gcm.Decrypt(nonce, cipher[..^16], cipher[^16..], plain);
        var end = Array.LastIndexOf(plain, (byte)2);
        return plain[..end];
    }
}
