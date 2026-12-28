using System.Drawing.Drawing2D;
using BatTray.Core;

namespace BatTray.Windows;

/// <summary>The small outline icons of device types, shared by the taskbar widget and the settings panel.</summary>
internal static class DeviceGlyphs
{
    /// <summary>Each icon gets a slot as wide as the icon itself (plus a pixel of margin), so the space between any
    /// icon and its number is the same, whatever the icon.</summary>
    public static float SlotWidth(DeviceGlyph glyph, float s) =>
        MathF.Round((glyph is DeviceGlyph.Keyboard or DeviceGlyph.Gamepad ? 18 : 13) * s);

    /// <summary>Draws the icon centred in a slot <paramref name="width"/> pixels wide and <paramref name="h"/> high.</summary>
    public static void Draw(Graphics g, DeviceGlyph glyph, float s, int h, Color color, float width)
    {
        using var pen = new Pen(color, Math.Max(1f, 1.3f * s)) { LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(color);
        float cx = width / 2f, top = (h - 16 * s) / 2f;

        switch (glyph)
        {
            case DeviceGlyph.Mouse:
            {
                var body = new RectangleF(cx - 5.5f * s, top, 11 * s, 16 * s);
                using var path = RoundedRect(body, 5 * s);
                g.DrawPath(pen, path);
                g.DrawLine(pen, cx, body.Top, cx, body.Top + 6 * s);                       // button split
                g.DrawLine(pen, body.Left, body.Top + 6 * s, body.Right, body.Top + 6 * s);
                break;
            }
            case DeviceGlyph.Keyboard:
            {
                var body = new RectangleF(cx - 8 * s, top + 3.5f * s, 16 * s, 9 * s);
                using var path = RoundedRect(body, 1.5f * s);
                g.DrawPath(pen, path);
                g.DrawLine(pen, cx - 5 * s, body.Top + 3 * s, cx + 5 * s, body.Top + 3 * s);
                g.DrawLine(pen, cx - 4 * s, body.Top + 6 * s, cx + 4 * s, body.Top + 6 * s);
                break;
            }
            case DeviceGlyph.Headset:
            {
                g.DrawArc(pen, cx - 5.5f * s, top + 0.5f * s, 11 * s, 12 * s, 180, 180);   // headband
                g.FillRectangle(fill, cx - 6.5f * s, top + 6.5f * s, 3 * s, 7 * s);
                g.FillRectangle(fill, cx + 3.5f * s, top + 6.5f * s, 3 * s, 7 * s);
                break;
            }
            case DeviceGlyph.Gamepad:
            {
                var body = new RectangleF(cx - 8 * s, top + 3.5f * s, 16 * s, 9.5f * s);
                using var path = RoundedRect(body, 4.5f * s);
                g.DrawPath(pen, path);
                float padX = cx - 3.5f * s, padY = top + 8.25f * s;
                g.DrawLine(pen, padX - 2 * s, padY, padX + 2 * s, padY);                    // d-pad
                g.DrawLine(pen, padX, padY - 2 * s, padX, padY + 2 * s);
                g.FillEllipse(fill, cx + 1.8f * s, top + 8.2f * s, 2 * s, 2 * s);           // buttons
                g.FillEllipse(fill, cx + 4.2f * s, top + 6 * s, 2 * s, 2 * s);
                break;
            }
            case DeviceGlyph.Speaker:
            {
                g.DrawPolygon(pen, new[]
                {
                    new PointF(cx - 6 * s, top + 5.5f * s), new PointF(cx - 3 * s, top + 5.5f * s),
                    new PointF(cx + 1 * s, top + 2 * s), new PointF(cx + 1 * s, top + 14 * s),
                    new PointF(cx - 3 * s, top + 10.5f * s), new PointF(cx - 6 * s, top + 10.5f * s),
                });
                g.DrawArc(pen, cx - 1 * s, top + 4 * s, 7 * s, 8 * s, -60, 120);            // sound
                break;
            }
            case DeviceGlyph.Question:
            {
                g.DrawArc(pen, cx - 4 * s, top + 1 * s, 8 * s, 7.5f * s, 180, 270);
                g.DrawLine(pen, cx, top + 8.5f * s, cx, top + 11 * s);
                g.FillEllipse(fill, cx - 1.2f * s, top + 13 * s, 2.4f * s, 2.4f * s);
                break;
            }
        }
    }

    /// <summary>The icon as a picture for a button or menu item; a dash stands for "no icon".</summary>
    public static Bitmap Picture(DeviceGlyph? glyph, float s, Color color)
    {
        var bmp = new Bitmap((int)MathF.Round(18 * s), (int)MathF.Round(18 * s));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (glyph is { } drawn) Draw(g, drawn, s, bmp.Height, color, bmp.Width);
        else
        {
            using var pen = new Pen(color, Math.Max(1f, 1.3f * s));
            g.DrawLine(pen, 5 * s, bmp.Height / 2f, 13 * s, bmp.Height / 2f);
        }
        return bmp;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
