using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace BadWolfKeyGuard.Wpf.Services;

internal static class ThemeManager
{
    public static void Apply(bool dark)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var source = new Uri($"pack://application:,,,/BadWolfKeyGuard;component/Themes/{(dark ? "Dark" : "Light")}.xaml",
            UriKind.Absolute);
        var palette = new ResourceDictionary { Source = source };
        for (int i = 0; i < dictionaries.Count; i++)
        {
            string? name = dictionaries[i].Source?.OriginalString.Replace('\\', '/');
            if (name?.EndsWith("Themes/Light.xaml", StringComparison.OrdinalIgnoreCase) == true ||
                name?.EndsWith("Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase) == true)
            {
                dictionaries[i] = palette;
                return;
            }
        }
        dictionaries.Insert(0, palette);
    }

    public static void ApplyTitleBar(Window window, bool dark)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        int enabled = dark ? 1 : 0;
        // Current Windows 10/11 use attribute 20; older builds may use 19.
        if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
