using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ThreeTimes.EditorTools
{
    /// <summary>
    /// Cheia comună de semnare, fără să scriem parola în Publishing Settings la fiecare pornire.
    /// Cheia stă în 3Timesapp/Keystore/3times.keystore, iar parolele în 3Timesapp/Keystore/semnare.txt
    /// (amândouă ignorate de Git; vezi semnare.example.txt). La pornirea Unity și înainte de fiecare build
    /// setăm cheia și parolele din fișier. Dacă lipsesc, build-ul folosește cheia de debug a laptopului.
    /// </summary>
    [InitializeOnLoad]
    public class AndroidSigning : IPreprocessBuildWithReport
    {
        const string KeystoreRelative = "Keystore/3times.keystore";
        const string SecretsRelative = "Keystore/semnare.txt";

        static AndroidSigning() => EditorApplication.delayCall += () => Apply(false);

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android) Apply(true);
        }

        static void Apply(bool building)
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            string keystore = Path.Combine(root, KeystoreRelative);
            string secrets = Path.Combine(root, SecretsRelative);

            if (!File.Exists(keystore) || !File.Exists(secrets))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                if (building)
                    Debug.LogWarning("[3Times] Lipsește " + KeystoreRelative + " sau " + SecretsRelative +
                                     ": build-ul e semnat cu cheia de debug a acestui laptop.");
                return;
            }

            var values = Read(secrets);
            values.TryGetValue("parola", out string pass);
            values.TryGetValue("alias", out string alias);
            if (!values.TryGetValue("parola_alias", out string aliasPass) || aliasPass.Length == 0) aliasPass = pass;

            if (string.IsNullOrEmpty(pass) || string.IsNullOrEmpty(alias))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.LogWarning("[3Times] " + SecretsRelative + " trebuie să aibă rândurile parola=… și alias=…");
                return;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = KeystoreRelative;
            PlayerSettings.Android.keystorePass = pass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = aliasPass;
            if (building) Debug.Log("[3Times] Build semnat cu cheia comună (" + alias + ").");
        }

        static Dictionary<string, string> Read(string path)
        {
            var map = new Dictionary<string, string>();
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return map;
        }
    }
}
