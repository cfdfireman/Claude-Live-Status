namespace LiveStatus;

/// <summary>Says what a click does, where the pointer rests on a line of the list. Shown anew only when it comes to another line.</summary>
public sealed class Hint(Control on) : IDisposable
{
    readonly ToolTip _tip = new() { InitialDelay = 500, ReshowDelay = 200, AutoPopDelay = 10_000, ShowAlways = true };
    public string Says { get; private set; } = "";
    public void Of(string key) => Say(Painter.HintOf(key));
    public void Say(string says)
    {
        if (says == Says) return;
        Says = says;
        _tip.SetToolTip(on, says);
    }
    public void Dispose() => _tip.Dispose();
}
