namespace LiveStatus;

/// <summary>What this PC sent to the hub last, word for word.</summary>
public sealed class ReportWindow : Form
{
    public TextBox Whole { get; }

    public ReportWindow(Reports reports)
    {
        Text = "The last status report to your server";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ShowIcon = ShowInTaskbar = MinimizeBox = false;
        ClientSize = new(640, 520);
        Font = new Font("Segoe UI", 9.75f);
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Whole = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9.75f), AccessibleName = "The last report" };
        var newest = new Button { Text = "Show the newest", Dock = DockStyle.Bottom, Height = 34 };
        newest.Click += (_, _) => Fill(reports);
        Controls.AddRange([Whole, newest]);
        Fill(reports);
    }

    void Fill(Reports reports)
    {
        Whole.Text = (reports.Last is { } last ? $"Sent at {last.At.ToLocalTime():T}\r\n\r\n" : "") + reports.Whole().ReplaceLineEndings("\r\n");
        Whole.Select(0, 0);
    }
}
