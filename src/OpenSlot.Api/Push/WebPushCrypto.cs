using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenSlot.Api.Push;

/// <summary>base64url (RFC 4648 §5), dolgusuz.</summary>
public static class Base64Url
{
    public static string Encode(ReadOnlySpan<byte> data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Decode(string value)
    {
        var s = value.Trim().Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}

/// <summary>
/// Web Push mesaj şifrelemesi (RFC 8291, "aes128gcm" içerik kodlaması, RFC 8188) ve VAPID kimliği (RFC 8292).
/// Dış paket yok: .NET'in ECDH (P-256), HKDF-SHA256, AES-128-GCM ve ECDSA (ES256) uygulamaları kullanılır.
/// </summary>
public static class WebPushCrypto
{
    private static readonly byte[] KeyInfoPrefix = Encoding.ASCII.GetBytes("WebPush: info\0");
    private static readonly byte[] CekInfo = Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0");
    private static readonly byte[] NonceInfo = Encoding.ASCII.GetBytes("Content-Encoding: nonce\0");

    /// <summary>P-256 genel anahtarı, sıkıştırılmamış nokta (0x04 ‖ X ‖ Y, 65 bayt).</summary>
    public static byte[] PublicKeyBytes(ECAlgorithm key)
    {
        var q = key.ExportParameters(false).Q;
        return [0x04, .. q.X!, .. q.Y!];
    }

    /// <summary>Özel (32 bayt) ve genel (65 bayt) anahtardan ECDH anahtarı.</summary>
    public static ECDiffieHellman ImportP256(byte[] privateKey, byte[] publicKey) =>
        ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = privateKey,
            Q = new ECPoint { X = publicKey[1..33], Y = publicKey[33..65] }
        });

    /// <summary>
    /// Tek kayıtlı aes128gcm gövdesi: başlık (salt ‖ kayıt boyutu ‖ anahtar uzunluğu ‖ uygulama sunucusu genel anahtarı)
    /// ve şifreli metin (düz metin ‖ 0x02 sınırlayıcı, AES-GCM, 16 bayt etiket).
    /// </summary>
    /// <param name="asKey">Mesaja özgü (geçici) uygulama sunucusu anahtarı. Testte RFC örneği verilir.</param>
    public static byte[] Encrypt(byte[] plaintext, byte[] uaPublic, byte[] authSecret, ECDiffieHellman asKey, byte[] salt, int recordSize = 4096)
    {
        if (uaPublic.Length != 65 || uaPublic[0] != 0x04) throw new ArgumentException("Alıcının genel anahtarı 65 bayt olmalı.", nameof(uaPublic));
        if (salt.Length != 16) throw new ArgumentException("Salt 16 bayt olmalı.", nameof(salt));
        if (plaintext.Length + 1 + 16 > recordSize - 86) throw new ArgumentException("Bildirim içeriği çok uzun.", nameof(plaintext));

        var asPublic = PublicKeyBytes(asKey);
        using var peer = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = uaPublic[1..33], Y = uaPublic[33..65] }
        });
        var ecdhSecret = asKey.DeriveRawSecretAgreement(peer.PublicKey);

        // IKM = HKDF(salt = auth_secret, ikm = ecdh_secret, info = "WebPush: info" ‖ 0 ‖ ua_public ‖ as_public, 32)
        var keyInfo = new byte[KeyInfoPrefix.Length + 130];
        KeyInfoPrefix.CopyTo(keyInfo, 0);
        uaPublic.CopyTo(keyInfo, KeyInfoPrefix.Length);
        asPublic.CopyTo(keyInfo, KeyInfoPrefix.Length + 65);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdhSecret, 32, authSecret, keyInfo);

        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, CekInfo);
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, NonceInfo);

        var padded = new byte[plaintext.Length + 1];
        plaintext.CopyTo(padded, 0);
        padded[^1] = 0x02; // son kayıt sınırlayıcısı, dolgu yok

        var body = new byte[86 + padded.Length + 16];
        salt.CopyTo(body, 0);
        body[16] = (byte)(recordSize >> 24);
        body[17] = (byte)(recordSize >> 16);
        body[18] = (byte)(recordSize >> 8);
        body[19] = (byte)recordSize;
        body[20] = 65;
        asPublic.CopyTo(body, 21);
        using var gcm = new AesGcm(cek, 16);
        gcm.Encrypt(nonce, padded, body.AsSpan(86, padded.Length), body.AsSpan(86 + padded.Length, 16));
        return body;
    }

    /// <summary>Yeni geçici anahtar ve rastgele salt ile şifreler.</summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] uaPublic, byte[] authSecret)
    {
        using var asKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(plaintext, uaPublic, authSecret, asKey, RandomNumberGenerator.GetBytes(16));
    }

    /// <summary>
    /// RFC 8292 "Authorization" başlığı: <c>vapid t=&lt;JWT ES256&gt;, k=&lt;genel anahtar&gt;</c>.
    /// aud: push servisinin kökeni; exp: en fazla 24 saat sonrası; sub: iletişim adresi (https:// ya da mailto:).
    /// </summary>
    public static string VapidHeader(string audience, string subject, ECDsa key, byte[] publicKey, DateTimeOffset expires)
    {
        var head = Base64Url.Encode(JsonSerializer.SerializeToUtf8Bytes(new { typ = "JWT", alg = "ES256" }));
        var claims = Base64Url.Encode(JsonSerializer.SerializeToUtf8Bytes(new { aud = audience, exp = expires.ToUnixTimeSeconds(), sub = subject }));
        var signingInput = $"{head}.{claims}";
        // ECDsa.SignData varsayılanı IEEE P1363 (r ‖ s): JWT'nin beklediği biçim.
        var signature = key.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256);
        return $"vapid t={signingInput}.{Base64Url.Encode(signature)}, k={Base64Url.Encode(publicKey)}";
    }
}
