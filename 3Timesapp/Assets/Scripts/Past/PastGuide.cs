using ThreeTimes.Data;
using ThreeTimes.UI;
using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Ghidul vocal din Trecut. „Ascultă ghidul” îl pornește: întâi povestea locului unde ești (Opera din 1900 sau
    /// clădirea la care te uiți), apoi, cât rămâne pornit, povestește fiecare clădire și fiecare moment al Catedralei
    /// pe măsură ce apar. „Oprește ghidul” îl oprește. Piața se aude mai încet cât vorbește (PastAmbience).
    ///
    /// Se pornește singur la încărcarea scenei (nu trebuie adăugat nimic în scenă).
    /// </summary>
    public class PastGuide : MonoBehaviour
    {
        MainScreenView mainView;
        PastEra era;
        PastManager past;
        UIRouter router;
        GuideVoice voice;
        bool on;
        bool installOffered;
        GuideTexts.Story? pending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<PastGuide>() != null) return;
            var go = new GameObject("Ghidul vocal");
            go.AddComponent<GuideVoice>();
            go.AddComponent<PastGuide>();
        }

        void Start()
        {
            voice = GetComponent<GuideVoice>();
            mainView = FindFirstObjectByType<MainScreenView>();
            era = FindFirstObjectByType<PastEra>();
            past = FindFirstObjectByType<PastManager>();
            router = FindFirstObjectByType<UIRouter>();
            if (mainView != null) mainView.GuideRequested += Toggle;
            if (era != null)
            {
                era.NoteShown += OnNote;
                era.HoldMoments = () => on && (voice.Speaking || pending.HasValue);
            }
        }

        void OnDestroy()
        {
            if (mainView != null) mainView.GuideRequested -= Toggle;
            if (era != null)
            {
                era.NoteShown -= OnNote;
                era.HoldMoments = null;
            }
        }

        void Toggle()
        {
            if (on) { TurnOff(); return; }

            switch (GuideVoice.HasRecordings ? GuideVoice.VoiceState.Ready : voice.State)
            {
                case GuideVoice.VoiceState.Starting:
                    Toast("Vocea ghidului se pregătește. Încearcă din nou peste o clipă.");
                    return;
                case GuideVoice.VoiceState.Unavailable:
                    Toast("Telefonul nu are un motor de voce („Text în vorbire”). Ghidul nu poate vorbi.");
                    return;
                case GuideVoice.VoiceState.NoRomanian:
                    if (!installOffered)
                    {
                        installOffered = true;
                        Toast("Telefonul nu are vocea în română. Instalează „Română” în setările deschise acum.", 5f);
                        voice.OpenVoiceInstall();
                    }
                    else Toast("Vocea română nu e încă instalată. După instalare, repornește aplicația.", 4f);
                    return;
            }

            on = true;
            if (mainView != null) mainView.SetGuideActive(true);
            TestLog.Add("Ghidul vocal: pornit");
            pending = null;
            voice.Tell(CurrentStory());
        }

        void TurnOff()
        {
            on = false;
            pending = null;
            voice.Stop();
            if (mainView != null) mainView.SetGuideActive(false);
            TestLog.Add("Ghidul vocal: oprit");
        }

        /// <summary>Povestea locului unde ești acum: ultima notiță arătată, altfel Opera din 1900.</summary>
        GuideTexts.Story CurrentStory()
        {
            if (era != null && !string.IsNullOrEmpty(era.LastNoteTitle) && (era.Year == era.LastNoteYear || PastPlaces.Any))
                return GuideTexts.WithAdminTexts(
                    GuideTexts.For(era.LastNoteTitle, era.LastNoteYear, era.LastNoteText, era.LastNoteWithOpera1920));
            return GuideTexts.WithAdminTexts(GuideTexts.Intro);
        }

        void OnNote(string title, int year, string text)
        {
            if (!on) return;
            var story = GuideTexts.WithAdminTexts(
                GuideTexts.For(title, year, text, era != null && era.LastNoteWithOpera1920));
            // Momentele Catedralei vin unul după altul: nu tăiem povestea începută, o punem la rând.
            if (voice.Speaking && title == "Catedrala Mitropolitană") pending = story;
            else
            {
                pending = null;
                voice.Tell(story);
            }
        }

        void Update()
        {
            if (!on) return;
            // Ieșind din Trecut, ghidul tace.
            if (past != null && !past.Active && !PastPlaces.Any) { TurnOff(); return; }
            if (pending.HasValue && !voice.Speaking)
            {
                voice.Tell(pending.Value);
                pending = null;
            }
        }

        void Toast(string message, float seconds = 3.5f)
        {
            if (router != null) router.Toast(message, seconds);
            else Debug.Log("[3Times] " + message);
        }
    }
}
