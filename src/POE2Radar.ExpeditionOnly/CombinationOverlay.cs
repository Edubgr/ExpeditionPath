using POE2Radar.Core.Game;
using System.Drawing.Drawing2D;

namespace POE2Radar.ExpeditionOnly;

/// <summary>Click-through recommendation for the open combinations panel, independent of the map.</summary>
internal sealed class CombinationOverlay : Form
{
    RectangleF row;
    string message = "";
    bool complete;
    float panelBottom;
    bool corrupt;
    bool highlight=true;

    public CombinationOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Fuchsia;
        TransparencyKey = Color.Fuchsia;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x20 | 0x08000000; return cp; }
    }

    public void SetChoice(Poe2Runeforge.RuneReward reward, float bottom, string text, bool allPriced, bool suggestCorruption = false,bool highlightRow=true)
    {
        var nextRow = new RectangleF(reward.X, reward.Y, reward.W, reward.H);
        if (row == nextRow && panelBottom == bottom && message == text && complete == allPriced && corrupt == suggestCorruption && highlight==highlightRow) return;
        row = nextRow;
        message = text;
        complete = allPriced;
        panelBottom = bottom;
        corrupt = suggestCorruption;
        highlight=highlightRow;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var color = corrupt ? Color.OrangeRed : complete ? Color.LightGreen : Color.Gold;
        using var pen = new Pen(color, 3);
        using var ink = new SolidBrush(color);
        using var backing = new SolidBrush(Color.FromArgb(25, 28, 25));
        using var font = new Font("Segoe UI", 11, FontStyle.Bold);
        if(highlight)g.DrawRectangle(pen, row.X, row.Y, row.Width, row.Height);
        float width = Math.Max(1, Math.Min(540, ClientSize.Width - 16));
        var size = g.MeasureString(message, font, new SizeF(width - 16, 300));
        float height = size.Height + 12;
        float x = Math.Clamp(row.X, 8, Math.Max(8, ClientSize.Width - width - 8));
        float y = panelBottom + 8;
        if (y + height > ClientSize.Height - 8) y = Math.Max(8, row.Y - height - 8);
        g.FillRectangle(backing, x, y, width, height);
        g.DrawString(message, font, ink, new RectangleF(x + 8, y + 6, width - 16, height - 12));
    }
}
