namespace MessageFlow.App.ViewModels;

/// <summary>
/// S / M / L / XL: the base size of projected text (see ProjectionSizeRule). FontSize and
/// LineHeight are the sizes on a 1080-line screen, kept for the operator display.
/// </summary>
public sealed record ProjectionFontSizeOption(string Label, double FontSize, double LineHeight)
{
    public string Key { get; init; } = "M";

    public double Factor { get; init; } = 1.0;

    public override string ToString()
    {
        return Label;
    }
}
