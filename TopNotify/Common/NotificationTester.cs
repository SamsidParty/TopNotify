using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Drawing;
using System.Buffers;
using System.Reflection;
using Microsoft.Toolkit.Uwp.Notifications;
using Windows.UI.Notifications;
using System.Runtime.InteropServices;

namespace TopNotify.Common
{
    public class NotificationTester
    {
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern int MessageBox(IntPtr hWnd, String text, String caption, uint type);

        public static void SpawnTestNotification()
        {
            try
            {
                // Windows Drops Toasts Without An Error If Notifications Are Turned Off For The App Or The User
                var setting = ToastNotificationManagerCompat.CreateToastNotifier().Setting;
                Program.Logger?.Information("Spawning Test Notification (Notification Setting: {Setting})", setting);

                if (setting != NotificationSetting.Enabled)
                {
                    MessageBox("Notifications Are Turned Off", "Windows Blocks Notifications From TopNotify (" + setting + "). Turn Them On In Windows Settings > System > Notifications.");
                    return;
                }

                new ToastContentBuilder()
                    .AddText("Test Notification")
                    .AddText("This Is A Test Notification")
                    .Show((toast) =>
                    {
                        // Raised When Windows Rejects The Toast After Show() Returned
                        toast.Failed += (sender, args) =>
                        {
                            Program.Logger?.Error(args.ErrorCode, "Windows Failed To Show The Test Notification");
                            MessageBox("Failed To Spawn Test Notification", "Windows Failed To Show The Notification: " + args.ErrorCode?.Message);
                        };
                    });
            }
            catch (Exception ex)
            {
                // Without This The Button Fails Silently
                Program.Logger?.Error(ex, "Failed To Spawn Test Notification");
                MessageBox("Failed To Spawn Test Notification", ex.Message);
            }
        }

        public static void Toast(string title, string content)
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(content)
                .Show();
        }

        public static void MessageBox(string title, string content)
        {
            MessageBox(IntPtr.Zero, content, title, 0);
        }
    }
}
