using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BeaverTown.EditorTools
{
    /// <summary>
    /// Test helpers in the menu "Tools/Debug": change the time of the last save, so you can test
    /// the "Welcome back!" window without waiting for hours. Use them when the game is NOT running.
    /// </summary>
    public static class DebugSaveTools
    {
        [MenuItem("Tools/Debug/Set last save to 3 hours ago")]
        public static void ThreeHoursAgo() { SetLastSaveAgo(3); }

        [MenuItem("Tools/Debug/Set last save to 12 hours ago")]
        public static void TwelveHoursAgo() { SetLastSaveAgo(12); }

        [MenuItem("Tools/Debug/Delete save file")]
        public static void DeleteSave()
        {
            if (IsPlaying()) return;
            try
            {
                string dir = Application.persistentDataPath;
                List<string> deleted = SaveFile.DeleteAll(dir);
                if (deleted.Count == 0) Debug.Log("Debug: no save file to delete in " + dir);
                else Debug.Log("Debug: deleted " + string.Join(", ", deleted) + " in " + dir);
            }
            catch (Exception e)
            {
                Debug.LogError("Debug: could not delete the save file: " + e.Message);
            }
        }

        static void SetLastSaveAgo(int hours)
        {
            if (IsPlaying()) return;
            try
            {
                string dir = Application.persistentDataPath;
                SaveData data = SaveFile.Read(dir, null);
                string note = "wood kept";
                if (data == null)
                {
                    data = new SaveData(); // no save yet: make one with 0 wood
                    note = "there was no save, created one with 0 wood";
                }

                data.lastSavedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - hours * 3600L;
                SaveFile.Write(dir, data);
                Debug.Log("Debug: last save set to " + hours + " hours ago (" + note + ", wood = " + data.wood +
                          "). Now press Play. File: " + dir);
            }
            catch (Exception e)
            {
                Debug.LogError("Debug: could not change the save file: " + e.Message);
            }
        }

        // The running game would overwrite the file again, so these tools only work outside Play mode.
        static bool IsPlaying()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return false;
            Debug.LogWarning("Debug: stop Play mode first, the running game would overwrite the save file.");
            return true;
        }
    }
}
