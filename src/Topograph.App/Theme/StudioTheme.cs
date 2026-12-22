using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Topograph.Core;

namespace Topograph.App.Theme;

public enum StudioAppearanceTheme
{
    System,
    Light,
    Dark
}

public static class StudioAppearanceThemeExtensions
{
    public static StudioAppearanceTheme Next(this StudioAppearanceTheme theme) => theme switch
    {
        StudioAppearanceTheme.System => StudioAppearanceTheme.Light,
        StudioAppearanceTheme.Light => StudioAppearanceTheme.Dark,
        _ => StudioAppearanceTheme.System
    };

    public static string DisplayName(this StudioAppearanceTheme theme) => theme switch
    {
        StudioAppearanceTheme.System => "System",
        StudioAppearanceTheme.Light => "Light",
        StudioAppearanceTheme.Dark => "Dark",
        _ => "System"
    };

    public static string StatusBadgeLabel(this StudioAppearanceTheme theme) => theme switch
    {
        StudioAppearanceTheme.Light => "UI:LIGHT",
        StudioAppearanceTheme.Dark => "UI:DARK",
        _ => "UI:SYSTEM"
    };

    public static bool IsEffectivelyDark(this StudioAppearanceTheme theme) => theme switch
    {
        StudioAppearanceTheme.Dark => true,
        StudioAppearanceTheme.Light => false,
        _ => IsWindowsSystemDarkMode()
    };

    public static StudioAppearanceTheme? FromPersistedRawValue(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim() switch
        {
            "System" or "Native" => StudioAppearanceTheme.System,
            "Light" => StudioAppearanceTheme.Light,
            "Dark" or "Blueprint" => StudioAppearanceTheme.Dark,
            _ => null
        };
    }

    public static bool IsWindowsSystemDarkMode()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int appsUseLight)
            {
                return appsUseLight == 0;
            }
        }
        catch { }
        return false;
    }
}

public sealed record StudioThemePalette(
    bool IsDark,
    Color WindowBackground,
    Color ToolbarBackground,
    Color SidebarBackground,
    Color InspectorBackground,
    Color CardBackground,
    Color CardHeaderBackground,
    Color ControlBackground,
    Color StatusBarBackground,
    Color Hairline,
    Color Accent,
    Color AccentAmber,
    Color AccentNominal,
    Color AccentDanger,
    Color PrimaryText,
    Color SecondaryText,
    Color TertiaryText,
    Color EditorBackground,
    Color EditorForeground,
    Color EditorGutterBackground,
    Color EditorGutterText,
    Color EditorActiveGutterText,
    Color TokenDirective,
    Color TokenPreprocessor,
    Color TokenTypeKeyword,
    Color TokenKeyword,
    Color TokenSkinparam,
    Color TokenArrow,
    Color TokenString,
    Color TokenComment,
    Color TokenColorHex,
    Color EditorCaret)
{
    public static StudioThemePalette Dark { get; } = new(
        IsDark: true,
        WindowBackground: Color.FromRgb(11, 16, 24),
        ToolbarBackground: Color.FromRgb(11, 16, 24),
        SidebarBackground: Color.FromRgb(14, 20, 31),
        InspectorBackground: Color.FromRgb(14, 20, 31),
        CardBackground: Color.FromRgb(19, 27, 41),
        CardHeaderBackground: Color.FromRgb(22, 32, 50),
        ControlBackground: Color.FromRgb(21, 31, 48),
        StatusBarBackground: Color.FromRgb(8, 12, 19),
        Hairline: Color.FromRgb(31, 46, 70),
        Accent: Color.FromRgb(34, 211, 238),
        AccentAmber: Color.FromRgb(245, 158, 11),
        AccentNominal: Color.FromRgb(52, 211, 153),
        AccentDanger: Color.FromRgb(248, 113, 113),
        PrimaryText: Color.FromRgb(226, 232, 240),
        SecondaryText: Color.FromRgb(143, 163, 191),
        TertiaryText: Color.FromRgb(90, 110, 138),
        EditorBackground: Color.FromRgb(10, 15, 23),
        EditorForeground: Color.FromRgb(226, 232, 240),
        EditorGutterBackground: Color.FromRgb(7, 11, 17),
        EditorGutterText: Color.FromRgb(86, 107, 138),
        EditorActiveGutterText: Color.FromRgb(34, 211, 238),
        TokenDirective: Color.FromRgb(56, 189, 248),
        TokenPreprocessor: Color.FromRgb(167, 139, 250),
        TokenTypeKeyword: Color.FromRgb(34, 211, 238),
        TokenKeyword: Color.FromRgb(96, 165, 250),
        TokenSkinparam: Color.FromRgb(251, 191, 36),
        TokenArrow: Color.FromRgb(45, 212, 191),
        TokenString: Color.FromRgb(74, 222, 128),
        TokenComment: Color.FromRgb(91, 110, 138),
        TokenColorHex: Color.FromRgb(251, 113, 133),
        EditorCaret: Color.FromRgb(34, 211, 238));

    public static StudioThemePalette Light { get; } = new(
        IsDark: false,
        WindowBackground: Color.FromRgb(243, 244, 246),
        ToolbarBackground: Color.FromRgb(249, 250, 251),
        SidebarBackground: Color.FromRgb(244, 246, 249),
        InspectorBackground: Color.FromRgb(248, 250, 252),
        CardBackground: Color.FromRgb(255, 255, 255),
        CardHeaderBackground: Color.FromRgb(238, 241, 246),
        ControlBackground: Color.FromRgb(233, 238, 245),
        StatusBarBackground: Color.FromRgb(241, 244, 249),
        Hairline: Color.FromRgb(203, 213, 225),
        Accent: Color.FromRgb(0, 103, 192),
        AccentAmber: Color.FromRgb(217, 119, 6),
        AccentNominal: Color.FromRgb(22, 163, 74),
        AccentDanger: Color.FromRgb(220, 38, 38),
        PrimaryText: Color.FromRgb(15, 23, 42),
        SecondaryText: Color.FromRgb(71, 85, 105),
        TertiaryText: Color.FromRgb(130, 145, 166),
        EditorBackground: Color.FromRgb(255, 255, 255),
        EditorForeground: Color.FromRgb(30, 41, 59),
        EditorGutterBackground: Color.FromRgb(245, 247, 250),
        EditorGutterText: Color.FromRgb(148, 163, 184),
        EditorActiveGutterText: Color.FromRgb(2, 132, 199),
        TokenDirective: Color.FromRgb(194, 65, 12),
        TokenPreprocessor: Color.FromRgb(124, 58, 237),
        TokenTypeKeyword: Color.FromRgb(15, 118, 110),
        TokenKeyword: Color.FromRgb(29, 78, 216),
        TokenSkinparam: Color.FromRgb(180, 83, 9),
        TokenArrow: Color.FromRgb(4, 120, 87),
        TokenString: Color.FromRgb(21, 128, 61),
        TokenComment: Color.FromRgb(100, 116, 139),
        TokenColorHex: Color.FromRgb(190, 18, 60),
        EditorCaret: Color.FromRgb(0, 103, 192));

    public static StudioThemePalette For(StudioAppearanceTheme theme) =>
        theme.IsEffectivelyDark() ? Dark : Light;

    public Color TokenColorFor(PlantUmlTokenKind kind) => kind switch
    {
        PlantUmlTokenKind.Directive => TokenDirective,
        PlantUmlTokenKind.Preprocessor => TokenPreprocessor,
        PlantUmlTokenKind.TypeKeyword => TokenTypeKeyword,
        PlantUmlTokenKind.Keyword => TokenKeyword,
        PlantUmlTokenKind.Skinparam => TokenSkinparam,
        PlantUmlTokenKind.Arrow => TokenArrow,
        PlantUmlTokenKind.String => TokenString,
        PlantUmlTokenKind.Comment => TokenComment,
        PlantUmlTokenKind.ColorHex => TokenColorHex,
        _ => EditorForeground
    };

    public static void ApplyToResources(ResourceDictionary resources, StudioAppearanceTheme theme)
    {
        var p = For(theme);
        SetBrush(resources, "WindowBgBrush", p.WindowBackground);
        SetBrush(resources, "ToolbarBgBrush", p.ToolbarBackground);
        SetBrush(resources, "SidebarBgBrush", p.SidebarBackground);
        SetBrush(resources, "InspectorBgBrush", p.InspectorBackground);
        SetBrush(resources, "CardBgBrush", p.CardBackground);
        SetBrush(resources, "CardHeaderBgBrush", p.CardHeaderBackground);
        SetBrush(resources, "ControlBgBrush", p.ControlBackground);
        SetBrush(resources, "StatusBarBgBrush", p.StatusBarBackground);
        SetBrush(resources, "HairlineBrush", p.Hairline);
        SetBrush(resources, "AccentBrush", p.Accent);
        SetBrush(resources, "AccentTintBrush", Color.FromArgb(40, p.Accent.R, p.Accent.G, p.Accent.B));
        SetBrush(resources, "AccentAmberBrush", p.AccentAmber);
        SetBrush(resources, "AccentNominalBrush", p.AccentNominal);
        SetBrush(resources, "AccentDangerBrush", p.AccentDanger);
        SetBrush(resources, "PrimaryTextBrush", p.PrimaryText);
        SetBrush(resources, "SecondaryTextBrush", p.SecondaryText);
        SetBrush(resources, "TertiaryTextBrush", p.TertiaryText);
        SetBrush(resources, "EditorBgBrush", p.EditorBackground);
        SetBrush(resources, "EditorGutterBgBrush", p.EditorGutterBackground);
    }

    private static void SetBrush(ResourceDictionary resources, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }
}
