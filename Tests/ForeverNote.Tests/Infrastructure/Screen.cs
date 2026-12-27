namespace ForeverNote.Tests.Infrastructure;

public enum Orientation
{
    Portrait,
    Landscape,
}

/// <summary>
/// The size of a screen in CSS pixels, and whether it is for fingers or for a mouse
/// </summary>
public sealed record Screen(int Width, int Height, bool IsTouch)
{
    public static readonly Screen Window = new(1300, 900, IsTouch: false);

    public Screen Turned() => this with { Width = Height, Height = Width };

    public Screen In(Orientation orientation) => Width > Height == (orientation == Orientation.Landscape) ? this : Turned();
}
