using Spiek.UI.Update;
using System.Drawing.Drawing2D;

// A rounded, gradient context menu that matches the cloud labels.
public class BubbleMenu : ContextMenuStrip
{
    private const int Corner = 10;

    public BubbleMenu()
    {
        ShowImageMargin = false;
        ShowCheckMargin = false;
        DropShadowEnabled = false; // the system shadow is square
        Font = new Font(Theme.Font.FontFamily, 22f, GraphicsUnit.Point); // menu-sized text
        ForeColor = Color.White;
        Padding = new Padding(4);
        Renderer = new BubbleRenderer();
    }

    public void AddAction(string text, Action action)
    {
        var item = new ToolStripMenuItem(text)
        {
            ForeColor = Color.White,
            Padding = new Padding(2)
        };

        item.Click += (_, _) => action();
        Items.Add(item);
    }

    // Clips the menu window to a rounded shape.
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);

        if (Width <= 0 || Height <= 0)
            return;

        using var path = RoundedPath(new RectangleF(0, 0, Width, Height), Corner);
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    private static GraphicsPath RoundedPath(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();

        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();

        return path;
    }

    private class BubbleRenderer : ToolStripProfessionalRenderer
    {
        // Same gradient as the cloud: lighter at the top.
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            var area = new Rectangle(Point.Empty, e.ToolStrip.Size);

            if (area.Width <= 0 || area.Height <= 0)
                return;

            using var brush = new LinearGradientBrush(
                area,
                ControlPaint.Light(e.ToolStrip.BackColor, 0.28f),
                e.ToolStrip.BackColor,
                LinearGradientMode.Vertical);

            e.Graphics.FillRectangle(brush, area);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // No border: the rounded region is the edge.
        }

        // A soft pill behind the hovered or keyboard-selected item.
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled)
                return;

            var area = new RectangleF(2, 1, e.Item.Width - 4, e.Item.Height - 2);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using var path = RoundedPath(area, area.Height / 2f);
            using var brush = new SolidBrush(Color.FromArgb(70, Color.White));

            e.Graphics.FillPath(brush, path);
        }
    }
}