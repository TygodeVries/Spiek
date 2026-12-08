using Spiek.UI.Update;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

public class RoundedLabel : Label
{
    private const float Edge = 2f;         // room around the cloud
    private const float Drift = 0.035f;    // movement, as a fraction of the cloud size

    // Four bubbles around the center: offset X, offset Y and radius (fractions of the cloud size).
    private static readonly (float X, float Y, float R)[] Bubbles =
    {
        (-0.17f, 0.03f, 0.29f), // left
        (0.00f, -0.14f, 0.31f), // top
        (0.17f, 0.02f, 0.29f),  // right
        (0.00f, 0.14f, 0.30f)   // bottom
    };

    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer timer =
        new System.Windows.Forms.Timer { Interval = 33 }; // about 30 frames per second

    private Color chipColor = Color.FromArgb(75, 105, 155);

    public Color ChipColor
    {
        get => chipColor;
        set { chipColor = value; Invalidate(); }
    }

    public RoundedLabel()
    {
        BackColor = Color.Transparent;
        ForeColor = Color.White;
        Font = Theme.Font;
        BorderStyle = BorderStyle.None;
        TextAlign = ContentAlignment.MiddleCenter;

        AutoSize = false; // the text shrinks to fit the cloud
        DoubleBuffered = true;
        ResizeRedraw = true;
        MinimumSize = new Size(64, 64);
        Size = new Size(80, 80);

        timer.Tick += (_, _) =>
        {
            if (Visible)
                Invalidate();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        if (!DesignMode) // keep the Designer still
            timer.Start();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        timer.Stop();
        base.OnHandleDestroyed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            menu?.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // A TransparencyKey window can't show partly transparent pixels: smoothed
        // edges blend with the key color and leave a fringe. Use hard edges there.
        Form form = FindForm();
        bool colorKeyed = form != null && !form.TransparencyKey.IsEmpty;

        e.Graphics.SmoothingMode = colorKeyed ? SmoothingMode.None : SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        e.Graphics.TextRenderingHint = colorKeyed
            ? TextRenderingHint.SingleBitPerPixelGridFit
            : TextRenderingHint.AntiAliasGridFit;

        var area = new RectangleF(Edge, Edge, Width - (Edge * 2), Height - (Edge * 2));

        if (area.Width <= 0 || area.Height <= 0)
            return;

        // A centered square, so the cloud stays even even if the label isn't square.
        float side = Math.Min(area.Width, area.Height);
        var square = new RectangleF(
            area.X + ((area.Width - side) / 2f),
            area.Y + ((area.Height - side) / 2f),
            side,
            side);

        // One gradient over the whole shape, so the circles blend together.
        using (var cloud = CreateCloudPath(square))
        using (var gradient = new LinearGradientBrush(
            RectangleF.Inflate(square, 1, 1),
            ControlPaint.Light(ChipColor, 0.28f),
            ChipColor,
            LinearGradientMode.Vertical))
        {
            e.Graphics.FillPath(gradient, cloud);
        }

        DrawText(e.Graphics, square);
    }

    // Draws the text in the middle of the cloud, wrapping and shrinking it to fit.
    private void DrawText(Graphics g, RectangleF square)
    {
        var bounds = RectangleF.Inflate(
            square, -square.Width * 0.14f, -square.Height * 0.24f);

        if (string.IsNullOrWhiteSpace(Text) || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        using (var textBrush = new SolidBrush(ForeColor))
        using (var format = new StringFormat(StringFormatFlags.NoClip)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        })
        using (var font = CreateFittingFont(g, bounds.Size, format))
        {
            g.DrawString(Text, font, textBrush, bounds, format);
        }
    }

    // The theme font, made smaller until the text fits without splitting words.
    private Font CreateFittingFont(Graphics g, SizeF space, StringFormat format)
    {
        string[] words = Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

        for (float scale = 1f; ; scale *= 0.92f)
        {
            var font = new Font(Theme.Font.FontFamily, Theme.Font.Size * scale,
                Theme.Font.Style, Theme.Font.Unit);

            bool wordsFit = words.All(word => g.MeasureString(word, font).Width <= space.Width);
            float height = g.MeasureString(Text, font, (int)space.Width, format).Height;

            // Stop at 20% of the original size, so the loop always ends.
            if ((wordsFit && height <= space.Height) || scale < 0.2f)
                return font;

            font.Dispose();
        }
    }

    // Overlapping circles, each offset from the center, that drift gently.
    private GraphicsPath CreateCloudPath(RectangleF square)
    {
        // Winding fill merges overlapping shapes without gaps or inner lines.
        var path = new GraphicsPath(FillMode.Winding);

        float side = square.Width;
        float drift = side * Drift;
        float centerX = square.X + (side / 2f);
        float centerY = square.Y + (side / 2f);
        double time = clock.Elapsed.TotalSeconds;

        for (int i = 0; i < Bubbles.Length; i++)
        {
            var bubble = Bubbles[i];

            // A different phase per bubble, so they don't move in step.
            double angle = (time * 1.8) + (i * 1.7);

            AddCircle(
                path,
                centerX + (side * bubble.X) + (drift * (float)Math.Cos(angle * 0.7)),
                centerY + (side * bubble.Y) + (drift * (float)Math.Sin(angle)),
                side * bubble.R);
        }

        return path;
    }

    private static void AddCircle(GraphicsPath path, float x, float y, float radius)
    {
        path.AddEllipse(x - radius, y - radius, radius * 2, radius * 2);
    }

    private BubbleMenu menu;

    public void AddAction(string text, Action action)
    {
        menu ??= new BubbleMenu();
        menu.AddAction(text, action);
        Cursor = Cursors.Hand; // shows that the label is clickable
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        bool clicked = e.Button is MouseButtons.Left or MouseButtons.Right
            && ClientRectangle.Contains(e.Location);

        if (clicked && menu != null)
        {
            menu.BackColor = ChipColor; // follow the label's current color
            menu.Show(this, e.Location);
        }
    }
}