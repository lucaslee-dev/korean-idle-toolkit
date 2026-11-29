using System;
using System.IO;
using System.Text;

namespace KoreanIdleToolkit
{
    public enum SavePayloadCheck { Valid, Invalid, UnsupportedVersion }

    /// <summary>
    /// Crash-safe storage for a single save file. You decide the save format; this class only makes sure that
    /// a power loss, app kill or full disk never destroys the last good save.
    ///
    /// How it works:
    /// - Every save is written to "save.tmp" and flushed to disk first, then swapped in atomically.
    /// - The previous good save is kept as "save.bak".
    /// - On load, a complete .tmp (crash right before the swap) or the .bak is used if the main file is damaged.
    /// - Damaged files are copied aside as "save.invalid-..." instead of being overwritten.
    /// - If no readable save exists but files are present, the store goes read-only so nothing is overwritten.
    /// </summary>
    public sealed class SafeSaveFile
    {
        private enum FileState { Missing, Valid, Invalid, Unsupported, Unreadable }

        private sealed class Entry
        {
            public FileState State;
            public string Payload;
            public string Error;
        }

        private readonly string path;
        private readonly Func<string, SavePayloadCheck> check;
        private readonly object sync = new object();

        /// <summary>True when writes are blocked to protect existing data. See LastError.</summary>
        public bool IsReadOnly { get; private set; }
        public string LastError { get; private set; }
        /// <summary>True when the last load came from the backup or an unfinished write.</summary>
        public bool RecoveredFromBackup { get; private set; }

        /// <param name="path">Full path of the save file, e.g. Path.Combine(Application.persistentDataPath, "save.json").</param>
        /// <param name="check">Tells whether a payload is a complete save in a version your game can read.</param>
        public SafeSaveFile(string path, Func<string, SavePayloadCheck> check)
        {
            if (string.IsNullOrEmpty(path) || path.Trim().Length == 0) throw new ArgumentException("A save path is required", "path");
            if (check == null) throw new ArgumentNullException("check");
            this.path = Path.GetFullPath(path);
            this.check = check;
            LastError = "";
        }

        public bool TryLoad(out string payload)
        {
            lock (sync)
            {
                payload = null;
                Entry primary, backup, pending;
                Inspect(out primary, out backup, out pending);
                // A fully written .tmp means the game crashed right before the swap: it is the newest save.
                if (!IsReadOnly && pending.State == FileState.Valid)
                {
                    payload = pending.Payload;
                    RecoveredFromBackup = true;
                    return true;
                }
                if (primary.State == FileState.Valid) { payload = primary.Payload; return true; }
                if (backup.State == FileState.Valid)
                {
                    payload = backup.Payload;
                    RecoveredFromBackup = true;
                    return true;
                }
                return false; // No files at all is a new player, not an error.
            }
        }

        public bool TrySave(string payload)
        {
            lock (sync)
            {
                Entry primary, backup, pending;
                if (!Inspect(out primary, out backup, out pending)) return false;

                SavePayloadCheck state = Check(payload);
                if (state != SavePayloadCheck.Valid)
                {
                    LastError = "The payload to save failed the check.";
                    if (state == SavePayloadCheck.UnsupportedVersion) IsReadOnly = true;
                    return false;
                }

                try
                {
                    string directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    if (primary.State == FileState.Invalid) KeepDamagedCopy(path);
                    if (primary.State == FileState.Valid && backup.State == FileState.Invalid) KeepDamagedCopy(path + ".bak");

                    string temp = path + ".tmp";
                    WriteDurably(temp, payload);
                    if (primary.State == FileState.Missing)
                    {
                        File.Move(temp, path);
                    }
                    else
                    {
                        string backupPath = primary.State == FileState.Valid ? path + ".bak" : null;
                        try { File.Replace(temp, path, backupPath); }
                        catch (PlatformNotSupportedException) { CopyFallback(temp, primary); }
                        catch (NotSupportedException) { CopyFallback(temp, primary); }
                        catch (IOException) { CopyFallback(temp, primary); }
                    }
                    LastError = "";
                    return true;
                }
                catch (Exception error)
                {
                    LastError = "Save failed; the previous save and backup were left untouched. " + error.Message;
                    return false;
                }
            }
        }

        private SavePayloadCheck Check(string payload)
        {
            try { return check(payload); }
            catch { return SavePayloadCheck.Invalid; }
        }

        private Entry Read(string file)
        {
            try
            {
                if ((File.GetAttributes(file) & FileAttributes.Directory) != 0)
                    return new Entry { State = FileState.Unreadable, Error = "The save path is a directory." };
                string content = File.ReadAllText(file);
                SavePayloadCheck state = Check(content);
                return new Entry
                {
                    Payload = content,
                    State = state == SavePayloadCheck.Valid ? FileState.Valid :
                        state == SavePayloadCheck.UnsupportedVersion ? FileState.Unsupported : FileState.Invalid
                };
            }
            catch (FileNotFoundException) { return new Entry { State = FileState.Missing }; }
            catch (DirectoryNotFoundException) { return new Entry { State = FileState.Missing }; }
            catch (Exception error) { return new Entry { State = FileState.Unreadable, Error = error.Message }; }
        }

        private bool Inspect(out Entry primary, out Entry backup, out Entry pending)
        {
            primary = Read(path);
            backup = Read(path + ".bak");
            pending = Read(path + ".tmp");
            IsReadOnly = false;
            LastError = "";
            RecoveredFromBackup = false;
            if (primary.State == FileState.Unreadable || backup.State == FileState.Unreadable)
            {
                IsReadOnly = true;
                LastError = "A save file could not be read; writes are blocked to protect it. " + (primary.Error ?? backup.Error);
            }
            else if (primary.State == FileState.Unsupported || backup.State == FileState.Unsupported || pending.State == FileState.Unsupported)
            {
                IsReadOnly = true;
                LastError = "A save was made by a newer version of the game; writes are blocked to protect it.";
            }
            else if (primary.State != FileState.Valid && backup.State != FileState.Valid && pending.State != FileState.Valid &&
                     (primary.State != FileState.Missing || backup.State != FileState.Missing))
            {
                IsReadOnly = true;
                LastError = "Neither the save nor its backup is readable; writes are blocked to protect them.";
            }
            return !IsReadOnly;
        }

        private static void WriteDurably(string file, string payload)
        {
            using (var stream = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true))
                {
                    writer.Write(payload);
                    writer.Flush();
                }
                FlushToDisk(stream);
            }
        }

        private static void FlushExisting(string file)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                FlushToDisk(stream);
        }

        private static void FlushToDisk(FileStream stream)
        {
            try { stream.Flush(true); }
            catch (PlatformNotSupportedException) { stream.Flush(); }
            catch (NotSupportedException) { stream.Flush(); }
        }

        private static void KeepDamagedCopy(string file)
        {
            string copy = file + ".invalid-" + Guid.NewGuid().ToString("N");
            File.Copy(file, copy, false);
            FlushExisting(copy);
        }

        // Some platforms cannot replace files atomically; copy in an order that always leaves one good save.
        private void CopyFallback(string temp, Entry primary)
        {
            if (primary.State == FileState.Valid)
            {
                string backupTemp = path + ".bak.tmp";
                WriteDurably(backupTemp, primary.Payload);
                File.Copy(backupTemp, path + ".bak", true);
                FlushExisting(path + ".bak");
                File.Delete(backupTemp);
            }
            File.Copy(temp, path, true);
            FlushExisting(path);
            File.Delete(temp);
        }
    }
}
