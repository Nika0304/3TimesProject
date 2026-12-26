using System;
using System.Collections;
using System.IO;
using System.Linq;
using Google.XR.ARCoreExtensions;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using ThreeTimes.Data;
using ThreeTimes.UI;

namespace ThreeTimes.AR
{
    /// <summary>
    /// Plimbări înregistrate (Meniu → Pentru teste), ca să nu ieșim afară la fiecare test:
    /// „Înregistrează o plimbare” filmează sesiunea AR împreună cu senzorii (GPS, busolă, giroscop) într-un MP4;
    /// „Redă ultima plimbare” dă înregistrarea ARCore-ului în locul camerei, iar aplicația se poartă ca afară
    /// (localizare, clădiri, urme, idei). Rezultatele pot diferi puțin de la o redare la alta; testul final rămâne afară.
    /// Fișierele stau în Android/data/com.threetimes.app/files/plimbari (se pot copia de pe un telefon pe altul prin USB;
    /// se redă cea mai nouă).
    /// </summary>
    public class ArSessionRecorder : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<ArSessionRecorder>() != null) return;
            new GameObject("Plimbări înregistrate").AddComponent<ArSessionRecorder>();
        }

        static string Folder => Path.Combine(Application.persistentDataPath, "plimbari");

        UIRouter router;
        Label recordText, playbackText;
        VisualElement badge;
        Label badgeText;
        ARRecordingManager recorder;
        ARPlaybackManager player;
        bool recording, playing, switching, playbackStarted;

        void Start()
        {
            router = FindFirstObjectByType<UIRouter>();
            var doc = FindFirstObjectByType<UIDocument>();
            var root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return;
            recordText = root.Q<Label>("menu-record-text");
            playbackText = root.Q<Label>("menu-playback-text");
            var rec = root.Q<Button>("menu-record");
            var play = root.Q<Button>("menu-playback");
            if (rec != null) rec.clicked += () => { CloseMenu(root); ToggleRecording(); };
            if (play != null) play.clicked += () => { CloseMenu(root); TogglePlayback(); };

            // Un semn mic sus, cât timp se înregistrează sau se redă (ca să nu uităm că nu e camera live).
            badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.style.position = Position.Absolute;
            badge.style.top = 44;
            badge.style.alignSelf = Align.Center;
            badge.style.left = 0;
            badge.style.right = 0;
            badge.style.alignItems = Align.Center;
            badgeText = new Label { pickingMode = PickingMode.Ignore };
            badgeText.style.backgroundColor = new Color(0.72f, 0.24f, 0.16f, 0.92f);
            badgeText.style.color = Color.white;
            badgeText.style.fontSize = 13;
            badgeText.style.paddingLeft = badgeText.style.paddingRight = 12;
            badgeText.style.paddingTop = badgeText.style.paddingBottom = 5;
            badgeText.style.borderTopLeftRadius = badgeText.style.borderTopRightRadius =
                badgeText.style.borderBottomLeftRadius = badgeText.style.borderBottomRightRadius = 14;
            badge.Add(badgeText);
            root.Add(badge);
            UIRouter.SetVisible(badge, false);
            Refresh();
        }

        static void CloseMenu(VisualElement root)
        {
            var menu = root.Q("screen-menu");
            if (menu != null) UIRouter.SetVisible(menu, false);
        }

        bool Managers()
        {
            if (recorder != null && player != null) return true;
            var ext = FindFirstObjectByType<ARCoreExtensions>(FindObjectsInactive.Include);
            if (ext == null) return false;
            recorder = ext.GetComponent<ARRecordingManager>();
            if (recorder == null) recorder = ext.gameObject.AddComponent<ARRecordingManager>();
            player = ext.GetComponent<ARPlaybackManager>();
            if (player == null) player = ext.gameObject.AddComponent<ARPlaybackManager>();
            return true;
        }

        static ARSession Session() => FindFirstObjectByType<ARSession>();

        void Toast(string text, float seconds = 3.5f) => router?.Toast(text, seconds);

        // ---------------------------------------------------------------- înregistrarea

        void ToggleRecording()
        {
            if (Application.isEditor) { Toast("Plimbările se înregistrează doar pe telefon."); return; }
            if (playing) { Toast("Oprește întâi redarea."); return; }
            if (!Managers()) { Toast("Nu găsesc ARCore în scenă."); return; }
            if (recording) { StopRecording(); return; }

            var session = Session();
            if (session == null || !session.enabled || !session.isActiveAndEnabled)
            {
                Toast("Pornește camera, apoi apasă din nou „Înregistrează o plimbare”.");
                return;
            }
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, $"plimbare-{DateTime.Now:yyyy-MM-dd-HHmm}.mp4");
            var config = ScriptableObject.CreateInstance<ARCoreRecordingConfig>();
            config.Mp4DatasetUri = new Uri(file);
            config.AutoStopOnPause = true;
            var result = recorder.StartRecording(config);
            if (result != RecordingResult.OK)
            {
                Toast($"Înregistrarea n-a pornit ({result}).");
                TestLog.Add($"Plimbare: înregistrarea n-a pornit ({result})");
                return;
            }
            recording = true;
            TestLog.Add("Plimbare: înregistrare pornită, " + Path.GetFileName(file));
            Toast("Se înregistrează. Mergi încet și filmează clădirile; oprești din meniu.", 4.5f);
            Refresh();
        }

        void StopRecording()
        {
            var result = recorder.StopRecording();
            recording = false;
            TestLog.Add($"Plimbare: înregistrare oprită ({result})");
            Toast(result == RecordingResult.OK ? "Plimbarea e salvată. O poți reda acasă din meniu." : $"Oprirea a dat {result}.");
            Refresh();
        }

        // ---------------------------------------------------------------- redarea

        void TogglePlayback()
        {
            if (Application.isEditor) { Toast("Plimbările se redau doar pe telefon."); return; }
            if (switching) return;
            if (recording) { Toast("Oprește întâi înregistrarea."); return; }
            if (!Managers()) { Toast("Nu găsesc ARCore în scenă."); return; }
            if (playing) { StartCoroutine(SetDataset(null)); return; }

            string latest = Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, "*.mp4").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
                : null;
            if (latest == null) { Toast("Încă nu ai nicio plimbare înregistrată."); return; }
            var session = Session();
            if (session == null || !session.isActiveAndEnabled)
            {
                Toast("Pornește camera, apoi apasă din nou „Redă ultima plimbare”.");
                return;
            }
            StartCoroutine(SetDataset(latest));
        }

        /// <summary>Sesiunea se pune pe pauză, primește fișierul (sau null = camera live) și pornește din nou.</summary>
        IEnumerator SetDataset(string file)
        {
            var session = Session();
            if (session == null) yield break;
            switching = true;
            session.enabled = false;
            yield return null;
            var result = player.SetPlaybackDatasetUri(file == null ? null : new Uri(file));
            yield return null;
            session.enabled = true;
            switching = false;
            if (result != PlaybackResult.OK)
            {
                playing = false;
                Toast($"Redarea n-a pornit ({result}).");
                TestLog.Add($"Plimbare: redarea n-a pornit ({result})");
            }
            else
            {
                playing = file != null;
                playbackStarted = false;
                TestLog.Add(playing ? "Plimbare: redare pornită, " + Path.GetFileName(file) : "Plimbare: înapoi la camera live");
                Toast(playing ? "Se redă plimbarea. Aplicația se poartă ca afară; o oprești din meniu."
                              : "Înapoi la camera live.");
            }
            Refresh();
        }

        void Update()
        {
            if (recording && recorder != null && recorder.RecordingStatus != RecordingStatus.OK)
            {
                // AutoStopOnPause: camera oprită sau aplicația trecută în fundal opresc înregistrarea.
                recording = false;
                TestLog.Add($"Plimbare: înregistrarea s-a oprit singură ({recorder.RecordingStatus})");
                Refresh();
            }
            if (playing && !switching && player != null)
            {
                var status = player.PlaybackStatus;
                if (status == PlaybackStatus.OK) playbackStarted = true;
                if (status == PlaybackStatus.FinishedSuccess)
                {
                    Toast("Plimbarea s-a terminat. Înapoi la camera live.");
                    StartCoroutine(SetDataset(null));
                }
                else if (status == PlaybackStatus.IOError || (playbackStarted && status == PlaybackStatus.None))
                {
                    playing = false;
                    TestLog.Add($"Plimbare: redarea s-a oprit ({status})");
                    Refresh();
                }
            }
        }

        void Refresh()
        {
            if (recordText != null) recordText.text = recording ? "Oprește înregistrarea" : "Înregistrează o plimbare";
            if (playbackText != null) playbackText.text = playing ? "Oprește redarea (camera live)" : "Redă ultima plimbare";
            if (badge == null) return;
            UIRouter.SetVisible(badge, recording || playing);
            badgeText.text = recording ? "● Se înregistrează plimbarea" : "▶ Se redă o plimbare, nu e camera live";
        }
    }
}
