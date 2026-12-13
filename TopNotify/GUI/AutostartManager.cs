using IgniteView.Core;
using Microsoft.Win32;
using TopNotify.Common;

namespace TopNotify.GUI
{
    /// <summary>
    /// Reads And Changes Whether TopNotify Starts Automatically When The User Signs In
    /// Packaged (MSIX/Store) Builds Use The uap5:StartupTask Declared In AppxManifest.xml
    /// Unpackaged Builds (Plain TopNotify.exe) Use A Value In HKCU\Software\Microsoft\Windows\CurrentVersion\Run
    /// Whether The Settings Window Opens On Startup Is Controlled Separately By Settings.MinimizeOnStartup
    /// </summary>
    public class AutostartManager
    {
        // Must Match The uap5:StartupTask TaskId In AppxManifest.xml
        public const string StartupTaskId = "TopNotifyUWP";

        public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RunValueName = "TopNotify";

        /// <summary>
        /// Returns True If TopNotify Runs With Package Identity (Installed As MSIX)
        /// </summary>
        public static bool IsPackaged()
        {
            try
            {
                return Windows.ApplicationModel.Package.Current != null;
            }
            catch { } // Throws When The App Has No Package Identity
            return false;
        }

        //Called By JavaScript
        //Returns The Name Of A StartupTaskState (Enabled, Disabled, DisabledByUser, DisabledByPolicy, EnabledByPolicy) Or "Unknown"
        [Command("GetAutostartState")]
        public static async Task<string> GetAutostartState()
        {
            try
            {
                if (IsPackaged())
                {
                    var task = await Windows.ApplicationModel.StartupTask.GetAsync(StartupTaskId);
                    return task.State.ToString();
                }

                return IsRunEntryInstalled() ? "Enabled" : "Disabled";
            }
            catch (Exception ex)
            {
                Program.Logger?.Warning(ex, "AutostartManager: Failed To Read The Autostart State");
                return "Unknown";
            }
        }

        //Called By JavaScript
        //Enables Or Disables Autostart And Returns The New State (Same Values As GetAutostartState)
        [Command("SetAutostartEnabled")]
        public static async Task<string> SetAutostartEnabled(bool enabled)
        {
            try
            {
                if (IsPackaged())
                {
                    var task = await Windows.ApplicationModel.StartupTask.GetAsync(StartupTaskId);

                    if (enabled)
                    {
                        // Returns DisabledByUser Without Changing Anything If The User Turned It Off In Windows Settings
                        return (await task.RequestEnableAsync()).ToString();
                    }

                    task.Disable();
                    return task.State.ToString();
                }

                using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true))
                {
                    if (enabled)
                    {
                        // No Arguments On Purpose, Settings.MinimizeOnStartup Decides Whether The Settings Window Opens
                        key.SetValue(RunValueName, "\"" + GetExePath() + "\"");
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }

                return IsRunEntryInstalled() ? "Enabled" : "Disabled";
            }
            catch (Exception ex)
            {
                Program.Logger?.Warning(ex, "AutostartManager: Failed To Change The Autostart State");
                return await GetAutostartState();
            }
        }

        /// <summary>
        /// Returns True If The Run Key Contains An Entry That Starts This Copy Of TopNotify.exe
        /// </summary>
        public static bool IsRunEntryInstalled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                var value = key?.GetValue(RunValueName) as string;
                return value != null && value.Contains(GetExePath(), StringComparison.OrdinalIgnoreCase);
            }
        }

        public static string GetExePath()
        {
            return Environment.ProcessPath ?? Util.FindExe();
        }
    }
}
