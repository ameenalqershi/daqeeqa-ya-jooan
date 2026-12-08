namespace Daqeeqa.Domain.Identity;

public static class YemenPhone
{
    // Mobile input accepts local nine-digit or explicit Yemen international forms.
    public static bool TryNormalize(string? input, out string phone)
    {
        phone = string.Empty;
        if (input is null || input.Length > 40) return false;
        var value = string.Concat(input.Trim().Where(c => c is not (' ' or '-')));
        value = string.Concat(value.Select(c => c switch
        {
            >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
            >= '\u06F0' and <= '\u06F9' => (char)('0' + c - '\u06F0'),
            _ => c
        }));
        if (value.StartsWith("00967", StringComparison.Ordinal)) value = "+" + value[2..];
        if (value.Length == 9) value = "+967" + value;
        if (!IsCanonical(value)) return false;
        phone = value;
        return true;
    }

    public static bool IsCanonical(string? value) => value is { Length: 13 }
        && value.StartsWith("+9677", StringComparison.Ordinal)
        && value[4..].All(char.IsAsciiDigit);
}
