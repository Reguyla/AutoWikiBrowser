/*

This program is free software; you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation; either version 2 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program; if not, write to the Free Software
Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA  02110-1301  USA

 */

namespace Twain.Core;

using System;
using System.IO;
using System.Windows.Forms;

/// <summary>
/// Provides centralized application data and storage paths for Twain.
/// </summary>
/// <remarks>
/// Persistent user data is stored independently of the application
/// installation directory so that preferences, caches, and diagnostic
/// information can survive application updates and uninstallation.
/// </remarks>
public static class ApplicationPaths
{
    private static string mAppData;

    /// <summary>
    /// Application data directory common for all users
    /// </summary>
    public static string AppData
    {
        get
        {
            if (mAppData != null)
                return mAppData;

            mAppData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Twain");
            Directory.CreateDirectory(mAppData);
            return mAppData;
        }
    }

    private static string mUserData;

    /// <summary>
    /// Gets the directory used for persistent local diagnostic information.
    /// </summary>
    public static string DiagnosticsDirectory =>
        Path.Combine(UserData, "Diagnostics");

    /// <summary>
    /// Gets the path of the local diagnostic event log.
    /// </summary>
    public static string DiagnosticsLogFile =>
        Path.Combine(DiagnosticsDirectory, "diagnostics.jsonl");

    /// <summary>
    /// Gets the path of the persistent application appearance settings.
    /// </summary>
    public static string AppearanceSettingsFile =>
        Path.Combine(UserData, "appearance.json");

    /// <summary>
    /// Gets the persistent application data directory for the current user.
    /// </summary>
    /// <remarks>
    /// This directory is separate from the Velopack-managed installation
    /// directory and is not intended to be removed during uninstallation.
    /// </remarks>
    public static string UserData
    {
        get
        {
            if (mUserData != null)
                return mUserData;

            string directory = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "TwainData");

            Directory.CreateDirectory(directory);

            mUserData = directory;

            return mUserData;
        }
    }

    private static string mDefaultSettings;

    public static string DefaultSettings
    {
        get
        {
            if (mDefaultSettings != null) return mDefaultSettings;

            mDefaultSettings = Path.Combine(UserData, "Default.xml");
            return mDefaultSettings;
        }
    }

    private static bool? mSpecialMedia;

    /// <summary>
    /// Whether we are running from a media that requires special handling
    /// </summary>
    public static bool RunningFromNetworkOrRemovableDrive
    {
        get
        {
            if (mSpecialMedia != null) return (bool)mSpecialMedia;

            string drive = Path.GetPathRoot(Application.ExecutablePath);
            if (drive.StartsWith("\\")) return true;
            DriveInfo di = new DriveInfo(drive.Substring(0, 1));
            mSpecialMedia = (di.DriveType == DriveType.Removable || di.DriveType == DriveType.Network);

            return (bool)mSpecialMedia;
        }
    }

    /// <summary>
    /// Performs silent migration from the previous scheme when we used to
    /// </summary>
    public static void MigrateDefaultSettings()
    {
        string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
        string defaultXml = Path.Combine(exeDir, "Default.xml");
        if (File.Exists(defaultXml) && !File.Exists(DefaultSettings) && !RunningFromNetworkOrRemovableDrive)
        {
            try
            {
                File.Copy(defaultXml, DefaultSettings);
                File.Delete(defaultXml);
            }
            catch
            { } // ignore
        }
    }
}