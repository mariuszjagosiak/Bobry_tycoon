using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BeaverTown.EditorTools
{
    /// <summary>
    /// Test helpers in the menu "Tools/Debug": change the times of the trips in the save file, so you can
    /// test coming back after the game was closed without waiting. Use them when the game is NOT running.
    /// </summary>
    public static class DebugSaveTools
    {
        [MenuItem("Tools/Debug/Finish all trips now")]
        public static void FinishAllTrips()
        {
            ChangeTrips("finished", (trip, now) =>
            {
                trip.endUtc = now - 10; // in the past: the trip is over when the game starts
            });
        }

        [MenuItem("Tools/Debug/Rewind all trips by 3 hours")]
        public static void RewindTrips()
        {
            ChangeTrips("moved 3 hours back", (trip, now) =>
            {
                trip.startUtc -= 3 * 3600L;
                trip.endUtc -= 3 * 3600L;
            });
        }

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

        static void ChangeTrips(string what, Action<Trip, long> change)
        {
            if (IsPlaying()) return;
            try
            {
                string dir = Application.persistentDataPath;
                SaveData data = SaveFile.Read(dir, null);
                if (data == null)
                {
                    Debug.LogWarning("Debug: there is no save file yet (press Play once, send beavers, stop Play). Folder: " + dir);
                    return;
                }
                if (data.trips == null || data.trips.Count == 0)
                {
                    Debug.LogWarning("Debug: the save has no running trips. Send beavers first (Play), then stop Play and try again.");
                    return;
                }

                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                foreach (Trip trip in data.trips) change(trip, now);
                SaveFile.Write(dir, data);
                Debug.Log("Debug: " + data.trips.Count + " trip(s) " + what + ". Now press Play. File: " + dir);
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
