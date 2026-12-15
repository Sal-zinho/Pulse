using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulso;

internal static class L
{
    static readonly Regex Fields = new(@"\{([0-9]+)\}");
    static readonly Dictionary<string, string> English = new(StringComparer.Ordinal);
    static readonly List<(Regex Pattern, string Translation)> Formats = [];
    public static string Language { get; private set; } = "pt-BR";

    static L()
    {
        using var stream = typeof(L).Assembly.GetManifestResourceStream("Pulse.English.tsv")!;
        using var lines = new StreamReader(stream);
        while (lines.ReadLine() is { } line)
        {
            var fields = line.Split('\t', 2);
            if (fields.Length != 2) continue;
            var (source, translation) = (fields[0], fields[1]);
            if (!Fields.IsMatch(source))
            {
                English.Add(source, translation);
                continue;
            }
            string pattern = Regex.Replace(Regex.Escape(source), @"\\\{([0-9]+)}", @"(?<g$1>.+?)");
            Formats.Add((new Regex("^" + pattern + "$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(35)), translation));
        }
    }

    public static void Select(string language)
    {
        Language = language is "pt-BR" or "en-US" ? language
            : CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "pt" ? "pt-BR" : "en-US";
        CultureInfo culture = CultureInfo.GetCultureInfo(Language);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;
    }

    public static string T(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        string display = Language == "en-US" ? Translate(value) : value;
        return display.Contains(@":\", StringComparison.Ordinal) ? display : display.Replace("Pulso", "Pulse", StringComparison.Ordinal);
    }

    static string Translate(string value)
    {
        if (English.TryGetValue(value, out var hit)) return hit;
        if (value.Contains('\n'))
            return string.Join("\n", value.Split('\n').Select(line => Translate(line.TrimEnd('\r'))));
        if (value.Length > 1100) return value;
        foreach (var (pattern, translation) in Formats)
        {
            var match = pattern.Match(value);
            if (match.Success)
                return Fields.Replace(translation, token =>
                {
                    string field = match.Groups["g" + token.Groups[1].Value].Value;
                    return English.GetValueOrDefault(field, field);
                });
        }
        return value;
    }
}

public sealed class StatusText : TextBlock
{
    public new string Text { get => base.Text; set => base.Text = L.T(value); }
}

internal static class Theme
{
    static readonly (string Key, string Dark, string Light)[] Palette =
    [
        ("Paper", "#101915", "#F4F7F1"), ("Ink", "#EDF3EB", "#17271D"),
        ("Muted", "#B0C4B7", "#4A6554"), ("Green", "#C0EC90", "#2A6745"),
        ("OnAccent", "#14231C", "#FFFFFF"), ("Border", "#35493E", "#CBD9CC"),
        ("Surface", "#192820", "#FFFFFF"), ("Input", "#15251D", "#F0F5EE"),
        ("Sidebar", "#14231C", "#EAF2E9"), ("Header", "#17261E", "#F9FCF8"),
        ("Tint", "#21392C", "#E1F0E2"), ("SwitchTrack", "#46594D", "#5E7868"),
        ("SwitchThumb", "#E9F3EB", "#FFFFFF"), ("Hover", "#263B2E", "#D8E8DC"),
        ("Selection", "#365947", "#CDE5D3"), ("Amber", "#FFD09C", "#8C421A"),
        ("Rose", "#FFC2BD", "#A1282B"), ("Teal", "#A2E1CE", "#155F50"),
        ("LogoFrame", "#1C3A30", "#D7E6D9")
    ];

    public static Brush Get(string key) => (Brush)Application.Current.FindResource(key);

    public static void Apply(bool light)
    {
        var resources = new ResourceDictionary();
        foreach (var (key, dark, bright) in Palette)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(light ? bright : dark));
            brush.Freeze();
            resources[key] = brush;
        }
        var merged = Application.Current.Resources.MergedDictionaries;
        if (merged.Count == 0) merged.Add(resources);
        else merged[0] = resources;
    }
}
