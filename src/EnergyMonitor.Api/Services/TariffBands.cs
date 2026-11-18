namespace EnergyMonitor.Api.Services;

/// <summary>Italian ARERA time bands F1/F2/F3 (local time).</summary>
public static class TariffBands
{
    public static string For(DateTime local)
    {
        if (local.DayOfWeek == DayOfWeek.Sunday || IsHoliday(local.Date)) return "F3";
        var h = local.Hour;
        if (local.DayOfWeek == DayOfWeek.Saturday) return h is >= 7 and < 23 ? "F2" : "F3";
        if (h is >= 8 and < 19) return "F1";
        if (h == 7 || h is >= 19 and < 23) return "F2";
        return "F3";
    }

    public static bool IsHoliday(DateTime d)
    {
        (int m, int day)[] fixedDays = [(1, 1), (1, 6), (4, 25), (5, 1), (6, 2), (8, 15), (11, 1), (12, 8), (12, 25), (12, 26)];
        if (fixedDays.Contains((d.Month, d.Day))) return true;
        return d == Easter(d.Year).AddDays(1); // Pasquetta
    }

    public static DateTime Easter(int y)
    {
        int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451, month = (h + l - 7 * m + 114) / 31, day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateTime(y, month, day);
    }
}
