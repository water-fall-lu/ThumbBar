using System;
using System.Collections.Generic;
using System.Globalization;
using ThumbBar.Models;

namespace ThumbBar.Services;

/// <summary>
/// Lightweight bilingual localization service (Chinese & English, Auto follows Windows UI culture).
/// </summary>
public static class Loc
{
    private static LanguageMode _mode = LanguageMode.Auto;

    public static bool IsChinese { get; private set; } = DetectSystemChinese();
    public static event Action? LanguageChanged;

    public static void SetMode(LanguageMode mode)
    {
        _mode = mode;
        bool nextZh = mode switch
        {
            LanguageMode.Chinese => true,
            LanguageMode.English => false,
            _ => DetectSystemChinese()
        };
        if (nextZh != IsChinese)
        {
            IsChinese = nextZh;
            LanguageChanged?.Invoke();
        }
    }

    private static bool DetectSystemChinese()
    {
        try
        {
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    public static string T(string zh, string en) => IsChinese ? zh : en;
}
