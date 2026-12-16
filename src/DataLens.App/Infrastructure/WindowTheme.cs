using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DataLens.App.Infrastructure;

public static class WindowTheme
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void Apply(Window window)
    {
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;

            var useDark = ThemeManager.IsDark ? 1 : 0;
            var result = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode,
                ref useDark, sizeof(int));
            if (result != 0)
                DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1,
                    ref useDark, sizeof(int));
        }
        catch
        {
            // на старых версиях Windows оставим обычный заголовок
        }
    }
}