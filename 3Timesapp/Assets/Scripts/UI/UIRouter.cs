using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ThreeTimes.AR;
using ThreeTimes.Core;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Arată ecranul potrivit stării aplicației, ține zona sigură (notch, bara de jos)
    /// și afișează mesajele scurte (toast). Tot UI-ul e într-un singur App.uxml.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class UIRouter : MonoBehaviour
    {
        [Tooltip("Marginea de bază a ecranelor, în px de machetă (peste ea se adaugă zona sigură).")]
        [SerializeField] float basePadding = 20f;

        /// <summary>În Editor (simulare) arătăm o ilustrație a pieței în locul imaginii camerei.</summary>
        public bool Simulated { get; set; }

        /// <summary>Camera AR e pornită. Când e oprită, în spatele ecranului principal apare fundalul ilustrat.</summary>
        public bool CameraOn
        {
            get => cameraOn;
            set { cameraOn = value; UpdateBackdrop(); }
        }

        bool cameraOn;
        AppState currentState;

        public VisualElement Root { get; private set; }

        public event Action OnboardingContinue;
        public event Action LocalizingRetry;
        public event Action LocalizingContinue;
        public event Action LocalizingCancel;
        public event Action ErrorPrimary;
        public event Action ErrorSecondary;

        readonly Dictionary<AppState, VisualElement> screens = new Dictionary<AppState, VisualElement>();
        readonly List<VisualElement> overlays = new List<VisualElement>();
        readonly List<VisualElement> spinners = new List<VisualElement>();

        Label checkingStatus, localizingAccuracy, errorTitle, errorMessage, toast;
        VisualElement localizingTimeout, backdrop;
        Button errorPrimary, errorSecondary;
        IVisualElementScheduledItem toastHide;

        Rect lastSafeArea;
        Vector2 lastPanelSize;
        float spinnerAngle;
        // Nu se serializează: după o recompilare în Play, Init() trebuie să ruleze din nou.
        [System.NonSerialized] bool initialized;

        public void Init()
        {
            if (initialized) return;
            initialized = true;

            Root = GetComponent<UIDocument>().rootVisualElement;
            // Pe telefon se scrie direct în câmp, fără bara albă cu „OK” de deasupra tastaturii (decis 23 dec).
            // Pe Android, Unity o ascunde sigur la câmpurile cu un rând; la cele cu mai multe rânduri poate rămâne.
            Root.Query<TextField>().ForEach(field =>
            {
                field.hideMobileInput = true;
                // Atingerea pune cursorul unde atingi, fără să selecteze tot textul (23 dec).
                field.selectAllOnFocus = false;
                field.selectAllOnMouseUp = false;
                // Câmpul activ urcă deasupra tastaturii (după atingere, nu după ce „spune” Unity despre tastatură).
                field.RegisterCallback<FocusInEvent>(_ => OnFieldFocus(field));
                field.RegisterCallback<FocusOutEvent>(_ => OnFieldBlur(field));
            });
            // Barele de scroll nu se văd nicăieri; se derulează la fel cu degetul (decis 23 dec).
            Root.Query<ScrollView>().ForEach(view =>
            {
                view.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                view.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            });

            screens[AppState.Splash] = Root.Q("screen-splash");
            screens[AppState.Onboarding] = Root.Q("screen-onboarding");
            screens[AppState.Checking] = Root.Q("screen-checking");
            screens[AppState.Localizing] = Root.Q("screen-localizing");
            screens[AppState.Error] = Root.Q("screen-error");
            screens[AppState.Main] = Root.Q("screen-main");
            overlays.Add(Root.Q("screen-menu"));
            overlays.Add(Root.Q("screen-about"));
            overlays.Add(Root.Q("screen-account"));
            overlays.Add(Root.Q("screen-log"));
            overlays.Add(Root.Q("screen-notifications"));

            checkingStatus = Root.Q<Label>("checking-status");
            localizingAccuracy = Root.Q<Label>("localizing-accuracy");
            localizingTimeout = Root.Q("localizing-timeout");
            errorTitle = Root.Q<Label>("error-title");
            errorMessage = Root.Q<Label>("error-message");
            errorPrimary = Root.Q<Button>("error-primary");
            errorSecondary = Root.Q<Button>("error-secondary");
            toast = Root.Q<Label>("toast");
            backdrop = Root.Q("editor-backdrop");

            spinners.Add(Root.Q("checking-spinner"));
            spinners.Add(Root.Q("localizing-spinner"));

            Root.Q<Button>("onboarding-continue").clicked += () => OnboardingContinue?.Invoke();
            Root.Q<Button>("localizing-retry").clicked += () => LocalizingRetry?.Invoke();
            Root.Q<Button>("localizing-continue").clicked += () => LocalizingContinue?.Invoke();
            Root.Q<Button>("localizing-cancel").clicked += () => LocalizingCancel?.Invoke();
            errorPrimary.clicked += () => ErrorPrimary?.Invoke();
            errorSecondary.clicked += () => ErrorSecondary?.Invoke();

            // Rotim indicatoarele de încărcare.
            Root.schedule.Execute(RotateSpinners).Every(16);
        }

        // ---------------------------------------------------------------- ecrane

        public void Show(AppState state)
        {
            foreach (var pair in screens)
            {
                bool show = pair.Key == state;
                if (show && pair.Value.ClassListContains("hidden")) FadeIn(pair.Value);
                SetVisible(pair.Value, show);
            }
            foreach (var overlay in overlays)
                SetVisible(overlay, false);
            currentState = state;
            UpdateBackdrop();
        }

        void UpdateBackdrop()
        {
            bool main = currentState == AppState.Main && (!cameraOn || Simulated);
            bool localizing = currentState == AppState.Localizing && Simulated;
            SetVisible(backdrop, main || localizing);
        }

        // ---------------------------------------------------------------- animații

        /// <summary>Ecranul apare cu o estompare scurtă (vezi .screen--enter în App.uss).</summary>
        void FadeIn(VisualElement screen)
        {
            screen.AddToClassList("screen--enter");
            screen.schedule.Execute(() => screen.RemoveFromClassList("screen--enter")).StartingIn(30);
        }

        /// <summary>
        /// Animația de pornire: logo, „Un loc.”, „Trei timpuri.”, apoi linia cursorului se desenează
        /// și butonul lui alunecă din trecut în prezent. Întoarce durata totală, în secunde.
        /// </summary>
        public float PlaySplash()
        {
            var logo = Root.Q("splash-logo");
            var line1 = Root.Q("splash-line1");
            var line2 = Root.Q("splash-line2");
            var track = Root.Q("splash-track");
            var knob = Root.Q("splash-knob");

            // Pornim din starea inițială (util și dacă splash-ul rulează a doua oară).
            logo.AddToClassList("intro");
            line1.AddToClassList("intro");
            line2.AddToClassList("intro");
            track.AddToClassList("splash-track--hidden");
            knob.AddToClassList("fade-hidden");
            knob.EnableInClassList("knob--past", true);
            knob.EnableInClassList("knob--present", false);
            knob.style.left = Length.Percent(0);

            Later(60, () => logo.RemoveFromClassList("intro"));
            Later(500, () => line1.RemoveFromClassList("intro"));
            Later(850, () => line2.RemoveFromClassList("intro"));
            Later(1250, () =>
            {
                track.RemoveFromClassList("splash-track--hidden");
                knob.RemoveFromClassList("fade-hidden");
            });
            Later(1500, () =>
            {
                knob.style.left = Length.Percent(50);
                knob.EnableInClassList("knob--past", false);
                knob.EnableInClassList("knob--present", true);
            });
            return 3.4f;
        }

        /// <summary>Pe ecranul de pornire, cele trei moduri apar pe rând: trecut, prezent, viitor.</summary>
        public void PlayOnboardingIntro()
        {
            string[] names = { "intro-past", "intro-present", "intro-future", "onboarding-continue" };
            for (int i = 0; i < names.Length; i++)
            {
                var e = Root.Q(names[i]);
                if (e == null) continue;
                e.AddToClassList("intro");
                Later(250 + i * 160, () => e.RemoveFromClassList("intro"));
            }
        }

        void Later(long ms, System.Action action) => Root.schedule.Execute(action).StartingIn(ms);

        // ---------------------------------------------------------------- texte

        public void SetCheckingStatus(string text) => checkingStatus.text = text;

        public void SetLocalizingTimedOut(bool timedOut) => SetVisible(localizingTimeout, timedOut);

        public void SetLocalizingAccuracy(GeoFix? fix)
        {
            localizingAccuracy.text = fix.HasValue
                ? $"Precizie: ±{fix.Value.HorizontalAccuracy:0} m poziție · ±{fix.Value.YawAccuracy:0}° orientare"
                : "Precizie: încă nu avem semnal";
        }

        public void ShowError(ErrorInfo info)
        {
            errorTitle.text = info.Title;
            errorMessage.text = info.Message;
            errorPrimary.text = info.PrimaryLabel;
            SetVisible(errorSecondary, !string.IsNullOrEmpty(info.SecondaryLabel));
            if (!string.IsNullOrEmpty(info.SecondaryLabel)) errorSecondary.text = info.SecondaryLabel;
        }

        public void Toast(string message, float seconds = 2.5f)
        {
            toast.text = message;
            SetVisible(toast, true);
            toastHide?.Pause();
            toastHide = toast.schedule.Execute(() => SetVisible(toast, false))
                                      .StartingIn((long)(seconds * 1000));
        }

        /// <summary>Ascunde imediat mesajul de jos (de ex. înainte de a salva o carte poștală din ecran).</summary>
        public void HideToast()
        {
            toastHide?.Pause();
            SetVisible(toast, false);
        }

        public static void SetVisible(VisualElement element, bool visible)
        {
            if (element != null) element.EnableInClassList("hidden", !visible);
        }

        // ---------------------------------------------------------------- zona sigură

        // Tastatura telefonului (decis 23 dec):
        //  - când atingi un câmp, aplicația presupune că se deschide tastatura și aduce câmpul deasupra ei: zona care
        //    se derulează primește spațiu jos și se derulează singură; o foaie fără derulare (Orașul visat, Propune)
        //    urcă. Când ieși din câmp, totul revine. (Nu ne bazăm pe TouchScreenKeyboard.visible: cu scrierea direct
        //    în câmp, pe unele telefoane răspunde mereu „nu”.)
        //  - dacă Unity spune totuși că tastatura s-a închis (Înapoi, trasă în jos, „Done”), câmpul se dezactivează,
        //    ca la următoarea atingere tastatura să se deschidă din nou.
        bool keyboardWasOpen;
        float keyboardClosedAt = -1f;
        TextField activeField;
        float adjustUntil, resetAt = -1f, logAt = -1f, focusedAt;
        float lastKeyboard = -1f;
        VisualElement keyboardPadded, keyboardShifted;
        StyleLength paddedOriginal;

        void OnFieldFocus(TextField field)
        {
            if (!Application.isMobilePlatform) return;
            activeField = field;
            resetAt = -1f;
            focusedAt = Time.unscaledTime;
            lastKeyboard = -1f;
            ThreeTimes.Platform.AndroidKeyboard.Burst();
            // Tastatura apare în câteva zecimi de secundă: o clipă aducem câmpul deasupra ei, apoi derulezi liber.
            adjustUntil = Time.unscaledTime + 0.8f;
            logAt = Time.unscaledTime + 0.5f;
        }

        void OnFieldBlur(TextField field)
        {
            if (!Application.isMobilePlatform || activeField != field) return;
            activeField = null;
            // Puțin mai târziu: dacă treci direct în alt câmp, nu coborâm ecranul degeaba.
            resetAt = Time.unscaledTime + 0.15f;
        }

        void WatchKeyboard()
        {
            if (!Application.isMobilePlatform) return;
            float now = Time.unscaledTime;

            if (activeField != null)
            {
                // Tastatura își schimbă înălțimea (apare animat, apare bara de sugestii): ajustăm din nou.
                float keyboard = KeyboardFraction();
                if (keyboard > 0f && Mathf.Abs(keyboard - lastKeyboard) > 0.01f)
                {
                    lastKeyboard = keyboard;
                    adjustUntil = Mathf.Max(adjustUntil, now + 0.3f);
                }
                if (now < adjustUntil) KeepFieldAboveKeyboard(activeField);
            }
            if (resetAt > 0f && now >= resetAt)
            {
                resetAt = -1f;
                if (activeField == null) ResetKeyboardSpace();
            }
            if (logAt > 0f && now >= logAt)
            {
                // În Jurnal de test: ce spune telefonul despre tastatură (ca să nu ghicim dacă ceva nu merge).
                logAt = -1f;
                float native = ThreeTimes.Platform.AndroidKeyboard.Fraction;
                ThreeTimes.Data.TestLog.Add($"Tastatura: Android {(native < 0f ? "nu răspunde" : $"{native * 100f:0}% din ecran")}, " +
                                            $"Unity {TouchScreenKeyboard.area.height:0} px din {Screen.height}");
            }

            if (activeField == null && !keyboardWasOpen) return;
            // Dacă tastatura e deschisă: întâi întrebăm Android (pe Samsung, TouchScreenKeyboard.visible rămâne
            // „deschisă” și după ce o închizi cu săgeata în jos, deci câmpul nu se dezactiva și nu se mai redeschidea).
            float nativeNow = ThreeTimes.Platform.AndroidKeyboard.Fraction;
            bool open = nativeNow >= 0f ? nativeNow > 0.05f : TouchScreenKeyboard.visible;
            if (open)
            {
                keyboardWasOpen = true;
                keyboardClosedAt = -1f;
                return;
            }
            if (!keyboardWasOpen) return;
            // Așteptăm o clipă: la trecerea de la un câmp la altul tastatura poate „clipi” închisă.
            if (keyboardClosedAt < 0f) keyboardClosedAt = now;
            if (now - keyboardClosedAt < 0.3f) return;
            keyboardWasOpen = false;
            keyboardClosedAt = -1f;
            activeField?.Blur();
        }

        /// <summary>Câmpul activ, deasupra tastaturii (cu 16 unități libere sub el).</summary>
        void KeepFieldAboveKeyboard(TextField field)
        {
            float panelHeight = Root.layout.height;
            if (field == null || float.IsNaN(panelHeight) || panelHeight <= 0f || Screen.height <= 0) return;

            float fraction = KeyboardFraction();
            if (fraction <= 0f)
            {
                // Android încă n-a arătat tastatura: așteptăm puțin, ca ecranul să nu se miște de două ori.
                if (Time.unscaledTime - focusedAt < 0.6f) return;
                fraction = 0.45f; // ultima rezervă, dacă telefonul nu spune nimic
            }
            float keyboard = fraction * panelHeight;
            float visibleBottom = panelHeight - keyboard - 20f;
            float overlap = field.worldBound.yMax - visibleBottom;

            var scroll = field.GetFirstAncestorOfType<ScrollView>();
            if (scroll != null)
            {
                if (keyboardPadded != scroll.contentContainer)
                {
                    ResetKeyboardSpace();
                    keyboardPadded = scroll.contentContainer;
                    paddedOriginal = keyboardPadded.style.paddingBottom;
                }
                keyboardPadded.style.paddingBottom = keyboard + 24f;
                if (overlap > 1f) scroll.scrollOffset = new Vector2(scroll.scrollOffset.x, scroll.scrollOffset.y + overlap);
                return;
            }

            // Fără derulare: urcăm foaia (primul părinte poziționat absolut).
            var sheet = field.parent;
            while (sheet != null && sheet.resolvedStyle.position != Position.Absolute) sheet = sheet.parent;
            if (sheet == null) return;
            if (keyboardShifted != sheet)
            {
                ResetKeyboardSpace();
                keyboardShifted = sheet;
            }
            if (Mathf.Abs(overlap) > 1f)
            {
                float shift = Mathf.Min(0f, sheet.resolvedStyle.translate.y - overlap);
                sheet.style.translate = new Translate(0, shift);
            }
        }

        /// <summary>
        /// Cât din ecran ocupă tastatura: întâi de la Android (exact), apoi de la Unity; 0 dacă nu se știe încă.
        /// </summary>
        static float KeyboardFraction()
        {
            float native = ThreeTimes.Platform.AndroidKeyboard.Fraction;
            if (native > 0.05f) return native;
            if (Screen.height > 0 && TouchScreenKeyboard.area.height > 1f) return TouchScreenKeyboard.area.height / Screen.height;
            return 0f;
        }

        void ResetKeyboardSpace()
        {
            if (keyboardPadded != null)
            {
                keyboardPadded.style.paddingBottom = paddedOriginal;
                keyboardPadded = null;
            }
            if (keyboardShifted != null)
            {
                keyboardShifted.style.translate = StyleKeyword.Null;
                keyboardShifted = null;
            }
        }

        void Update()
        {
            if (!initialized || Root == null || Root.panel == null) return;
            WatchKeyboard();

            var panelSize = Root.layout.size;
            if (float.IsNaN(panelSize.x) || panelSize.x <= 0f) return;

            if (Screen.safeArea != lastSafeArea || panelSize != lastPanelSize)
            {
                lastSafeArea = Screen.safeArea;
                lastPanelSize = panelSize;
                ApplySafeArea();
            }
        }

        void ApplySafeArea()
        {
            var safe = Screen.safeArea;
            // Screen are originea jos-stânga, panoul UI sus-stânga.
            var topLeft = RuntimePanelUtils.ScreenToPanel(Root.panel,
                new Vector2(safe.xMin, Screen.height - safe.yMax));
            var bottomRight = RuntimePanelUtils.ScreenToPanel(Root.panel,
                new Vector2(safe.xMax, Screen.height - safe.yMin));

            float left = Mathf.Max(0f, topLeft.x);
            float top = Mathf.Max(0f, topLeft.y);
            float right = Mathf.Max(0f, lastPanelSize.x - bottomRight.x);
            float bottom = Mathf.Max(0f, lastPanelSize.y - bottomRight.y);

            Root.Query(className: "safe").ForEach(screen =>
            {
                screen.style.paddingLeft = basePadding + left;
                screen.style.paddingTop = basePadding + top;
                screen.style.paddingRight = basePadding + right;
                screen.style.paddingBottom = basePadding + bottom;
            });
        }

        void RotateSpinners()
        {
            spinnerAngle = (spinnerAngle + 6f) % 360f;
            var rotation = new Rotate(new Angle(spinnerAngle, AngleUnit.Degree));
            foreach (var spinner in spinners)
                if (spinner != null) spinner.style.rotate = rotation;
        }
    }
}
