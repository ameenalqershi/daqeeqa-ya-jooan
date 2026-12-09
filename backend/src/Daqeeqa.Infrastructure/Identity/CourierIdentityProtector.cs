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
    public static bool? Matches(IConfiguration config,string protectedNumber,string provided,Guid ownerId)
    {
        byte[] key;
        try { key=Convert.FromBase64String(config["Identity:DocumentEncryptionKey"]??""); }
        catch(FormatException){return null;}
        if(key.Length!=32){CryptographicOperations.ZeroMemory(key);return null;}
        byte[]? plain=null;byte[]? candidate=null;
        try
        {
            if(!protectedNumber.StartsWith("v1.",StringComparison.Ordinal))return null;
            var data=Convert.FromBase64String(protectedNumber[3..]);
            if(data.Length is <32 or >60)return null;
            plain=new byte[data.Length-28];
            using var aes=new AesGcm(key,16);
            aes.Decrypt(data.AsSpan(0,12),data.AsSpan(28),data.AsSpan(12,16),plain,ownerId.ToByteArray());
            candidate=Encoding.UTF8.GetBytes(provided);
            return CryptographicOperations.FixedTimeEquals(plain,candidate);
        }
        catch(FormatException){return null;}
        catch(CryptographicException){return null;}
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            if(plain is not null)CryptographicOperations.ZeroMemory(plain);
            if(candidate is not null)CryptographicOperations.ZeroMemory(candidate);
        }
    }
}
