using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Spiek.UI.Update.Dialogs
{
    // A small notification at the top of the screen that closes itself.
    public class InfoDialog : Form
    {
        private const int FadeMs = 300;
        private const int WS_EX_TOOLWINDOW = 0x00000080; // keeps it out of Alt+Tab

        private enum Phase { Opening, Open, Closing, Closed }

        // Open notifications, oldest first. Only used on the UI thread.
        private static readonly List<InfoDialog> openDialogs = new List<InfoDialog>();

        private readonly string text;
        private readonly string subtext;
        private readonly string imagePath;
        private readonly float durationMs;
        private readonly Image graphic;
        private readonly Stopwatch elapsed = new Stopwatch();
        private readonly System.Windows.Forms.Timer timer =
            new System.Windows.Forms.Timer { Interval = 30 };

        private RectangleF imageArea;     // layout, set in OnLoad
        private RectangleF titleArea;
        private RectangleF subtitleArea;
        private RectangleF progressBar;
        private float uiScale = 1f;
        private Rectangle screenArea;
        private int targetTop;

        private readonly Stopwatch fade = new Stopwatch();
        private Phase phase = Phase.Opening;
        private double fadeStart;          // opacity when the current fade began
        private bool closingFromTimeout;
        private DialogResult closeResult;

        public InfoDialog(string text, string subtext, string imagepath, float time)
        {
            if (!(time > 0))
                throw new ArgumentOutOfRangeException(nameof(time), "Time must be above 0 seconds.");

            this.text = text ?? string.Empty;
            this.subtext = subtext ?? string.Empty;
            durationMs = time * 1000f;

            // Relative paths start at the app folder; absolute paths are used as is.
            imagePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, imagepath));
            graphic = Image.FromFile(imagePath);
            Make();
        }

        // Shows a notification. If the same one is already open, only its timer restarts.
        public static void ShowInfo(Form form, string text, string subtext, string imagepath, float time)
        {
            if (form != null && form.InvokeRequired)
            {
                form.BeginInvoke(new Action(() => ShowInfo(form, text, subtext, imagepath, time)));
                return;
            }

            string fullPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, imagepath));

            InfoDialog duplicate = openDialogs.Find(d =>
                d.text == (text ?? string.Empty)
                && d.subtext == (subtext ?? string.Empty)
                && string.Equals(d.imagePath, fullPath, StringComparison.OrdinalIgnoreCase)
                && !d.IsBeingDismissed);

            if (duplicate != null)
            {
                duplicate.ResetTimer();
                return;
            }

            var dialog = new InfoDialog(text, subtext, imagepath, time);

            // Use the screen the calling form is on.
            if (form != null)
                dialog.Bounds = Screen.FromControl(form).Bounds;

            dialog.Show(form); // non-blocking; disposes itself when closed
        }

        // Closing for another reason than the timeout, so it can't be revived.
        private bool IsBeingDismissed =>
            (phase == Phase.Closing && !closingFromTimeout) || phase == Phase.Closed;

        protected override bool ShowWithoutActivation => true; // don't steal focus

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        // Restarts the countdown. Safe to call from any thread.
        public void ResetTimer()
        {
            if (IsDisposed)
                return;

            if (InvokeRequired)
            {
                BeginInvoke(new Action(ResetTimer));
                return;
            }

            elapsed.Restart();

            // A reset during the timeout fade-out brings the dialog back.
            if (phase == Phase.Closing && closingFromTimeout)
            {
                closingFromTimeout = false;
                StartFade(Phase.Opening);
            }

            Invalidate();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // Runs after the caller has picked a screen.
            screenArea = Screen.FromRectangle(Bounds).WorkingArea;
            LayoutContent();
            openDialogs.Add(this);
            StackDialogs();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            elapsed.Restart();
            StartFade(Phase.Opening);
            timer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);

            // Don't delay Windows shutdown, application exit, etc.
            bool canAnimate = e.CloseReason == CloseReason.UserClosing
                || e.CloseReason == CloseReason.None;

            if (e.Cancel || !canAnimate || !timer.Enabled || phase == Phase.Closed)
                return;

            // Hold the window open until the fade-out has finished.
            e.Cancel = true;

            if (phase == Phase.Closing)
            {
                closingFromTimeout = false; // an explicit close can't be undone by a reset
            }
            else
            {
                closeResult = DialogResult; // cancelling a modal close clears this
                StartFade(Phase.Closing);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            elapsed.Stop();
            openDialogs.Remove(this);
            StackDialogs(); // move the others up
            base.OnFormClosed(e);
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            if (phase != Phase.Closing && elapsed.ElapsedMilliseconds >= durationMs)
            {
                // Set first: a modal dialog raises FormClosing after Close() returns.
                closingFromTimeout = true;
                Close(); // starts the fade-out
                return;
            }

            if (phase == Phase.Opening || phase == Phase.Closing)
            {
                UpdateFade();
            }
            else
            {
                // Only repaint the area around the progress bar.
                Invalidate(Rectangle.Ceiling(RectangleF.Inflate(progressBar, 2, 2)));
            }
        }

        private void StartFade(Phase next)
        {
            phase = next;
            fadeStart = Opacity;
            fade.Restart();
        }

        private void UpdateFade()
        {
            double t = Math.Min(1.0, fade.ElapsedMilliseconds / (double)FadeMs);
            double eased = 1 - Math.Pow(1 - t, 3); // ease-out
            double target = phase == Phase.Opening ? 1.0 : 0.0;

            Opacity = fadeStart + ((target - fadeStart) * eased);
            ApplyPosition(); // slides while fading

            if (t < 1.0)
                return;

            if (phase == Phase.Opening)
            {
                phase = Phase.Open;
                return;
            }

            phase = Phase.Closed;
            timer.Stop();

            if (Modal && closeResult != DialogResult.None)
                DialogResult = closeResult; // closes and keeps the original result
            else
                Close();
        }

        private void Make()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            Bounds = Screen.FromPoint(Cursor.Position).Bounds; // pick the active screen
            BackColor = Theme.AccentColorGreenDark;
            DoubleBuffered = true; // no flicker
            Opacity = 0;           // fades in when shown
            timer.Tick += OnTimerTick;
        }

        private Font CreateTitleFont() =>
            new Font(Theme.Font.FontFamily, 26 * uiScale, FontStyle.Bold, GraphicsUnit.Pixel);

        private Font CreateSubtitleFont() =>
            new Font(Theme.Font.FontFamily, 19 * uiScale, FontStyle.Regular, GraphicsUnit.Pixel);

        // Image on the left, text on the right, progress bar along the bottom.
        private void LayoutContent()
        {
            uiScale = DeviceDpi / 96f; // follows the Windows display scaling
            float s = uiScale;

            float width = Math.Min(560 * s, screenArea.Width - (32 * s));
            float padding = 16 * s;
            float imageSize = 88 * s;
            float barHeight = 6 * s;
            float gap = subtext.Length > 0 ? 4 * s : 0;
            float textX = imageSize + (padding * 2);
            float textWidth = width - textX - padding;

            SizeF titleSize;
            SizeF subtitleSize = SizeF.Empty;

            using (Graphics g = CreateGraphics())
            using (var titleFont = CreateTitleFont())
            using (var subtitleFont = CreateSubtitleFont())
            {
                titleSize = g.MeasureString(text, titleFont, (int)textWidth);
                if (subtext.Length > 0)
                    subtitleSize = g.MeasureString(subtext, subtitleFont, (int)textWidth);
            }

            float textHeight = titleSize.Height + gap + subtitleSize.Height;
            float contentHeight = Math.Max(imageSize, textHeight);
            float height = contentHeight + (padding * 2) + barHeight;

            imageArea = new RectangleF(
                padding, padding + ((contentHeight - imageSize) / 2f), imageSize, imageSize);
            titleArea = new RectangleF(
                textX, padding + ((contentHeight - textHeight) / 2f), textWidth, titleSize.Height);
            subtitleArea = new RectangleF(
                textX, titleArea.Bottom + gap, textWidth, subtitleSize.Height);
            progressBar = new RectangleF(0, height - barHeight, width, barHeight);

            Size = new Size((int)Math.Ceiling(width), (int)Math.Ceiling(height));

            using (var path = RoundedRectangle(new RectangleF(0, 0, Width, Height), 14 * s))
                Region = new Region(path); // rounded corners
        }

        // Places the notifications on each screen below each other.
        private static void StackDialogs()
        {
            var nextTop = new Dictionary<Rectangle, int>();

            foreach (InfoDialog dialog in openDialogs)
            {
                int margin = (int)(12 * dialog.uiScale);

                if (!nextTop.TryGetValue(dialog.screenArea, out int top))
                    top = dialog.screenArea.Top + margin;

                dialog.targetTop = top;
                dialog.ApplyPosition();
                nextTop[dialog.screenArea] = top + dialog.Height + margin;
            }
        }

        private void ApplyPosition()
        {
            int slide = (int)((1 - Opacity) * 20 * uiScale);
            Location = new Point(
                screenArea.Left + ((screenArea.Width - Width) / 2),
                targetTop - slide);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            DrawImage(g);
            DrawText(g);
            DrawProgressBar(g);
        }

        // Fits the whole image in its area, without cropping.
        private void DrawImage(Graphics g)
        {
            float scale = Math.Min(
                imageArea.Width / graphic.Width, imageArea.Height / graphic.Height);
            float width = graphic.Width * scale;
            float height = graphic.Height * scale;

            g.DrawImage(graphic, new RectangleF(
                imageArea.X + ((imageArea.Width - width) / 2f),
                imageArea.Y + ((imageArea.Height - height) / 2f),
                width,
                height));
        }

        private void DrawText(Graphics g)
        {
            using (var titleFont = CreateTitleFont())
            using (var subtitleFont = CreateSubtitleFont())
            using (var textBrush = new SolidBrush(Color.White))
            using (var shadowBrush = new SolidBrush(Color.FromArgb(150, Color.Black)))
            {
                float offset = Math.Max(1f, 2 * uiScale);
                RectangleF titleShadow = titleArea;
                RectangleF subtitleShadow = subtitleArea;
                titleShadow.Offset(offset, offset);
                subtitleShadow.Offset(offset, offset);

                // Shadows first, so the white text sits on top.
                g.DrawString(text, titleFont, shadowBrush, titleShadow);
                g.DrawString(subtext, subtitleFont, shadowBrush, subtitleShadow);
                g.DrawString(text, titleFont, textBrush, titleArea);
                g.DrawString(subtext, subtitleFont, textBrush, subtitleArea);
            }
        }

        private void DrawProgressBar(Graphics g)
        {
            float progress = Math.Min(1f, elapsed.ElapsedMilliseconds / durationMs);

            using (var trackBrush = new SolidBrush(Color.FromArgb(60, Color.White)))
            using (var fillBrush = new SolidBrush(Color.White))
            {
                g.FillRectangle(trackBrush, progressBar);
                g.FillRectangle(fillBrush, progressBar.X, progressBar.Y,
                    progressBar.Width * progress, progressBar.Height);
            }
        }

        private static GraphicsPath RoundedRectangle(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                openDialogs.Remove(this);
                timer.Dispose();
                graphic?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}