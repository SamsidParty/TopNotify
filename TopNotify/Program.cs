#define TRACE // Enable Trace.WriteLine

using System;
using System.Diagnostics;
using System.Drawing;
using Microsoft.Toolkit.Uwp.Notifications;
using TopNotify.Daemon;
using TopNotify.Common;
using TopNotify.GUI;
using IgniteView.Core;
using IgniteView.Desktop;
using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Services.Store;
using Serilog;
using Serilog.Core;

namespace TopNotify.Common
{
    public class Program
    {
        public static StoreContext Context;
        public static Daemon.Daemon Background;
        public static AppManager GUI;
        public static IEnumerable<Process> ValidTopNotifyInstances;
        public static Logger Logger;

        public static bool IsDaemonRunning => ValidTopNotifyInstances.Where((p) => {
            try
            {
                string commandLine;
                ProcessCommandLine.Retrieve(p, out commandLine, ProcessCommandLine.Parameter.CommandLine);
                return !commandLine.ToLower().Contains("--settings");
            }
            catch { }
            return false;
        }).Any();

        public static bool IsGUIRunning => ValidTopNotifyInstances.Where((p) => {
            try
            {
                string commandLine;
                ProcessCommandLine.Retrieve(p, out commandLine, ProcessCommandLine.Parameter.CommandLine);
                return commandLine.ToLower().Contains("--settings");
            }
            catch { }
            return false;
        }).Any();

        /// <summary>
        /// Command Line Flags That Start TopNotify Silently In The Tray
        /// A Silent Launch Never Opens The Settings Window, Even If The Daemon Is Already Running
        /// Example Usage In A Startup Shortcut: TopNotify.exe --background
        /// </summary>
        public static readonly string[] SilentLaunchArgs = { "--background", "--tray", "--minimized" };

        /// <summary>
        /// A Second Launch Arriving Within This Time After The Running Daemon Was Started Is Treated As A Duplicate Autostart
        /// (eg. The MSIX Startup Task Plus A Shortcut In shell:startup) Instead Of A Request To Open The Settings Window
        /// </summary>
        public static readonly TimeSpan DuplicateLaunchWindow = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Returns True If This Launch Should Only Start The Daemon In The Tray And Never Open The GUI
        /// </summary>
        public static bool IsSilentLaunch(string[] args)
        {
            return HasSilentLaunchArg(args)
                || IsStartupTaskActivation()
                || IsDaemonStartingUp();
        }

        /// <summary>
        /// Returns True If The App Was Started With "--background", "--tray" Or "--minimized"
        /// </summary>
        public static bool HasSilentLaunchArg(string[] args)
        {
            return args.Any((arg) => SilentLaunchArgs.Contains(arg.ToLower()));
        }

        /// <summary>
        /// Returns True If Starting The Daemon Should Also Open The Settings Window
        /// This Is The Case When "Minimize On Startup" Is Turned Off And No Silent Launch Flag Was Passed
        /// </summary>
        public static bool ShouldOpenSettingsOnStartup(string[] args)
        {
            if (HasSilentLaunchArg(args)) { return false; }

            try
            {
                var settings = Settings.Get();
                return settings != null && !settings.MinimizeOnStartup;
            }
            catch { } // Unreadable Settings, Keep The Default (Tray Only)
            return false;
        }

        /// <summary>
        /// Returns True If Windows Launched The Packaged App Through Its Startup Task (Run At Sign-In)
        /// </summary>
        public static bool IsStartupTaskActivation()
        {
            try
            {
                var activationArgs = Windows.ApplicationModel.AppInstance.GetActivatedEventArgs();
                return activationArgs?.Kind == Windows.ApplicationModel.Activation.ActivationKind.StartupTask;
            }
            catch { } // Not Packaged Or Not Supported, Treat As A Normal Launch
            return false;
        }

        /// <summary>
        /// Returns True If The Running Daemon Was Started Only Moments Ago, Which Means This Is A Duplicate Autostart
        /// </summary>
        public static bool IsDaemonStartingUp()
        {
            return ValidTopNotifyInstances.Where((p) => {
                try
                {
                    string commandLine;
                    ProcessCommandLine.Retrieve(p, out commandLine, ProcessCommandLine.Parameter.CommandLine);
                    return !commandLine.ToLower().Contains("--settings") && DateTime.Now - p.StartTime < DuplicateLaunchWindow;
                }
                catch { }
                return false;
            }).Any();
        }

        [STAThread]
        public static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (object sender, UnhandledExceptionEventArgs e) =>
            {
                NotificationTester.MessageBox("Something went wrong with TopNotify", "Unfortunately, TopNotify has crashed. Details: " + e.ExceptionObject.ToString());
            };

            //By Default, The App Will Be Launched In Daemon Mode
            //Daemon Mode Is A Background Process That Handles Changing The Position Of Notifications
            //If The "--settings" Arg Is Used, Then The App Will Launch In Settings Mode
            //Settings Mode Shows A GUI That Can Be Used To Configure The App
            //If The Daemon Is Already Running, Launching The App Again Opens The GUI
            //Unless The Launch Is Silent ("--background"/"--tray"/"--minimized", The Startup Task Or A Duplicate Autostart)
            //When The Daemon Starts, The GUI Is Also Opened If "Minimize On Startup" Is Off And No Silent Flag Was Passed
            //These Mode Switches Ensure All Functions Of The App Use The Same Executable

            //Find Other Instances Of TopNotify
            ValidTopNotifyInstances = Process.GetProcessesByName("TopNotify").Where((p) => {
                try
                {
                    return !p.HasExited && p.Id != Process.GetCurrentProcess().Id;
                }
                catch { }
                return false;
            });

            var isGUIRunning = IsGUIRunning;
            var isDaemonRunning = IsDaemonRunning;

            #if !GUI_DEBUG
            if (!args.Contains("--settings") && isDaemonRunning && !isGUIRunning)
            {
                if (IsSilentLaunch(args))
                {
                    //The Daemon Is Already Running In The Tray And This Launch Asked To Stay Silent
                    //(Autostart, "--background" Flag Or A Duplicate Launch Right After Sign-In), So Don't Open The GUI
                    Environment.Exit(4);
                }

                //Open GUI Instead Of Daemon
                TrayIcon.LaunchSettingsMode(null, null);
                Environment.Exit(1);
            }
            else if (args.Contains("--settings") && isGUIRunning)
            {
                //Exit To Prevent Multiple GUIs
                Environment.Exit(2);
            }
            else if (!args.Contains("--settings") && isDaemonRunning && isGUIRunning)
            {
                //Exit To Prevent Multiple Daemons
                Environment.Exit(3);
            }
            #endif

            DesktopPlatformManager.Activate(); // Needed here to initiate plugin DLL loading

            #if !GUI_DEBUG
            if (args.Contains("--settings"))
            #else
            if (true)
            #endif
            {
                // Initialize Logging For GUI
                Logger = new LoggerConfiguration()
                    .WriteTo.File(Path.Join(Settings.GetAppDataFolder(), "gui.log"), rollingInterval: RollingInterval.Infinite)
                    .CreateLogger();
                Logging.WriteWatermark("GUI");

                // Open The GUI App In Settings Mode
                GUI = new ViteAppManager();
                App();
            }
            else
            {
                // Initialize Logging For Daemon
                Logger = new LoggerConfiguration()
                    .WriteTo.File(Path.Join(Settings.GetAppDataFolder(), "daemon.log"), rollingInterval: RollingInterval.Infinite)
                    .CreateLogger();
                Logging.WriteWatermark("daemon");

                // "Minimize On Startup" Is Turned Off, So Open The Settings Window Next To The Daemon
                if (!isGUIRunning && ShouldOpenSettingsOnStartup(args))
                {
                    TrayIcon.LaunchSettingsMode(null, null);
                }

                // Open The Background Daemon
                Background = new Daemon.Daemon();
            }

        }

        /// <summary>
        /// Height Of The Settings Window In Pixels
        /// Tall Enough For All Sections, But Never Taller Than The Screen (The Content Scrolls If It Doesn't Fit)
        /// </summary>
        public static int GetSettingsWindowHeight()
        {
            var height = (int)(770f * ResolutionFinder.GetScale());

            try
            {
                var workAreaHeight = ResolutionFinder.GetSmallestWorkAreaHeight();
                if (workAreaHeight > 0 && workAreaHeight != int.MaxValue)
                {
                    height = Math.Min(height, (int)(workAreaHeight * 0.95f));
                }
            }
            catch { }

            return height;
        }

        public static async Task App()
        {
            // Copy The Wallpaper File So That The GUI Can Access It
            WallpaperFinder.CopyWallpaper();
            AppManager.Instance.RegisterDynamicFileRoute("/wallpaper.jpg", WallpaperFinder.WallpaperRoute);

            var mainWindow =
                WebWindow.Create()
                .WithTitle("TopNotify")
                .WithBounds(new LockedWindowBounds((int)(400f * ResolutionFinder.GetScale()), GetSettingsWindowHeight()))
                .With((w) => (w as Win32WebWindow).BackgroundMode = Win32WebWindow.WindowBackgroundMode.Acrylic)
                .WithoutTitleBar()
                .Show();

            Context = StoreContext.GetDefault();
            WinRT.Interop.InitializeWithWindow.Initialize(Context, mainWindow.NativeHandle);

            // Clean Up
            GUI.OnCleanUp += () =>
            {
                WallpaperFinder.CleanUp();
                ToastNotificationManagerCompat.Uninstall();
            };

            GUI.Run();
        }

    }
}

