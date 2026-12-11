using System.Text.RegularExpressions;

namespace HamyarGhasst.Domain.Common;

public static partial class IranianIdentifiersValidator
{
    [GeneratedRegex(@"^\d{10}$")]
    private static partial Regex TenDigitsRegex();

    [GeneratedRegex(@"^\d{11}$")]
    private static partial Regex ElevenDigitsRegex();

    [GeneratedRegex(@"^09\d{9}$")]
    private static partial Regex MobileRegex();

    /// <summary>
    /// Validates an Iranian 10-digit National Code (کد ملی) using the official checksum.
    /// </summary>
    public static bool IsValidNationalCode(string? nationalCode)
    {
        if (string.IsNullOrWhiteSpace(nationalCode))
            return false;

        var trimmed = nationalCode.Trim();
        if (!TenDigitsRegex().IsMatch(trimmed))
            return false;

        // Reject all-identical digits such as 0000000000 or 1111111111
        if (trimmed.Distinct().Count() == 1)
            return false;

        var checkDigit = trimmed[9] - '0';
        var sum = 0;
        for (var i = 0; i < 9; i++)
        {
            sum += (trimmed[i] - '0') * (10 - i);
        }

        var remainder = sum % 11;
        return remainder < 2 ? checkDigit == remainder : checkDigit == 11 - remainder;
    }

    /// <summary>
    /// Normalizes (+98/98/0098/09...) and validates an Iranian mobile number to 09XXXXXXXXX format.
    /// </summary>
    public static bool TryNormalizeMobileNumber(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var cleaned = input.Trim()
            .Replace(" ", string.Empty)
            .Replace("-", string.Empty);

        if (cleaned.StartsWith("+98", StringComparison.Ordinal))
            cleaned = "0" + cleaned[3..];
        else if (cleaned.StartsWith("0098", StringComparison.Ordinal))
            cleaned = "0" + cleaned[4..];
        else if (cleaned.StartsWith("98", StringComparison.Ordinal) && cleaned.Length == 12)
            cleaned = "0" + cleaned[2..];
        else if (cleaned.StartsWith("9", StringComparison.Ordinal) && cleaned.Length == 10)
            cleaned = "0" + cleaned;

        if (!MobileRegex().IsMatch(cleaned))
            return false;

        normalized = cleaned;
        return true;
    }

    /// <summary>
    /// Validates an Iranian 11-digit Legal Entity National ID (شناسه ملی شرکت).
    /// </summary>
    public static bool IsValidCompanyNationalId(string? companyNationalId)
    {
        if (string.IsNullOrWhiteSpace(companyNationalId))
            return false;

        var trimmed = companyNationalId.Trim();
        if (!ElevenDigitsRegex().IsMatch(trimmed))
            return false;

        if (trimmed.Distinct().Count() == 1)
            return false;

        int[] weights = [29, 27, 23, 19, 17, 29, 27, 23, 19, 17];
        var controlOffset = (trimmed[9] - '0') + 2;
        var sum = 0;

        for (var i = 0; i < 10; i++)
        {
            sum += ((trimmed[i] - '0') + controlOffset) * weights[i];
        }

        var remainder = sum % 11;
        if (remainder == 10)
            remainder = 0;

        return remainder == (trimmed[10] - '0');
    }

    public static bool IsValidIban(string? iban)
    {
        if (string.IsNullOrWhiteSpace(iban))
            return false;

        var normalized = iban.Trim().Replace(" ", string.Empty).ToUpperInvariant();
        return normalized.Length == 26
            && normalized.StartsWith("IR", StringComparison.Ordinal)
            && normalized[2..].All(char.IsDigit);
    }
}
