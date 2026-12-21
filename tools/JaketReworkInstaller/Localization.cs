using System;
using System.Globalization;

namespace JaketReworkInstaller;

internal static class Loc
{
    public static bool IsRu { get; set; } = DetectRussian();

    private static bool DetectRussian()
    {
        var lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return lang == "ru" || lang == "uk" || lang == "be";
    }

    public static string T(string ru, string en) => IsRu ? ru : en;
}
