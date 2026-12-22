using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Topograph.App.Theme;

public static class WindowsChromeHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyTitleBarTheme(Window window, StudioAppearanceTheme theme)
    {
        if (!OperatingSystem.IsWindows()) return;

        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        try
        {
            int darkMode = theme.IsEffectivelyDark() ? 1 : 0;
            _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref darkMode, sizeof(int));

            var p = StudioThemePalette.For(theme);
            // COLORREF is 0x00BBGGRR
            int captionColorRef = p.ToolbarBackground.R | (p.ToolbarBackground.G << 8) | (p.ToolbarBackground.B << 16);
            int borderColorRef = p.Hairline.R | (p.Hairline.G << 8) | (p.Hairline.B << 16);
            _ = DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionColorRef, sizeof(int));
            _ = DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref borderColorRef, sizeof(int));
        }
        catch
        {
            // Older Windows builds ignore Win11 caption attributes gracefully
        }
    }
}
