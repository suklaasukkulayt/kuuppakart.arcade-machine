using System;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public static class KuuppaKartSeasons
{
    public const string Auto = "Auto";
    public const string Default = "Default";
    private readonly struct Season
    {
        public readonly string themeName;
        public readonly int firstDay;
        public readonly int lastDay;
        public Season(string themeName, int firstDay, int lastDay)
        {
            this.themeName = themeName;
            this.firstDay = firstDay;
            this.lastDay = lastDay;
        }
        public bool Contains(int monthDay) => firstDay <= lastDay ? monthDay >= firstDay && monthDay <= lastDay : monthDay >= firstDay || monthDay <= lastDay;
    }

    private static readonly Season[] Seasons =
    {
        new Season("Halloween", 1001, 1031),
        new Season("Xmas", 1201, 106)
    };

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern int KuuppaKartGetMonthDay();
#else
    private static int KuuppaKartGetMonthDay() => DateTime.Now.Month * 100 + DateTime.Now.Day;
#endif

    public static string[] ThemeNames => Array.ConvertAll(Seasons, season => season.themeName);
    public static bool IsAprilFools => KuuppaKartGetMonthDay() == 401;

    public static string GetCurrent() => GetForMonthDay(KuuppaKartGetMonthDay());

    public static string GetForMonthDay(int monthDay)
    {
        foreach (Season season in Seasons)
            if (season.Contains(monthDay))
                return season.themeName;
        return Default;
    }
}