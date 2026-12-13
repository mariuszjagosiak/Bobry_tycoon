using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BeaverTown
{
    public enum SaveStatus
    {
        /// <summary>A usable save was read.</summary>
        Ok,
        /// <summary>There is no save file at all.</summary>
        NoFile,
        /// <summary>There are files, but none can be read.</summary>
        Unreadable,
        /// <summary>A save of a newer version of the game: it must not be touched.</summary>
        Newer
    }

    public class SaveReadResult
    {
        public SaveStatus Status;
        public SaveData Data;
        /// <summary>The name of the file the data came from.</summary>
        public string From;
    }

    /// <summary>
    /// Safe reading and writing of the save files in one folder (no Unity code, testable outside Unity).
    /// Writing: a temp file next to the save, read back and checked, then it takes the place of save.json.
    /// The last good save stays as save.bak and the one before as save.bak2.
    /// </summary>
    public static class SaveFile
    {
        public const string FileName = "save.json";
        public const string BackupName = "save.bak";
        public const string OlderBackupName = "save.bak2";
        public const string TempName = "save.json.tmp";
        const string AsideEnding = ".unreadable";

        static readonly string[] ReadOrder = { FileName, TempName, BackupName, OlderBackupName };

        public static void Write(string directory, SaveData data)
        {
            Directory.CreateDirectory(directory);
            string main = Path.Combine(directory, FileName);
            string backup = Path.Combine(directory, BackupName);
            string older = Path.Combine(directory, OlderBackupName);
            string temp = Path.Combine(directory, TempName);

            if (IsNewer(main)) throw new InvalidOperationException("the save is from a newer version of the game");

            var encoding = new UTF8Encoding(false);
            File.WriteAllText(temp, SaveSeal.Seal(SaveCodec.ToJson(data)), encoding);
            if (!TryReadFile(temp, out _, out string error)) throw new IOException("the written save cannot be read back: " + error);

            if (!File.Exists(main))
            {
                File.Move(temp, main);
                return;
            }
            if (!TryReadFile(main, out _, out _))
            {
                // The old file is damaged: it must not push a good backup away.
                File.Copy(temp, main, true);
                File.Delete(temp);
                return;
            }
            if (TryReadFile(backup, out _, out _)) File.Copy(backup, older, true);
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

        /// <summary>The newest usable save: save.json, a finished temp file, then the backups.</summary>
        public static SaveReadResult ReadState(string directory, List<string> warnings)
        {
            bool anyFileFound = false;
            foreach (string name in ReadOrder)
            {
                string path = Path.Combine(directory, name);
                if (!File.Exists(path)) continue;
                anyFileFound = true;

                // An older backup must not replace what a newer game has saved.
                if (IsNewer(path))
                {
                    warnings?.Add(name + " is from a newer version of the game.");
                    return new SaveReadResult { Status = SaveStatus.Newer, From = name };
                }
                if (TryReadFile(path, out SaveData data, out string error))
                {
                    if (name != FileName) warnings?.Add("Using " + name + " because " + FileName + " could not be used.");
                    return new SaveReadResult { Status = SaveStatus.Ok, Data = data, From = name };
                }
                warnings?.Add(name + " is damaged: " + error);
            }

            warnings?.Add(anyFileFound ? "No usable save file found." : "No save file found, starting a new game.");
            return new SaveReadResult { Status = anyFileFound ? SaveStatus.Unreadable : SaveStatus.NoFile };
        }

        /// <summary>The data of the newest usable save, or null.</summary>
        public static SaveData Read(string directory, List<string> warnings) => ReadState(directory, warnings).Data;

        /// <summary>The player starts a new game: the unreadable files are kept under another name.</summary>
        public static void SetAside(string directory)
        {
            foreach (string name in ReadOrder)
            {
                string path = Path.Combine(directory, name);
                if (!File.Exists(path) || IsNewer(path)) continue;
                File.Copy(path, path + AsideEnding, true);
                File.Delete(path);
            }
        }

        /// <summary>Deletes all save files. Returns the names that were deleted.</summary>
        public static List<string> DeleteAll(string directory)
        {
            var deleted = new List<string>();
            foreach (string name in ReadOrder)
            {
                string path = Path.Combine(directory, name);
                if (!File.Exists(path)) continue;
                File.Delete(path);
                deleted.Add(name);
            }
            return deleted;
        }

        static bool IsNewer(string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                var root = MiniJson.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                return root != null && root.TryGetValue("version", out object v) && v is long version && version > SaveData.CurrentVersion;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static bool TryReadFile(string path, out SaveData data, out string error)
        {
            data = null;
            error = "no file";
            if (!File.Exists(path)) return false;
            try
            {
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (!SaveCodec.TryParse(text, out data, out error)) return false;
                if (data.version >= SaveSeal.FirstSealedVersion && !SaveSeal.Verify(text))
                {
                    data = null;
                    error = "the check sum does not fit";
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                data = null;
                error = e.Message;
                return false;
            }
        }
    }
}
