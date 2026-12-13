#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace ThreeTimes.EditorTools
{
    /// <summary>
    /// Ghidul vocal folosește „Text în vorbire” al telefonului. De la Android 11, o aplicație vede motorul de voce
    /// doar dacă îl declară în manifest (&lt;queries&gt;); altfel vocea nu pornește. Adăugăm declarația automat la
    /// fiecare build, în manifestul generat de Unity (nu e nevoie de un manifest scris de mână).
    /// </summary>
    public class AndroidTtsQueries : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 10;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) { Debug.LogWarning("[3Times] Nu găsesc manifestul: " + manifest); return; }
            string xml = File.ReadAllText(manifest);
            if (xml.Contains("android.intent.action.TTS_SERVICE")) return;
            const string queries =
                "  <queries>\n" +
                "    <intent>\n" +
                "      <action android:name=\"android.intent.action.TTS_SERVICE\" />\n" +
                "    </intent>\n" +
                "  </queries>\n";
            int at = xml.LastIndexOf("</manifest>", System.StringComparison.Ordinal);
            if (at < 0) return;
            File.WriteAllText(manifest, xml.Insert(at, queries));
            Debug.Log("[3Times] Ghidul vocal: am adăugat <queries> pentru TTS în manifest.");
        }
    }
}
#endif
