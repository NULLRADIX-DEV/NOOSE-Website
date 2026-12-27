using MudBlazor;

namespace NOOSE_Website.Theme;

/// <summary>MudBlazor palette from the design tokens, for the internal layout only.</summary>
public static class NullradixTheme
{
    private const string Void = "#0c0c0d";
    private const string Ghost = "#121214";
    private const string Surface = "#131315";
    private const string Line = "#242428";
    private const string Far = "#46464b";
    private const string Mid = "#84848b";
    private const string Near = "#fafafb";

    // 60 % near in void, mixed in oklab
    private const string Muted = "#909091";

    private const string Scrim = "rgba(12,12,13,0.78)";

    private static readonly string[] Display = ["Roboto Flex", "system-ui", "sans-serif"];
    private static readonly string[] Body = ["Inter", "system-ui", "sans-serif"];

    public static readonly MudTheme Theme = new()
    {
        PaletteDark = new PaletteDark
        {
            Black = Void,
            White = Near,

            // no status colours, only contrast
            Primary = Near,
            PrimaryContrastText = Void,
            PrimaryLighten = Near,
            Secondary = Near,
            SecondaryContrastText = Void,
            Tertiary = Near,
            TertiaryContrastText = Void,
            Info = Near,
            InfoContrastText = Void,
            Success = Near,
            SuccessContrastText = Void,
            Warning = Near,
            WarningContrastText = Void,
            Error = Near,
            ErrorContrastText = Void,
            Dark = Surface,
            DarkContrastText = Near,

            Background = Void,
            BackgroundGray = Ghost,
            Surface = Surface,

            AppbarBackground = Void,
            AppbarText = Near,
            DrawerBackground = Void,
            DrawerText = Muted,
            DrawerIcon = Mid,

            TextPrimary = Near,
            TextSecondary = Muted,
            TextDisabled = Mid,

            ActionDefault = Muted,
            ActionDisabled = Far,
            ActionDisabledBackground = Line,
            Divider = Line,
            DividerLight = Line,
            LinesDefault = Line,
            LinesInputs = Far,
            TableLines = Line,
            TableStriped = Ghost,
            TableHover = Ghost,
            Skeleton = Line,

            GrayDefault = Mid,
            GrayLight = Muted,
            GrayLighter = Line,
            GrayDark = Far,
            GrayDarker = Surface,
            OverlayDark = Scrim,
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Body },
            H1 = new H1Typography { FontFamily = Display },
            H2 = new H2Typography { FontFamily = Display },
            H3 = new H3Typography { FontFamily = Display },
            H4 = new H4Typography { FontFamily = Display },
            H5 = new H5Typography { FontFamily = Display },
            H6 = new H6Typography { FontFamily = Display },
            Button = new ButtonTypography { FontFamily = Body, TextTransform = "none", LetterSpacing = "normal" },
            Overline = new OverlineTypography { TextTransform = "none", LetterSpacing = "normal", FontSize = ".8125rem", LineHeight = "1.75" },
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "6px",
        },
    };
}
