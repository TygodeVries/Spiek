using Spiek.UI.Update.Dialogs;

namespace Spiek.UI.Update
{
    public class DialogManager
    {
        private static InfoDialog? cableDialog;

        public static void DIALOG_ConnectHeadset()
        {
            ShowInfo("USB-Pairing required", "Connect the headset over USB with Spiek to continue", "images/cable-graphic.png", 10);
        }

        public static void DIALOG_NoPermission()
        {
            ShowInfo("Permission Required", "Please accept USB-Debugging inside the headset", "images/accept-graphic.png", 10);
        }

        public static void DIALOG_Error(string txt)
        {
            ShowInfo("Something went wrong", txt, "images/error.png", 10);
        }

        // Messages currently on screen. Only used on the UI thread.
        private static readonly HashSet<(string Text, string Subtext, string ImagePath)> openMessages = new();

        public static void ShowInfo(string text, string subtext, string imagepath, float time)
        {
            Form form = MainForm.GetInstance().GetForm();
            if (form != null && !form.IsDisposed && form.InvokeRequired)
            {
                form.Invoke(new Action(() => ShowInfo(text, subtext, imagepath, time)));
                return;
            }

            var key = (text, subtext, imagepath);

            if (openMessages.Contains(key))
                return; // this message is already showing

            var dialog = new InfoDialog(text, subtext, imagepath, time);

            // Allow the message again once this dialog is gone.
            dialog.Disposed += (_, _) => openMessages.Remove(key);
            openMessages.Add(key);

            Open(dialog, form);
        }

        private static void Open(InfoDialog dialog, Form? form)
        {
            if (form != null && !form.IsDisposed)
            {
                // Cover the screen the calling form is on.
                dialog.Bounds = Screen.FromControl(form).Bounds;
                dialog.Show(form);
            }
            else
            {
                dialog.Show();
            }
        }
    }
}
