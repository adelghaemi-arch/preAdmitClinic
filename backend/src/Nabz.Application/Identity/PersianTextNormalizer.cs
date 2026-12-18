/*
 File: backend/src/Nabz.Application/Identity/PersianTextNormalizer.cs
 Description: نرمال کانونیکال ارقام فارسی/عربی و حروف ي/ك برای کلید مپینگ و تطبیق HIS
 Parent Dependencies: DigitNormalizer
 */

using System.Text;

namespace Nabz.Application.Identity;

/// <summary>
/// قبل از هر کلید HisExternalValueMap یا مقایسهٔ متنی HIS باید اعمال شود
/// تا اسکریپت فارسی/عربی دو ردیف مپ یا false-unmatched نسازد.
/// </summary>
public static class PersianTextNormalizer
{
    /// <summary>ارقام → ASCII؛ ي→ی؛ ك→ک؛ حذف ZWNJ/LRM/RLM و فضای اضافه؛ trim.</summary>
    public static string NormalizeForHisMapKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var ascii = DigitNormalizer.ToAsciiDigits(raw.Trim());
        return CollapseInvisible(NormalizePersianLetters(ascii));
    }

    public static string NormalizePersianLetters(string? input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            // ي عربی → ی؛ ك عربی → ک
            if (ch == '\u064A') sb.Append('\u06CC');
            else if (ch == '\u0643') sb.Append('\u06A9');
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    /// <summary>حذف نیم‌فاصله و علامت جهت — هم‌تراز مقایسهٔ متنی reality-map §۷.</summary>
    public static string CollapseInvisible(string? input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch is '\u200c' or '\u200f' or '\u200e' or '\t') continue;
            if (ch == ' ')
            {
                if (sb.Length == 0 || sb[^1] == ' ') continue;
                sb.Append(' ');
                continue;
            }
            sb.Append(ch);
        }
        return sb.ToString().Trim();
    }
}
