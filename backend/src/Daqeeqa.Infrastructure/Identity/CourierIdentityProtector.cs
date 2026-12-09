using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Daqeeqa.Infrastructure.Identity;

public static class CourierIdentityProtector
{
    // Separate deployment-managed AES key; no default key and no plaintext fallback.
    public static string? Protect(IConfiguration config,string identityNumber,Guid ownerId)
    {
        byte[] key;
        try { key=Convert.FromBase64String(config["Identity:DocumentEncryptionKey"]??""); }
        catch(FormatException){return null;}
        if(key.Length!=32){CryptographicOperations.ZeroMemory(key);return null;}
        var nonce=RandomNumberGenerator.GetBytes(12);
        var plaintext=Encoding.UTF8.GetBytes(identityNumber);
        try
        {
            var cipher=new byte[plaintext.Length];var tag=new byte[16];
            using var aes=new AesGcm(key,16);
            aes.Encrypt(nonce,plaintext,cipher,tag,ownerId.ToByteArray());
            return "v1."+Convert.ToBase64String(nonce.Concat(tag).Concat(cipher).ToArray());
        }
        finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(plaintext);}
    }
}
