using System.Drawing.Text;

namespace Spiek.UI.Update
{
    public class Theme
    {
        public static Color MainColor { get; private set; } = Color.FromArgb(55, 37, 88);
        public static Color AccentColorPurple { get; private set; } = Color.FromArgb(100, 90, 133);
        public static Color AccentColorGreen { get; private set; } = Color.FromArgb(193, 209, 24);
        public static Color AccentColorGreenDark { get; private set; } = Color.FromArgb(193 - 10, 209 - 10, 24 - 10);
        public static Color MainColorDark { get; private set; } = Color.FromArgb(55 - 10, 37 - 10, 88 - 10);
        public static Color Text { get; private set; } = Color.White;
        public static Image SpiekLogo { get; private set; } = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Resources", "Images", "Logo-big.png"));
        public static Image DafLogo { get; private set; } = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Resources", "Images", "Logo-Daf.png"));
        public static Image Headset { get; private set; } = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Resources", "Images", "Headset.png"));
        public static Image ErrorCable { get; private set; } = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Resources", "Images", "cable-graphic.png"));
        public static Image ErrorAuth { get; private set; } = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Resources", "Images", "accept-graphic.png"));

        public static Font Font { get; private set; }

        private static PrivateFontCollection privateFonts = new PrivateFontCollection();
        public static void LoadFont()
        {
            privateFonts.AddFontFile(Path.Combine(AppContext.BaseDirectory, "Resources", "Images", "font.ttf"));
            FontFamily family = privateFonts.Families[0];
            Font = new Font(family, 100, FontStyle.Regular);
        }
    }
}
