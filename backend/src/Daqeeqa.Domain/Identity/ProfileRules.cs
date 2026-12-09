using System.Net.Mail;
namespace Daqeeqa.Domain.Identity;

public static class ProfileRules
{
    public static bool TryNormalize(string? name,string? email,out string normalizedName,out string? normalizedEmail)
    {
        normalizedName = name?.Trim() ?? string.Empty;
        normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        return normalizedName.Length is > 0 and <= 160 && name is not null && !name.Any(char.IsControl)
            && (normalizedEmail is null || (normalizedEmail.Length <= 254 && email is not null && !email.Any(char.IsControl)
                && MailAddress.TryCreate(normalizedEmail,out var address) && address.Address == normalizedEmail));
    }

    public static string MaskPhone(string? phone)
        => YemenPhone.IsCanonical(phone) ? "+967*****" + phone![^4..] : "********";
}
