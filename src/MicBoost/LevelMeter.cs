using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MicBoost;

/// <summary>Custom-drawn stereo-style input level meter with gradient and peak hold.</summary>
internal sealed class LevelMeter : Control
{
    private float _level;
    private float _peak;
    private int _peakHold;

    public LevelMeter()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.DoubleBuffer, true);
        BackColor = Color.FromArgb(18, 23, 32);
    }

    public void SetLevel(float level)
    {
        _level = Math.Clamp(level, 0f, 1f);
        if (_level >= _peak)
        {
            _peak = _level;
            _peakHold = 28;
        }
        else if (--_peakHold <= 0)
        {
            _peak = Math.Max(_level, _peak - 0.015f);
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.HighQuality;
        int w = Width, h = Height;
        int barH = 18, y = (h - barH) / 2;

        // Track
        using (var track = new SolidBrush(Color.FromArgb(12, 16, 23)))
            g.FillRectangle(track, 0, y, w, barH);

        // Segments
        int segments = 40;
        int gap = 2;
        int segW = (w - gap * (segments - 1)) / segments;
        int lit = (int)(_level * segments);
        for (int i = 0; i < segments; i++)
        {
            int x = i * (segW + gap);
            Color color;
            if (i < lit)
            {
                float ratio = i / (float)segments;
                color = ratio < 0.6f ? Color.FromArgb(74, 222, 128)
                    : ratio < 0.85f ? Color.FromArgb(250, 204, 21)
                    : Color.FromArgb(248, 113, 113);
            }
            else color = Color.FromArgb(40, 48, 62);
            using var brush = new SolidBrush(color);
            g.FillRectangle(brush, x, y, segW, barH);
        }

        // Peak marker
        int peakX = (int)(_peak * w) - 1;
        if (peakX > 0)
        {
            using var pen = new Pen(Color.FromArgb(240, 245, 255), 2);
            g.DrawLine(pen, peakX, y - 2, peakX, y + barH + 2);
        }

        // Border
        using var border = new Pen(Color.FromArgb(55, 65, 81));
        g.DrawRectangle(border, 0, y, w - 1, barH - 1);
    }
}
