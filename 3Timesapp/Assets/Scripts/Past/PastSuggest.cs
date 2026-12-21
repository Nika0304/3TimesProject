using ThreeTimes.Data;
using ThreeTimes.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.Past
{
    /// <summary>
    /// „Propune ceva pentru Trecut” (meniu): utilizatorul scrie o poveste, o greșeală observată sau ce lipsește.
    /// Sugestia pleacă la server cu locul și anul ultimei notițe și apare în admin, la „Trecut → Sugestii”.
    /// Se pornește singur la încărcarea scenei.
    /// </summary>
    public class PastSuggest : MonoBehaviour
    {
        PastEra era;
        PastManager past;
        UIRouter router;
        VisualElement root, panel;
        Label placeLabel;
        TextField field;
        Button send;
        string place;
        int year;
        bool sending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<PastSuggest>() != null) return;
            new GameObject("Sugestii pentru Trecut").AddComponent<PastSuggest>();
        }

        void Start()
        {
            era = FindFirstObjectByType<PastEra>();
            past = FindFirstObjectByType<PastManager>();
            router = FindFirstObjectByType<UIRouter>();
            var doc = FindFirstObjectByType<UIDocument>();
            root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return;
            panel = root.Q("suggest-panel");
            placeLabel = root.Q<Label>("suggest-place");
            field = root.Q<TextField>("suggest-text");
            send = root.Q<Button>("suggest-send");
            var menuItem = root.Q<Button>("menu-suggest");
            if (menuItem != null) menuItem.clicked += () =>
            {
                var menu = root.Q("screen-menu");
                if (menu != null) UIRouter.SetVisible(menu, false);
                Open();
            };
            var cancel = root.Q<Button>("suggest-cancel");
            if (cancel != null) cancel.clicked += Close;
            if (send != null) send.clicked += Send;
        }

        void Open()
        {
            if (panel == null) return;
            // Despre ce: ultima clădire sau ultimul moment arătat în Trecut; altfel, Trecutul în general.
            bool inPast = (past != null && past.Active) || PastPlaces.Any;
            if (inPast && era != null && !string.IsNullOrEmpty(era.LastNoteTitle))
            {
                place = era.LastNoteTitle;
                year = era.LastNoteYear;
            }
            else
            {
                place = null;
                year = inPast && era != null ? era.Year : 0;
            }
            if (placeLabel != null)
                placeLabel.text = place != null
                    ? $"Despre: {place}, {year}. Poți scrie și despre altceva din Trecut."
                    : "Despre Trecutul Pieței Victoriei: o clădire, un an, o poveste.";
            UIRouter.SetVisible(panel, true);
            field?.Focus();
        }

        void Close()
        {
            if (panel != null) UIRouter.SetVisible(panel, false);
        }

        void Send()
        {
            if (sending || field == null) return;
            var text = (field.value ?? "").Trim();
            if (text.Length == 0)
            {
                Toast("Scrie mai întâi sugestia.", 2.5f);
                return;
            }
            sending = true;
            if (send != null) send.SetEnabled(false);
            StartCoroutine(PastContent.SendSuggestion(place, year, text, error =>
            {
                sending = false;
                if (send != null) send.SetEnabled(true);
                if (error != null)
                {
                    Toast("Sugestia nu a plecat: " + error, 4f);
                    return;
                }
                field.value = "";
                Close();
                TestLog.Add("Sugestie trimisă" + (place != null ? $" ({place}, {year})" : ""));
                Toast("Mulțumim! Echipa 3Times îți citește sugestia.", 3f);
            }));
        }

        void Toast(string message, float seconds)
        {
            if (router != null) router.Toast(message, seconds);
            else Debug.Log("[3Times] " + message);
        }
    }
}
