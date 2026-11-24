using System.Globalization;
using System.Text;

namespace Lander.src.Common;

/// <summary>
/// Compares place names the way people write them: "Niš", "nis", " NIŠ " and "Nis" are the same city,
/// and so are "Đakovica" and "Djakovica".
/// </summary>
public static class CityNames
{
    /// <summary>Lower case, without diacritics or surrounding spaces; empty for no name.</summary>
    public static string Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var text = name.Trim().ToLowerInvariant().Replace("đ", "dj");
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                builder.Append(ch);
        }
        return string.Join(' ', builder.ToString().Normalize(NormalizationForm.FormC)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
