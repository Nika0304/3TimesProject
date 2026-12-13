using ThreeTimes.Data;
using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Vocea ghidului. Întâi caută povestea înregistrată dinainte (Resources/Guide/*.wav, generate cu
    /// tools/ghid_vocal/genereaza_ghid.py): sună la fel pe orice telefon și merge fără nicio voce instalată.
    /// Dacă lipsește înregistrarea, citește textul cu „Text în vorbire” al telefonului (Android TextToSpeech, română).
    /// În Editor, înregistrările se aud; textele fără înregistrare apar în Console.
    /// </summary>
    public class GuideVoice : MonoBehaviour
    {
        public enum VoiceState { Starting, Ready, NoRomanian, Unavailable }

        public static GuideVoice Instance { get; private set; }

        public VoiceState State { get; private set; } = VoiceState.Starting;

        [Tooltip("Viteza vorbirii (1 = normal)")]
        [SerializeField] float rate = 0.93f;
        [Tooltip("Tonul vocii (1 = normal)")]
        [SerializeField] float pitch = 0.97f;

        float editorEndsAt;
        AudioSource player;
        readonly System.Collections.Generic.Queue<AudioClip> clips = new System.Collections.Generic.Queue<AudioClip>();

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject tts;
        volatile int initStatus = int.MinValue;

        class InitListener : AndroidJavaProxy
        {
            readonly GuideVoice owner;
            public InitListener(GuideVoice owner) : base("android.speech.tts.TextToSpeech$OnInitListener") { this.owner = owner; }
            // Vine pe firul Android: doar notăm rezultatul, restul se face în Update, pe firul Unity.
            public void onInit(int status) { owner.initStatus = status; }
        }
#endif

        void Awake()
        {
            Instance = this;
            player = gameObject.AddComponent<AudioSource>();
            player.playOnAwake = false;
            player.spatialBlend = 0f;
            player.volume = 1f;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, new InitListener(this));
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[3Times] Ghidul vocal: TextToSpeech indisponibil: " + e.Message);
                State = VoiceState.Unavailable;
            }
#else
            State = VoiceState.Ready;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void Update()
        {
            if (initStatus == int.MinValue) return;
            int status = initStatus;
            initStatus = int.MinValue;
            if (status != 0) { State = VoiceState.Unavailable; return; }   // TextToSpeech.SUCCESS = 0
            try
            {
                using (var locale = new AndroidJavaObject("java.util.Locale", "ro", "RO"))
                {
                    int result = tts.Call<int>("setLanguage", locale);
                    // LANG_MISSING_DATA = -1, LANG_NOT_SUPPORTED = -2
                    State = result < 0 ? VoiceState.NoRomanian : VoiceState.Ready;
                }
                tts.Call<int>("setSpeechRate", rate);
                tts.Call<int>("setPitch", pitch);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[3Times] Ghidul vocal: " + e.Message);
                State = VoiceState.Unavailable;
            }
            TestLog.Add($"Ghidul vocal: {State}");
        }
#endif

        void LateUpdate()
        {
            if (!player.isPlaying && clips.Count > 0)
            {
                player.clip = clips.Dequeue();
                player.Play();
            }
        }

        /// <summary>Povestea înregistrată, dacă există toate fișierele ei; altfel vocea telefonului.</summary>
        public void Tell(GuideTexts.Story story)
        {
            Stop();
            if (story.Clips != null && story.Clips.Length > 0)
            {
                var found = new System.Collections.Generic.List<AudioClip>();
                foreach (var name in story.Clips)
                {
                    var clip = Resources.Load<AudioClip>("Guide/" + name);
                    if (clip == null) { found = null; break; }
                    found.Add(clip);
                }
                if (found != null)
                {
                    foreach (var c in found) clips.Enqueue(c);
                    LateUpdate();
                    return;
                }
            }
            Speak(story.Text);
        }

        /// <summary>Există povești înregistrate în aplicație (atunci nu e nevoie de vocea telefonului).</summary>
        public static bool HasRecordings => Resources.Load<AudioClip>("Guide/Opera1900") != null;

        /// <summary>Vorbește acum (oprește ce spunea înainte).</summary>
        public void Speak(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (tts == null || State != VoiceState.Ready) return;
            try
            {
                using (var parameters = new AndroidJavaObject("android.os.Bundle"))
                    tts.Call<int>("speak", text, 0, parameters, "ghid");   // QUEUE_FLUSH = 0
            }
            catch (System.Exception e) { Debug.LogWarning("[3Times] Ghidul vocal: " + e.Message); }
#else
            Debug.Log("[3Times] Ghidul spune: " + text);
            editorEndsAt = Time.realtimeSinceStartup + text.Split(' ').Length / 2.6f;
#endif
        }

        public void Stop()
        {
            clips.Clear();
            if (player != null) player.Stop();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (tts != null) { try { tts.Call<int>("stop"); } catch (System.Exception) { } }
#else
            editorEndsAt = 0f;
#endif
        }

        public bool Speaking
        {
            get
            {
                if (player != null && (player.isPlaying || clips.Count > 0)) return true;
#if UNITY_ANDROID && !UNITY_EDITOR
                if (tts == null || State != VoiceState.Ready) return false;
                try { return tts.Call<bool>("isSpeaking"); } catch (System.Exception) { return false; }
#else
                return Time.realtimeSinceStartup < editorEndsAt;
#endif
            }
        }

        /// <summary>Deschide instalarea vocilor din telefon (pentru limba română).</summary>
        public void OpenVoiceInstall()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.speech.tts.engine.INSTALL_TTS_DATA"))
                    activity.Call("startActivity", intent);
            }
            catch (System.Exception e) { Debug.LogWarning("[3Times] Ghidul vocal: " + e.Message); }
#endif
        }

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (tts != null)
            {
                try { tts.Call("shutdown"); } catch (System.Exception) { }
                tts.Dispose();
                tts = null;
            }
#endif
            if (Instance == this) Instance = null;
        }
    }
}
