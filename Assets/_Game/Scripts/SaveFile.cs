using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BeaverTown
{
    /// <summary>
    /// Safe reading and writing of the save files in one folder (no Unity code, testable outside Unity).
    /// Writing: temp file first, then replace save.json and keep the previous one as save.bak.
    /// </summary>
    public static class SaveFile
    {
        public const string FileName = "save.json";
        public const string BackupName = "save.bak";
        public const string TempName = "save.json.tmp";

        public static void Write(string directory, SaveData data)
        {
            Directory.CreateDirectory(directory);
            string main = Path.Combine(directory, FileName);
            string backup = Path.Combine(directory, BackupName);
            string temp = Path.Combine(directory, TempName);

            File.WriteAllText(temp, SaveCodec.ToJson(data), new UTF8Encoding(false));

            if (!File.Exists(main))
            {
                File.Move(temp, main);
            }
            else if (IsValid(main))
            {
                // The old file is good: keep it as the backup while replacing it.
                try
                {
                    File.Replace(temp, main, backup);
                }
                catch (Exception)
                {
                    File.Copy(main, backup, true);
                    File.Delete(main);
                    File.Move(temp, main);
                }
            }
            else
            {
                // The old file is damaged: do not let it overwrite a good backup.
                File.Copy(temp, main, true);
                File.Delete(temp);
            }
        }

        /// <summary>Reads the newest usable save (save.json, then a finished temp file, then save.bak). Null if none.</summary>
        public static SaveData Read(string directory, List<string> warnings)
        {
            string[] names = { FileName, TempName, BackupName };
            bool anyFileFound = false;

            foreach (string name in names)
            {
                string path = Path.Combine(directory, name);
                if (!File.Exists(path)) continue;
                anyFileFound = true;

                if (TryReadFile(path, out SaveData data, out string error))
                {
                    if (name != FileName) warnings?.Add("Using " + name + " because " + FileName + " could not be used.");
                    return data;
                }
                warnings?.Add(name + " is damaged: " + error);
            }

            warnings?.Add(anyFileFound ? "No usable save file found, starting a new game." : "No save file found, starting a new game.");
            return null;
        }

        /// <summary>Deletes all save files. Returns the names that were deleted.</summary>
        public static List<string> DeleteAll(string directory)
        {
            var deleted = new List<string>();
            foreach (string name in new[] { FileName, BackupName, TempName })
            {
                string path = Path.Combine(directory, name);
                if (!File.Exists(path)) continue;
                File.Delete(path);
                deleted.Add(name);
            }
            return deleted;
        }

        static bool IsValid(string path)
        {
            return TryReadFile(path, out _, out _);
        }

        static bool TryReadFile(string path, out SaveData data, out string error)
        {
            data = null;
            try
            {
                return SaveCodec.TryParse(File.ReadAllText(path, Encoding.UTF8), out data, out error);
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }
    }
}
