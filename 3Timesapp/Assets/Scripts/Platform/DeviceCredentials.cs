using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace ThreeTimes.Platform
{
    /// <summary>
    /// „Continuă cu Google” și parolele salvate (Google Password Manager), prin Android Credential Manager
    /// (Plugins/Android/ThreeTimesCredentials.androidlib, CredentialsBridge.java). Merge doar pe telefon.
    /// Rezultatul vine ca done(kind, a, b), pe firul principal:
    ///   "google" a = tokenul, b = emailul · "password" a = emailul, b = parola · "saved" · "cancelled" · "none" ·
    ///   "error" a = motivul · "unsupported" (în Editor).
    /// </summary>
    public static class DeviceCredentials
    {
        const string Bridge = "com.threetimes.credentials.CredentialsBridge";

        /// <summary>Se poate folosi aici? (doar în aplicația de pe Android)</summary>
        public static bool Supported =>
#if UNITY_ANDROID && !UNITY_EDITOR
            true;
#else
            false;
#endif

        /// <summary>„Continuă cu Google”: fereastra Google cu conturile de pe telefon.</summary>
        public static void SignInWithGoogle(string serverClientId, Action<string, string, string> done) =>
            Call("signInWithGoogle", done, serverClientId);

        /// <summary>
        /// Parola salvată pentru 3Times și emailul dat (doar pentru el; gol = oricare), dacă există („none” altfel, fără
        /// nimic pe ecran).
        /// </summary>
        public static void GetSavedPassword(string email, Action<string, string, string> done) =>
            Call("getSavedPassword", done, email ?? "");

        /// <summary>„Salvezi parola?” după o autentificare reușită.</summary>
        public static void SavePassword(string email, string password, Action<string, string, string> done = null) =>
            Call("savePassword", done, email, password);

        static void Call(string method, Action<string, string, string> done, params object[] args)
        {
            if (!Supported)
            {
                done?.Invoke("unsupported", "", "");
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass(Bridge);
                var all = new object[args.Length + 2];
                all[0] = activity;
                Array.Copy(args, 0, all, 1, args.Length);
                all[all.Length - 1] = new Callback(done);
                bridge.CallStatic(method, all);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[3Times] Credential Manager: {e.Message}");
                done?.Invoke("error", e.Message, "");
            }
#endif
        }

        class Callback : AndroidJavaProxy
        {
            readonly Action<string, string, string> done;

            public Callback(Action<string, string, string> done) : base(Bridge + "$Callback") => this.done = done;

            // Chemat de Java, pe alt fir: rezultatul se mută pe firul principal (Unity).
            public void onResult(string kind, string a, string b) => MainThread.Post(() => done?.Invoke(kind, a, b));
        }
    }

    /// <summary>Rulează pe firul principal (în Update) ce vine de pe alte fire (de exemplu din Java).</summary>
    public class MainThread : MonoBehaviour
    {
        static readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();
        static MainThread instance;

        public static void Post(Action action)
        {
            if (action != null) queue.Enqueue(action);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (instance != null) return;
            var go = new GameObject("MainThread") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MainThread>();
        }

        void Update()
        {
            while (queue.TryDequeue(out var action))
            {
                try { action(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
