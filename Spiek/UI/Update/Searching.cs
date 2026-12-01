using Spiek.Devices;
using Spiek.Utils;
using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace Spiek.UI.Update;

public class Searching : Control
{
    public Searching()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        BackColor = Theme.MainColor;

        // No docking: the layout code decides the bounds of this control.
        deviceBubbles = new List<Bubble>();
        smallBubbles = new List<Bubble>();

        for (int i = 0; i < 10; i++)
            smallBubbles.Add(new Bubble());

        foreach (DeviceInfo deviceInfo in Settings.Instance.Devices)
        {
            deviceBubbles.Add(new Bubble()
            {
                info = deviceInfo
            });
        }

        MainForm.OnDeviceAdded += OnDeviceAdded;
        var timer = new System.Windows.Forms.Timer { Interval = 33 };
        timer.Tick += (_, _) => Invalidate();
        timer.Start();

        time.Start();
    }


    public async void OnDeviceAdded(Headset device) => await AddBubble(device);

    private async Task AddBubble(Headset device)
    {
        DeviceInfo info = await device.GetDeviceInfo();

        lock (deviceBubbles)
        {
            foreach (Bubble bubble in deviceBubbles)
            {
                if (bubble.info.DeviceId == info.DeviceId)
                {
                    bubble.device = device;
                    return;
                }
            }

            deviceBubbles.Add(new Bubble() { info = info, device = device });
        }
    }

    public List<Bubble> deviceBubbles;
    public List<Bubble> smallBubbles;

    private Stopwatch time = new Stopwatch();

    // Size of the control at the previous resize, used to keep bubbles in place.
    private Size lastSize;

    // 1.0 when the shortest side of the control is 1080 pixels.
    private float UiScale => Math.Max(0.15f, Math.Min(ClientSize.Width, ClientSize.Height) / 1080f);

    // Active errors per bubble. Always accessed while locking deviceBubbles.
    private readonly Dictionary<Bubble, (string Title, string Detail, Image image)> errors = new();

    // Shows an error on the device's bubble until ClearError is called.
    public async Task ShowError(Headset device, Image image, string title, string detail = "")
    {
        OnDeviceAdded(device); // makes sure the device has a bubble

        var id = (await device.GetDeviceInfo()).DeviceId;

        lock (deviceBubbles)
        {
            Bubble? bubble = deviceBubbles.Find(b => b.info.DeviceId == id);

            if (bubble != null)
                errors[bubble] = (title, detail, image);
        }
    }

    public async Task ClearError(Headset device)
    {
        var id = (await device.GetDeviceInfo()).DeviceId;

        lock (deviceBubbles)
        {
            Bubble? bubble = deviceBubbles.Find(b => b.info.DeviceId == id);

            if (bubble != null)
                errors.Remove(bubble);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);

        if (deviceBubbles == null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
            return;

        if (!lastSize.IsEmpty)
        {
            float ratioX = (float)ClientSize.Width / lastSize.Width;
            float ratioY = (float)ClientSize.Height / lastSize.Height;

            lock (deviceBubbles)
            {
                foreach (Bubble bubble in deviceBubbles.Concat(smallBubbles))
                {
                    bubble.x *= ratioX;
                    bubble.y *= ratioY;
                }
            }
        }

        lastSize = ClientSize;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Rectangle bounds = ClientRectangle;

        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;

        UpdatePulse();
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        float uiScale = UiScale;

        // Gradient Background
        float scale = 1.42f;
        float ellipseWidth = bounds.Width * scale;
        float ellipseHeight = bounds.Height * scale;
        float offsetX = (bounds.Width - ellipseWidth) / 2f;
        float offsetY = (bounds.Height - ellipseHeight) / 2f;

        RectangleF ellipseBounds = new RectangleF(offsetX, offsetY, ellipseWidth, ellipseHeight);

        using (GraphicsPath ellipsePath = new GraphicsPath())
        {
            ellipsePath.AddEllipse(ellipseBounds);
            using (PathGradientBrush radial = new PathGradientBrush(ellipsePath))
            {
                radial.CenterPoint = new PointF(bounds.Width / 2f, bounds.Height / 2f);
                radial.CenterColor = Theme.MainColor;
                radial.SurroundColors = new[] { Theme.MainColorDark };

                g.FillRectangle(radial, bounds);
            }
        }

        // Small bubbles
        UpdateSmallBubbles(smallBubbles);

        using (var smallBrush = new SolidBrush(Theme.AccentColorGreen))
        {
            foreach (Bubble bubble in smallBubbles)
                g.FillEllipse(smallBrush, bubble.x, bubble.y, bubble.size, bubble.size);
        }

        // Headset Bubbles
        lock (deviceBubbles)
        {
            UpdateDeviceBubbles(deviceBubbles);

            var center = new Point(bounds.Width / 2, bounds.Height / 2);

            // Draw
            foreach (Bubble bubble in deviceBubbles)
            {
                var bubbleRect = new RectangleF(bubble.x, bubble.y, bubble.size, bubble.size);

                bool hasError = errors.TryGetValue(bubble, out var bubbleError);

                // With an error: smaller and higher, so the card doesn't cover the image.
                var imageRect = hasError
                    ? new RectangleF(
                        bubble.x + (bubble.size * 0.24f),
                        bubble.y + (bubble.size * 0.12f),
                        bubble.size * 0.52f,
                        bubble.size * 0.52f)
                    : RectangleF.Inflate(bubbleRect, -bubble.size / 6f, -bubble.size / 6f);

                Color color = Theme.AccentColorPurple;

                if (bubble.device != null && bubble.device.State == Devices.DeviceState.Connected)
                {
                    color = Theme.AccentColorGreen;
                }
                else if (bubble.device != null && bubble.device.State == Devices.DeviceState.Disconnected)
                {
                    color = Color.Red;
                }

                using var backBrush = new SolidBrush(Theme.MainColor);
                using var pen = new Pen(color, Math.Max(1f, 3f * uiScale));

                var bubbleCenter = new Point(
                    (int)(bubble.x + (bubble.size / 2f)),
                    (int)(bubble.y + (bubble.size / 2f)));

                DrawWigglyLine(g, bubbleCenter, center, 5f * uiScale, color);

                g.FillEllipse(backBrush, bubbleRect);
                g.DrawEllipse(pen, bubbleRect);
                g.DrawImage(hasError ? bubbleError.image : Theme.Headset, imageRect);
            }

            // Drawn after all bubbles and lines, so nothing covers the text.
            foreach (Bubble bubble in deviceBubbles)
            {
                if (errors.TryGetValue(bubble, out var error))
                    DrawErrorCard(g, bubble, error.Title, error.Detail);
            }
        }

        DrawScanningText(g, uiScale);
    }

    private void DrawScanningText(Graphics g, float uiScale)
    {
        const string text = "Scanning for Devices...";

        using StringFormat format = new StringFormat(StringFormat.GenericTypographic);
        format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;

        // Scale the font with the control, then shrink further if it is still too wide.
        float fontSize = Theme.Font.Size * uiScale;

        using (var testFont = new Font(Theme.Font.FontFamily, fontSize, Theme.Font.Style, Theme.Font.Unit))
        {
            float testWidth = g.MeasureString(text, testFont, int.MaxValue, format).Width;
            float maxWidth = ClientSize.Width * 0.9f;

            if (testWidth > maxWidth)
                fontSize *= maxWidth / testWidth;
        }

        using var font = new Font(
            Theme.Font.FontFamily, Math.Max(1f, fontSize), Theme.Font.Style, Theme.Font.Unit);

        // Measure the complete text
        SizeF textSize = g.MeasureString(text, font, int.MaxValue, format);

        // Calculate centered starting position
        float startX = (ClientSize.Width - textSize.Width) / 2f;
        float startY = (ClientSize.Height - textSize.Height) / 2f;

        CharacterRange[] ranges = new CharacterRange[text.Length];

        for (int i = 0; i < text.Length; i++)
            ranges[i] = new CharacterRange(i, 1);

        format.SetMeasurableCharacterRanges(ranges);

        Region[] regions = g.MeasureCharacterRanges(
            text,
            font,
            new RectangleF(startX, startY, textSize.Width + font.Height, textSize.Height * 2),
            format
        );

        // Wave height and shadow offset follow the actual font size.
        float em = font.GetHeight(g);

        using SolidBrush brush = new SolidBrush(Theme.Text);
        using SolidBrush brush2 = new SolidBrush(Theme.MainColorDark);

        for (int i = 0; i < text.Length; i++)
        {
            RectangleF charBounds = regions[i].GetBounds(g);

            float yOffset = (float)Math.Sin(
                (i * 0.4) + (Environment.TickCount / 500.0)
            ) * em * 0.2f;

            g.DrawString(
                text[i].ToString(),
                font,
                brush2,
                new PointF(charBounds.Left + (em * 0.1f), startY + yOffset + (em * 0.15f)),
                format
            );

            g.DrawString(
                text[i].ToString(),
                font,
                brush,
                new PointF(charBounds.Left, startY + yOffset),
                format
            );

            regions[i].Dispose();
        }
    }


    private void DrawErrorCard(Graphics g, Bubble bubble, string title, string detail)
    {
        float uiScale = UiScale;

        // Text has a minimum size so it stays readable in a small control.
        float titleSize = Math.Max(12f, 22f * uiScale);
        float detailSize = Math.Max(10f, 17f * uiScale);
        float padding = Math.Max(6f, 14f * uiScale);
        float margin = Math.Max(4f, 8f * uiScale);

        float width = Math.Min(
            Math.Max(bubble.size, titleSize * 12f),
            ClientSize.Width - (margin * 2));
        int textWidth = (int)(width - (padding * 2));

        if (textWidth <= 0)
            return;

        using var titleFont = new Font(Theme.Font.FontFamily, titleSize, FontStyle.Bold, GraphicsUnit.Pixel);
        using var detailFont = new Font(Theme.Font.FontFamily, detailSize, FontStyle.Regular, GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = StringAlignment.Center };

        // The card grows with the text, so long messages wrap instead of being cut off.
        float titleHeight = g.MeasureString(title, titleFont, textWidth, format).Height;
        float detailHeight = string.IsNullOrEmpty(detail)
            ? 0
            : g.MeasureString(detail, detailFont, textWidth, format).Height + 4;
        float height = titleHeight + detailHeight + (padding * 2);

        // Overlaps the bottom of the bubble, but stays inside the control.
        float x = bubble.x + ((bubble.size - width) / 2f);
        float y = bubble.y + (bubble.size * 0.68f);
        x = Math.Max(margin, Math.Min(x, ClientSize.Width - width - margin));
        y = Math.Max(margin, Math.Min(y, ClientSize.Height - height - margin));

        var card = new RectangleF(x, y, width, height);
        float radius = Math.Max(4f, 16f * uiScale);

        using (var shadowPath = RoundedRectangle(new RectangleF(x, y + (5f * uiScale), width, height), radius))
        using (var shadowBrush = new SolidBrush(Color.FromArgb(70, Color.Black)))
            g.FillPath(shadowBrush, shadowPath);

        using (var cardPath = RoundedRectangle(card, radius))
        using (var cardBrush = new SolidBrush(Theme.MainColorDark))
        using (var border = new Pen(Color.Red, Math.Max(1f, 2f * uiScale)))
        {
            g.FillPath(cardBrush, cardPath);
            g.DrawPath(border, cardPath);
        }

        using var textBrush = new SolidBrush(Theme.Text);

        var titleArea = new RectangleF(x + padding, y + padding, textWidth, titleHeight);
        g.DrawString(title, titleFont, textBrush, titleArea, format);

        if (detailHeight > 0)
        {
            var detailArea = new RectangleF(
                x + padding, titleArea.Bottom + 4, textWidth, detailHeight);
            g.DrawString(detail, detailFont, textBrush, detailArea, format);
        }
    }

    private static GraphicsPath RoundedRectangle(RectangleF r, float radius)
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

    public void DrawWigglyLine(Graphics graphics, Point a, Point b, float amount, Color col)
    {
        float uiScale = UiScale;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;

        float length = (float)Math.Sqrt((dx * dx) + (dy * dy));

        if (length == 0)
            return;

        float perpX = -dy / length;
        float perpY = dx / length;

        int segments = Math.Max(2, (int)(length / 3f));

        PointF[] points = new PointF[segments + 1];

        float time = Environment.TickCount / 300f;

        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;

            float x = a.X + (dx * t);
            float y = a.Y + (dy * t);

            float envelope = (float)Math.Sin(t * Math.PI);

            float wave = (float)Math.Sin((t * 20f) + time) * amount * envelope;

            x += perpX * wave;
            y += perpY * wave;

            points[i] = new PointF(x, y);
        }

        float thickness = Math.Max(1f, (2f + (pulseAmount * 4f)) * uiScale);

        Color color = LerpColor(
            col,
            pulseColor,
            pulseAmount
        );

        using (Pen pen = new Pen(color, thickness))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;

            graphics.DrawCurve(pen, points, 0.5f);
        }
    }

    private static float pulseAmount = 0f;
    private static Color pulseColor = Theme.AccentColorPurple;
    private static float pulseDecay = 2.5f;
    private static float lastPulseTime = 0f;

    public static void Pulse(Color color)
    {
        pulseColor = color;
        pulseAmount = 1f;
        lastPulseTime = Environment.TickCount / 1000f;
    }

    private static Color LerpColor(Color from, Color to, float amount)
    {
        return Color.FromArgb(
            (int)(from.A + ((to.A - from.A) * amount)),
            (int)(from.R + ((to.R - from.R) * amount)),
            (int)(from.G + ((to.G - from.G) * amount)),
            (int)(from.B + ((to.B - from.B) * amount))
        );
    }

    private static void UpdatePulse()
    {
        float now = Environment.TickCount / 1000f;
        float delta = now - lastPulseTime;

        pulseAmount *= (float)Math.Exp(-pulseDecay * delta);

        lastPulseTime = now;

        if (pulseAmount < 0.001f)
            pulseAmount = 0f;
    }

    private void UpdateSmallBubbles(List<Bubble> bubbles)
    {
        float elapsed = (float)time.Elapsed.TotalSeconds;
        float uiScale = UiScale;
        int width = ClientSize.Width;
        int height = ClientSize.Height;

        foreach (Bubble bubble in bubbles)
        {
            bubble.size = 30f * uiScale;

            // Initialize random movement properties and a starting position if needed
            if (bubble.speed == 0)
            {
                bubble.speed = Random.Shared.Next(30, 80);
                bubble.phase = (float)(Random.Shared.NextDouble() * Math.PI * 2);
                bubble.wiggleSpeed = Random.Shared.Next(10, 25) / 10f;
                bubble.wiggleAmount = Random.Shared.Next(8, 25);
                bubble.x = Random.Shared.NextSingle() * width;
                bubble.y = Random.Shared.NextSingle() * height;
            }

            // Move upwards, proportional to the height so the travel time stays similar
            bubble.y -= bubble.speed / 10f * (height / 1080f);

            // Horizontal bubble movement
            bubble.x += (float)Math.Sin(
                (elapsed * bubble.wiggleSpeed) + bubble.phase
            ) * 0.8f * uiScale;

            // Reset when leaving the control
            if (bubble.y + bubble.size < 0)
            {
                bubble.y = height + (Random.Shared.Next(20, 150) * uiScale);
                bubble.x = Random.Shared.NextSingle() * Math.Max(1f, width - bubble.size);

                bubble.speed = Random.Shared.Next(30, 80);
                bubble.phase = (float)(Random.Shared.NextDouble() * Math.PI * 2);
            }
        }
    }

    private void UpdateDeviceBubbles(List<Bubble> bubbles)
    {
        if (bubbles.Count == 0)
            return;

        float width = ClientSize.Width;
        float height = ClientSize.Height;
        float uiScale = UiScale;

        float centerX = width / 2f;
        float centerY = height / 2f;

        // Shrink the bubbles when there are too many to fit around the ellipse.
        float perimeter = (float)Math.PI * (width + height) * 0.36f;
        float size = Math.Min(
            Math.Min(width, height) * 0.28f,
            perimeter / bubbles.Count * 0.8f);

        float wiggle = 22f * uiScale;
        float breathe = 12f * uiScale;
        float edge = (size / 2f) + wiggle + breathe;

        // Keep the whole bubble inside the control.
        float radiusX = Math.Max(0, Math.Min(width * 0.36f, centerX - edge));
        float radiusY = Math.Max(0, Math.Min(height * 0.36f, centerY - edge));

        float elapsed = (float)time.Elapsed.TotalSeconds;

        // Adjust this to control movement smoothness
        float lerpSpeed = 5f;
        float deltaTime = 1f / 30f; // matches the 33 ms timer
        float lerpFactor = 1f - (float)Math.Exp(-lerpSpeed * deltaTime);

        for (int i = 0; i < bubbles.Count; i++)
        {
            Bubble bubble = bubbles[i];
            bubble.size = size;

            // Start at the top, so a single bubble doesn't cover the text.
            float angle = (float)((i * (Math.PI * 2 / bubbles.Count)) - (Math.PI / 2));

            float wiggleX = (float)Math.Sin((elapsed * 1.1f) + (i * 1.7f)) * wiggle;
            float wiggleY = (float)Math.Cos((elapsed * 0.9f) + (i * 2.3f)) * wiggle;

            float radiusOffset = (float)Math.Sin((elapsed * 0.7f) + (i * 1.4f)) * breathe;

            float targetX = centerX + ((float)Math.Cos(angle) * (radiusX + radiusOffset));
            float targetY = centerY + ((float)Math.Sin(angle) * (radiusY + radiusOffset));

            targetX += wiggleX - (size / 2f);
            targetY += wiggleY - (size / 2f);

            // Initialize position for newly added bubbles
            if (!bubble.initialized)
            {
                bubble.x = targetX;
                bubble.y = targetY;
                bubble.initialized = true;
            }
            else
            {
                // Smoothly interpolate toward target
                bubble.x += (targetX - bubble.x) * lerpFactor;
                bubble.y += (targetY - bubble.y) * lerpFactor;
            }
        }
    }
}