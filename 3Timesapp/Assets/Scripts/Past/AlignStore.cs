using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Corecturile de aliniere: pentru fiecare clădire, cât a fost mutată (x, y, z, în metri, în cadrul ancorei ei) și
    /// rotită (w, în grade, în jurul verticalei).
    ///  - corectura comună vine din admin (PastContent, „Alinierea comună”) și e punctul de pornire pe toate telefoanele;
    ///  - corectura făcută pe acest telefon (PastAlign) o înlocuiește și se ține minte aici (PlayerPrefs).
    /// „De la zero” șterge corectura telefonului, deci clădirea revine la cea comună (sau la poziția GPS).
    /// Cheile: „Opera”, numele palatelor („Palatul Weiss”...), „Catedrala”.
    /// </summary>
    public static class AlignStore
    {
        const string Prefix = "3times.align.";
        static readonly Dictionary<string, Vector4> local = new Dictionary<string, Vector4>();
        static readonly HashSet<string> loaded = new HashSet<string>();
        static readonly HashSet<string> cleared = new HashSet<string>();
        static readonly Dictionary<string, Vector4> server = new Dictionary<string, Vector4>();

        public static Vector4 Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return Vector4.zero;
            Load(id);
            if (local.TryGetValue(id, out var v)) return v;
            return server.TryGetValue(id, out var s) ? s : Vector4.zero;
        }

        /// <summary>Are telefonul o corectură a lui pentru clădire?</summary>
        public static bool HasLocal(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            Load(id);
            return local.ContainsKey(id);
        }

        static void Load(string id)
        {
            if (!loaded.Add(id)) return;
            var parts = PlayerPrefs.GetString(Prefix + id, "").Split(';');
            if (parts.Length != 4) return;
            var c = CultureInfo.InvariantCulture;
            var v = Vector4.zero;
            float.TryParse(parts[0], NumberStyles.Float, c, out v.x);
            float.TryParse(parts[1], NumberStyles.Float, c, out v.y);
            float.TryParse(parts[2], NumberStyles.Float, c, out v.z);
            float.TryParse(parts[3], NumberStyles.Float, c, out v.w);
            local[id] = v;
        }

        public static void Set(string id, Vector4 v)
        {
            if (string.IsNullOrEmpty(id)) return;
            loaded.Add(id);
            local[id] = v;
            cleared.Remove(id);
        }

        /// <summary>Renunță la corectura telefonului (rămâne cea comună, dacă există).</summary>
        public static void ClearLocal(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            loaded.Add(id);
            local.Remove(id);
            cleared.Add(id);
        }

        public static void SetServer(string id, Vector4 v)
        {
            if (!string.IsNullOrEmpty(id)) server[id] = v;
        }

        public static void ClearServer() => server.Clear();

        /// <summary>Scrie corecturile telefonului (la „Gata”).</summary>
        public static void Save()
        {
            var c = CultureInfo.InvariantCulture;
            foreach (var id in cleared) PlayerPrefs.DeleteKey(Prefix + id);
            cleared.Clear();
            foreach (var pair in local)
                PlayerPrefs.SetString(Prefix + pair.Key,
                    string.Format(c, "{0:0.###};{1:0.###};{2:0.###};{3:0.##}", pair.Value.x, pair.Value.y, pair.Value.z, pair.Value.w));
            PlayerPrefs.Save();
        }
    }
}
