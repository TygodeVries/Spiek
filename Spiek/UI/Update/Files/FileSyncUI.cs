using Spiek.Devices;
using Spiek.Utils;
using System.Drawing.Drawing2D;

namespace Spiek.UI.Update.Files
{
    internal class FileSyncUI : Form
    {
        private enum SyncState { Idle, Syncing, Done, Failed }

        private const string HeaderText = "Sync program files";

        private readonly System.Windows.Forms.Timer spinTimer = new() { Interval = 16 };
        private readonly Font font;
        private readonly Font headerFont;
        private SyncState state = SyncState.Idle;
        private bool hovering;
        private float dashOffset;
        private string text = "SculptVR";


        private Rectangle HeaderRect => new(0, 28, ClientSize.Width, 44);

        // Pill-shaped button, centered below the header
        private Rectangle Pill => new((ClientSize.Width - 280) / 2, 120, 280, 90);
        private MetaQuest metaQuest;
        public FileSyncUI(MetaQuest metaQuest)
        {
            this.metaQuest = metaQuest;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            Text = "Sync";
            ClientSize = new Size(400, 260);
            BackColor = Theme.MainColor;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;

            // Theme.Font is loaded at size 100, so derive usable sizes from its family
            FontFamily family = Theme.Font?.FontFamily ?? new FontFamily("Segoe UI");
            font = new Font(family, 20, FontStyle.Bold);
            headerFont = new Font(family, 24, FontStyle.Bold);

            spinTimer.Tick += (_, _) =>
            {
                dashOffset -= 0.15f; // the dots drift around the pill
                Invalidate();
            };
        }

        private async Task SyncSculptVRAsync()
        {
            FileBrowser fileBrowser = new FileBrowser(metaQuest);
            fileBrowser.DownloadFile("sdcard/Android/Data/com.sculptrvrinc.sculptrvrapp/files/FBXExports/.", $"{Settings.Instance.DropboxPath}/{metaQuest.lastKnownName}/SculptVR");
            fileBrowser.DownloadFile("sdcard/Android/Data/com.sculptrvrinc.sculptrvrapp/files/OBJExports/.", $"{Settings.Instance.DropboxPath}/{metaQuest.lastKnownName}/SculptVR");
        }

        protected override async void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (state == SyncState.Syncing || !Pill.Contains(e.Location)) return;

            SetState(SyncState.Syncing, "Syncing...");
            try
            {
                await SyncSculptVRAsync();
                if (IsDisposed) return;
                SetState(SyncState.Done, "✓ Synced!");

                // Let the result sink in, then close the window
                await Task.Delay(1500);
                if (!IsDisposed) Close();
                return;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                SetState(SyncState.Failed, "✗ Failed");
                MainForm.GetInstance().InfoAlert(ex.Message);
            }

            // On failure stay open so the user can retry
            await Task.Delay(2500);
            if (!IsDisposed) SetState(SyncState.Idle, "SculptVR");
        }

        private void SetState(SyncState newState, string newText)
        {
            state = newState;
            text = newText;

            if (newState == SyncState.Syncing) spinTimer.Start();
            else spinTimer.Stop();

            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool over = Pill.Contains(e.Location);
            Cursor = over && state != SyncState.Syncing ? Cursors.Hand : Cursors.Default;

            if (over != hovering)
            {
                hovering = over;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovering = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            TextRenderer.DrawText(g, HeaderText, headerFont, HeaderRect, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            var pill = Pill;

            Color fill, textColor;
            switch (state)
            {
                case SyncState.Done:
                    fill = Theme.AccentColorGreen; textColor = Theme.MainColorDark; break;
                case SyncState.Failed:
                    fill = Color.IndianRed; textColor = Theme.Text; break;
                case SyncState.Syncing:
                    fill = Theme.AccentColorPurple; textColor = Theme.Text; break;
                default:
                    fill = hovering ? Theme.AccentColorGreen : Theme.AccentColorPurple;
                    textColor = hovering ? Theme.MainColorDark : Theme.Text;
                    break;
            }

            using (var path = RoundedPill(pill))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);

            TextRenderer.DrawText(g, text, font, pill, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // Bubbly ring: round dots while syncing, solid when finished
            if (state == SyncState.Idle) return;

            Color ringColor = state == SyncState.Failed ? Color.IndianRed : Theme.AccentColorGreen;
            using var pen = new Pen(ringColor, 6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };

            if (state == SyncState.Syncing)
            {
                pen.DashStyle = DashStyle.Custom;
                pen.DashCap = DashCap.Round;
                pen.DashPattern = new float[] { 0.01f, 2.2f }; // near-zero dashes + round caps = dots
                pen.DashOffset = dashOffset;
            }

            using var ringPath = RoundedPill(Rectangle.Inflate(pill, 10, 10));
            g.DrawPath(pen, ringPath);
        }

        private static GraphicsPath RoundedPill(Rectangle r)
        {
            int d = r.Height;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 90, 180);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            p.CloseFigure();
            return p;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                spinTimer.Dispose();
                font.Dispose();
                headerFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}