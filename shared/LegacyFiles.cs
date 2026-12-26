using System;
using System.IO;
using ColossalFramework.IO;

// Shared by NerdTV mods whose settings files were renamed to match their Steam Workshop titles (19.12.2026, see NAZWY.md).
// Before a mod opens its settings file under the new name, the old file (if any) is copied to the new name once.
// The old file is kept, so nothing is lost if the player goes back to an older version.
namespace NerdTVWspolne
{
    internal static class LegacyFiles
    {
        // Full path of a file in the game's data folder (%LOCALAPPDATA%\Colossal Order\Cities_Skylines).
        internal static string InData(string fileName) => Path.Combine(DataLocation.localApplicationData, fileName);

        // Copies oldPath to newPath when newPath does not exist yet. Returns newPath.
        internal static string Migrate(string newPath, string oldPath)
        {
            try
            {
                if (!File.Exists(newPath) && File.Exists(oldPath))
                {
                    File.Copy(oldPath, newPath, false);
                    UnityEngine.Debug.Log("[NerdTV] settings moved: " + Path.GetFileName(oldPath) + " -> " + Path.GetFileName(newPath));
                }
            }
            catch (Exception e) { UnityEngine.Debug.Log("[NerdTV] settings move " + Path.GetFileName(oldPath) + ": " + e.Message); }
            return newPath;
        }

        // Same for a file in the game's data folder, by name.
        internal static string MigrateInData(string newName, string oldName) => Migrate(InData(newName), InData(oldName));

        // Same for a ColossalFramework settings file (SettingsFile.fileName, without the .cgs extension).
        // Call before GameSettings.AddSettingsFile. Returns newName.
        internal static string MigrateSettingsFile(string newName, string oldName)
        {
            MigrateInData(newName + ".cgs", oldName + ".cgs");
            return newName;
        }
    }
}
