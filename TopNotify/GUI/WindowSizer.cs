using IgniteView.Core;
using System.Runtime.InteropServices;
using TopNotify.Common;
using TopNotify.Daemon;

namespace TopNotify.GUI
{
    /// <summary>
    /// Resizes The Settings Window So Its Height Matches The Content Measured By The Frontend
    /// The Window Never Grows Past 95% Of The Work Area Of Its Monitor, The Content Scrolls In That Case
    /// </summary>
    public class WindowSizer
    {
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out ResolutionFinder.Rect lpRect);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);

        const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
        const uint SWP_NOZORDER = 0x0004;
        const uint SWP_NOACTIVATE = 0x0010;

        //Called By JavaScript
        //neededHeight And viewportHeight Are CSS Pixels, pixelRatio Is window.devicePixelRatio
        [Command("FitWindowToContent")]
        public static void FitWindowToContent(WebWindow target, double neededHeight, double viewportHeight, double pixelRatio)
        {
            try
            {
                var hwnd = target.NativeHandle;
                if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var windowRect)) { return; }

                var width = windowRect.Right - windowRect.Left;
                var currentHeight = windowRect.Bottom - windowRect.Top;

                // Grow Or Shrink The Window By The Difference Between The Content And The Visible Area
                var height = currentHeight + (int)Math.Round((neededHeight - viewportHeight) * pixelRatio);
                height = Math.Max(height, (int)(300f * ResolutionFinder.GetScale()));

                // Never Taller Than The Monitor The Window Is On, And Keep The Bottom Edge On Screen
                var top = windowRect.Top;
                var monitorInfo = new ResolutionFinder.MonitorInfo();
                if (ResolutionFinder.GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), monitorInfo))
                {
                    var workArea = monitorInfo.WorkArea;
                    height = Math.Min(height, (int)((workArea.Bottom - workArea.Top) * 0.95f));
                    top = Math.Max(workArea.Top, Math.Min(top, workArea.Bottom - height));
                }

                if (Math.Abs(height - currentHeight) < 2 && top == windowRect.Top) { return; }

                // Update The Locked Bounds So IgniteView Allows The New Height, Then Apply Size And Position
                target.Bounds = new LockedWindowBounds(width, height);
                SetWindowPos(hwnd, IntPtr.Zero, windowRect.Left, top, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
            }
            catch (Exception ex)
            {
                Program.Logger?.Warning(ex, "WindowSizer: Failed To Fit The Window To Its Content");
            }
        }
    }
}
