using System;
using System.IO;
using UnityEngine;

namespace LineFour.Horror
{
    [Serializable]
    internal sealed class HorrorCheckpoint
    {
        public const int Format = 1;
        public int version = Format;
        public int stage, events, flags, playerMode;
        public bool radio, doors;
        public float distance, battery, power, time;
        public Vector3 playerOffset;
        public int[] inventory;

        internal static string FileName => Path.Combine(Application.persistentDataPath, "TunnelHorror", "chapter-01.json");

        internal static HorrorCheckpoint Read(float end)
        {
            try
            {
                if (!File.Exists(FileName) || new FileInfo(FileName).Length > 16384) return null;
                var data = JsonUtility.FromJson<HorrorCheckpoint>(File.ReadAllText(FileName));
                if (data == null || data.version != Format || data.stage < 0 || data.stage > (int)ChapterStage.Complete ||
                    data.playerMode < (int)PlayerMode.Cab || data.playerMode > (int)PlayerMode.Tunnel ||
                    !float.IsFinite(data.distance) || data.distance < 205 || data.distance > end ||
                    !float.IsFinite(data.battery) || data.battery < 0 || data.battery > 1 ||
                    !float.IsFinite(data.power) || data.power < 0 || data.power > 1 ||
                    !float.IsFinite(data.time) || data.time < 0 || data.time > 86400 ||
                    !float.IsFinite(data.playerOffset.sqrMagnitude) || data.playerOffset.sqrMagnitude > 207 * 207 ||
                    data.inventory == null || data.inventory.Length > Inventory.Capacity) return null;
                foreach (int id in data.inventory) if (!Enum.IsDefined(typeof(ItemKind), id)) return null;
                return data;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        internal bool Write()
        {
            try
            {
                string path = FileName;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".tmp";
                if (File.Exists(temporary)) File.Delete(temporary);
                File.WriteAllText(temporary, JsonUtility.ToJson(this, true));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (IOException error) { Debug.LogWarning(error.Message); return false; }
            catch (UnauthorizedAccessException error) { Debug.LogWarning(error.Message); return false; }
        }

        internal static void Erase()
        {
            try { File.Delete(FileName); }
            catch (IOException error) { Debug.LogWarning(error.Message); }
            catch (UnauthorizedAccessException error) { Debug.LogWarning(error.Message); }
        }
    }
}
