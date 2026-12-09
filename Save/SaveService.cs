using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using PixelMyth.Core;
using UnityEngine;

namespace PixelMyth.Save
{
    /// <summary>
    /// Versioned, checksummed, atomically written save slots with .bak recovery.
    /// - New game never overwrites an occupied/corrupt slot without explicit confirmation.
    /// - A save written by a NEWER game version is refused (never silently overwritten).
    /// </summary>
    public sealed class SaveService
    {
        public const int CurrentSchema = 1;
        public const int SlotCount = 3;

        private readonly string _dir;
        public CampaignSave Current { get; private set; }
        public int CurrentSlot { get; private set; } = -1;

        public SaveService(string rootDirOverride = null)
        {
            _dir = rootDirOverride ?? Path.Combine(Application.persistentDataPath, "saves");
        }

        public string PathFor(int slot) => Path.Combine(_dir, $"slot_{slot}.json");

        // ---------------------------------------------------------------- queries

        public SlotInfo GetSlotInfo(int slot)
        {
            SaveLoadResult r = TryLoad(slot, out CampaignSave s);
            switch (r)
            {
                case SaveLoadResult.Ok:
                case SaveLoadResult.RecoveredFromBackup: return new SlotInfo(slot, SlotStatus.Valid, s);
                case SaveLoadResult.NewerVersion: return new SlotInfo(slot, SlotStatus.NewerVersion, null);
                case SaveLoadResult.Corrupt: return new SlotInfo(slot, SlotStatus.Corrupt, null);
                default: return new SlotInfo(slot, SlotStatus.Empty, null);
            }
        }

        /// <summary>Slot with the most recent valid save, or -1 (drives the Continue button).</summary>
        public int FindMostRecentSlot()
        {
            int best = -1; long bestTicks = long.MinValue;
            for (int i = 0; i < SlotCount; i++)
            {
                SlotInfo info = GetSlotInfo(i);
                if (info.Status != SlotStatus.Valid) continue;
                if (info.LastPlayedUtc.Ticks > bestTicks) { bestTicks = info.LastPlayedUtc.Ticks; best = i; }
            }
            return best;
        }

        // ---------------------------------------------------------------- load

        public SaveLoadResult TryLoad(int slot, out CampaignSave save)
        {
            string p = PathFor(slot);
            SaveLoadResult main = ReadFile(p, out save);
            if (main == SaveLoadResult.Ok) return main;
            if (main == SaveLoadResult.NewerVersion) { save = null; return main; }

            SaveLoadResult bak = ReadFile(p + ".bak", out save);
            if (bak == SaveLoadResult.Ok)
            {
                PMLog.Warn("Save", $"Slot {slot}: main file {main}, recovered from backup.");
                return SaveLoadResult.RecoveredFromBackup;
            }

            save = null;
            return File.Exists(p) ? SaveLoadResult.Corrupt : SaveLoadResult.Missing;
        }

        public bool SelectSlot(int slot)
        {
            SaveLoadResult r = TryLoad(slot, out CampaignSave s);
            if (r != SaveLoadResult.Ok && r != SaveLoadResult.RecoveredFromBackup) return false;
            Current = s; CurrentSlot = slot;
            return true;
        }

        // ---------------------------------------------------------------- write

        public bool TrySave(CampaignSave save, out string error)
        {
            error = null;
            if (save == null) { error = "null save"; return false; }
            try
            {
                save.lastPlayedUtcTicks = DateTime.UtcNow.Ticks;
                string payload = JsonUtility.ToJson(save);
                var env = new SaveEnvelope { schemaVersion = CurrentSchema, payload = payload, checksum = Checksum(payload) };
                AtomicFile.WriteAllText(PathFor(save.slot), JsonUtility.ToJson(env));
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                PMLog.Exception("Save", $"Saving slot {save.slot} failed", e);
                return false;
            }
        }

        public bool TryCreateNew(int slot, bool confirmedOverwrite, out CampaignSave save, out string error)
        {
            save = null; error = null;
            SlotInfo info = GetSlotInfo(slot);
            if (info.Status != SlotStatus.Empty && !confirmedOverwrite)
            {
                error = $"Slot {slot} is in use ({info.Status}); overwrite needs explicit confirmation.";
                return false;
            }

            long now = DateTime.UtcNow.Ticks;
            var fresh = new CampaignSave { slot = slot, createdUtcTicks = now, lastPlayedUtcTicks = now };
            if (!TrySave(fresh, out error)) return false;

            save = fresh; Current = fresh; CurrentSlot = slot;
            return true;
        }

        public bool Delete(int slot)
        {
            try
            {
                string p = PathFor(slot);
                foreach (string f in new[] { p, p + ".bak", p + ".tmp" })
                    if (File.Exists(f)) File.Delete(f);
                if (CurrentSlot == slot) { Current = null; CurrentSlot = -1; }
                return true;
            }
            catch (Exception e) { PMLog.Exception("Save", "Delete failed", e); return false; }
        }

        // ---------------------------------------------------------------- internals

        private static SaveLoadResult ReadFile(string path, out CampaignSave save)
        {
            save = null;
            if (!File.Exists(path)) return SaveLoadResult.Missing;
            try
            {
                var env = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path));
                if (env == null || string.IsNullOrEmpty(env.payload)) return SaveLoadResult.Corrupt;
                if (env.schemaVersion > CurrentSchema) return SaveLoadResult.NewerVersion;
                if (Checksum(env.payload) != env.checksum) return SaveLoadResult.Corrupt;

                var s = JsonUtility.FromJson<CampaignSave>(env.payload);
                if (s == null) return SaveLoadResult.Corrupt;
                Migrate(s, env.schemaVersion);
                Sanitize(s);
                save = s;
                return SaveLoadResult.Ok;
            }
            catch (Exception e)
            {
                PMLog.Warn("Save", $"Unreadable save '{Path.GetFileName(path)}': {e.Message}");
                return SaveLoadResult.Corrupt;
            }
        }

        private static void Migrate(CampaignSave s, int fromVersion)
        {
            // Schema 1 is the first version. Add stepwise upgrades here: if (fromVersion < 2) { ... }
        }

        private static void Sanitize(CampaignSave s)
        {
            if (s.storyFlags == null) s.storyFlags = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(s.currentRegion)) s.currentRegion = "Prologue";
            if (s.level < 1) s.level = 1;
            if (s.xp < 0) s.xp = 0;
            if (s.playSeconds < 0) s.playSeconds = 0;
        }

        private static string Checksum(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
