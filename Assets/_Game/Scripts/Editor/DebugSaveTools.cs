using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BeaverTown.EditorTools
{
    /// <summary>
    /// Test helpers in the menu "Tools/Debug": change the save file (wood, times of the trips and of the dam), so you
    /// can test coming back after the game was closed without waiting. Use them when the game is NOT running.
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

        [MenuItem("Tools/Debug/Give 100 wood")]
        public static void GiveWood()
        {
            if (IsPlaying()) return;
            try
            {
                string dir = Application.persistentDataPath;
                SaveData data = SaveFile.Read(dir, null);
                string note = "";
                if (data == null)
                {
                    data = new SaveData { lastSavedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
                    note = " (there was no save, created one)";
                }
                data.wood += 100;
                SaveFile.Write(dir, data);
                Debug.Log("Debug: gave 100 wood, now " + data.wood + " in the save" + note + ". Now press Play. File: " + dir);
            }
            catch (Exception e)
            {
                Debug.LogError("Debug: could not change the save file: " + e.Message);
            }
        }

        [MenuItem("Tools/Debug/Give 100 acorns and nuts")]
        public static void GiveAcornsAndNuts()
        {
            ChangeSave("gave 100 acorns and 100 nuts", data =>
            {
                data.acorns += 100;
                data.nuts += 100;
                return null;
            });
        }

        [MenuItem("Tools/Debug/Give 100 apples mushrooms carrots")]
        public static void GiveApplesMushroomsCarrots()
        {
            ChangeSave("gave 100 apples, 100 mushrooms and 100 carrots", data =>
            {
                data.apples += 100;
                data.mushrooms += 100;
                data.carrots += 100;
                return null;
            });
        }

        [MenuItem("Tools/Debug/Add 100 XP now (Play only)")]
        public static void AddXpNow()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Debug: \"Add 100 XP now\" works only while the game is playing. Press Play first (outside Play use \"Give 100 XP\").");
                return;
            }
            var progress = UnityEngine.Object.FindAnyObjectByType<BeaverTown.ProgressManager>();
            if (progress == null)
            {
                Debug.LogWarning("Debug: the game is not ready yet (no ProgressManager).");
                return;
            }
            progress.AddXpDebug(100);
        }

        [MenuItem("Tools/Debug/Set level 1")]
        public static void SetLevel1() { SetLevel(1); }

        [MenuItem("Tools/Debug/Set level 2")]
        public static void SetLevel2() { SetLevel(2); }

        [MenuItem("Tools/Debug/Set level 3")]
        public static void SetLevel3() { SetLevel(3); }

        [MenuItem("Tools/Debug/Set level 4")]
        public static void SetLevel4() { SetLevel(4); }

        static void SetLevel(int level)
        {
            ChangeSave("set the level to " + level, data =>
            {
                var balance = AssetDatabase.LoadAssetAtPath<GameBalanceData>("Assets/_Game/Data/GameBalance.asset");
                if (balance == null) return "GameBalance.asset was not found";
                data.xp = XpLogic.ThresholdForLevel(level, balance.GetXpThresholds(), balance.xpGrowthAfterTable);
                return null;
            });
        }

        [MenuItem("Tools/Debug/Give 100 XP")]
        public static void GiveXp()
        {
            ChangeSave("gave 100 XP", data =>
            {
                data.xp += 100;
                return null;
            });
        }

        [MenuItem("Tools/Debug/Reset orders")]
        public static void ResetOrders()
        {
            ChangeSave("removed the orders (new ones are drawn at the start)", data =>
            {
                data.orders = new List<OrderSlot>();
                return null;
            });
        }

        [MenuItem("Tools/Debug/Finish order waiting now")]
        public static void FinishOrderWaiting()
        {
            ChangeSave("order waiting finished", data =>
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                int changed = 0;
                foreach (OrderSlot slot in data.orders)
                {
                    if (slot.state != OrderState.Waiting) continue;
                    slot.waitEndUtc = now - 10;
                    changed++;
                }
                return changed == 0 ? "no slot is waiting for a new order" : null;
            });
        }

        static void ChangeSave(string what, Func<SaveData, string> change)
        {
            if (IsPlaying()) return;
            try
            {
                string dir = Application.persistentDataPath;
                SaveData data = SaveFile.Read(dir, null);
                if (data == null)
                {
                    Debug.LogWarning("Debug: there is no save file yet (press Play once, then stop Play). Folder: " + dir);
                    return;
                }

                string problem = change(data);
                if (problem != null)
                {
                    Debug.LogWarning("Debug: nothing changed, " + problem + ".");
                    return;
                }
                SaveFile.Write(dir, data);
                Debug.Log("Debug: " + what + ". Now press Play. File: " + dir);
            }
            catch (Exception e)
            {
                Debug.LogError("Debug: could not change the save file: " + e.Message);
            }
        }

        [MenuItem("Tools/Debug/Finish dam construction now")]
        public static void FinishDam()
        {
            ChangeDam("construction finished", (dam, now) =>
            {
                if (dam.phase != DamPhase.Building) return "the dam is not being built (start building it first, then stop Play)";
                dam.buildEndUtc = now - 10; // in the past: it is done when the game starts
                dam.builderIds = new List<int>(); // the builders are free again
                return null;
            });
        }

        [MenuItem("Tools/Debug/Set dam construction to 50%")]
        public static void HalfDam()
        {
            ChangeDam("construction set to 50%", (dam, now) =>
            {
                if (dam.phase != DamPhase.Building) return "the dam is not being built (start building it first, then stop Play)";
                if (dam.buildTotalSeconds <= 0) return "this construction has no total time (start a new one)";
                long remaining = (dam.buildTotalSeconds + 1) / 2;
                dam.buildEndUtc = now + remaining;
                dam.buildStartUtc = dam.buildEndUtc - dam.buildTotalSeconds;
                return null;
            });
        }

        [MenuItem("Tools/Debug/Rewind dam by 1 hour")]
        public static void RewindDam()
        {
            ChangeDam("moved 1 hour back", (dam, now) =>
            {
                if (dam.phase == DamPhase.NotBuilt) return "the dam is not built yet";
                dam.buildEndUtc -= 3600;
                dam.buildStartUtc -= 3600;
                dam.builtAtUtc -= 3600;
                dam.lastCrossingUtc -= 3600;
                return null;
            });
        }

        [MenuItem("Tools/Debug/Finish Log Dam construction now")]
        public static void FinishLogDam()
        {
            ChangeDam("construction finished", (dam, now) =>
            {
                if (dam.phase != DamPhase.Building) return "the Log Dam is not being built (start building it first, then stop Play)";
                dam.buildEndUtc = now - 10;
                dam.builderIds = new List<int>();
                return null;
            }, DamIds.Log);
        }

        [MenuItem("Tools/Debug/Rewind Log Dam by 1 hour")]
        public static void RewindLogDam()
        {
            ChangeDam("moved 1 hour back", (dam, now) =>
            {
                if (dam.phase == DamPhase.NotBuilt) return "the Log Dam is not built yet";
                dam.buildEndUtc -= 3600;
                dam.buildStartUtc -= 3600;
                dam.builtAtUtc -= 3600;
                dam.lastCrossingUtc -= 3600;
                return null;
            }, DamIds.Log);
        }

        static void ChangeDam(string what, Func<DamData, long, string> change, string damId = DamIds.Twig)
        {
            if (IsPlaying()) return;
            try
            {
                string dir = Application.persistentDataPath;
                SaveData data = SaveFile.Read(dir, null);
                if (data == null)
                {
                    Debug.LogWarning("Debug: there is no save file yet (press Play once, then stop Play). Folder: " + dir);
                    return;
                }

                string problem = change(data.GetDam(damId), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                if (problem != null)
                {
                    Debug.LogWarning("Debug: nothing changed, " + problem + ".");
                    return;
                }
                SaveFile.Write(dir, data);
                Debug.Log("Debug: " + damId + " dam " + what + ". Now press Play. File: " + dir);
            }
            catch (Exception e)
            {
                Debug.LogError("Debug: could not change the save file: " + e.Message);
            }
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
