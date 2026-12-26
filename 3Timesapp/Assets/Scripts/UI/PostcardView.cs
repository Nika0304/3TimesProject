using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using ThreeTimes.AR;
using ThreeTimes.Data;
using ThreeTimes.Platform;

namespace ThreeTimes.UI
{
    /// <summary>
    /// „Time postcard”: o carte poștală din ce vezi acum prin cameră, cu urmele din jur. Se face poza (fără interfață),
    /// se așază într-o ramă cu modul („acum”), locul, data, emoțiile din jur și logo-ul, apoi cartea întreagă se salvează
    /// ca imagine: în colecția din aplicație (Meniu → Cărțile mele poștale), iar la cerere în galerie sau trimisă
    /// prin meniul Android de partajare.
    /// </summary>
    public class PostcardView
    {
        static readonly string[] Months =
            { "ianuarie", "februarie", "martie", "aprilie", "mai", "iunie", "iulie", "august", "septembrie", "octombrie", "noiembrie", "decembrie" };

        readonly UIRouter router;
        readonly MonoBehaviour host;
        readonly GeospatialTracker tracker;
        readonly Func<List<SavedTrace>> visibleTraces;
        readonly VisualElement root, overlay, card, photo, emotions, savedImage, screenList, grid;
        readonly Label word, place, date, emotionsLabel, listEmpty;
        readonly VisualElement vintageHead;
        readonly Label vintageGreeting, vintageTown, vintageYear;
        readonly Button deleteButton, triptychButton;
        readonly VisualElement deleteConfirm;
        readonly VisualElement triptych, triptychPast, triptychPresent, triptychFuture;
        readonly Label triptychPastWord, triptychPlace, triptychDate;
        readonly List<Texture2D> triptychTextures = new List<Texture2D>();

        /// <summary>„Fă un triptic”: MainScreenView trece prin cele trei timpuri și face pozele (TriptychRoutine).</summary>
        public event Action TriptychRequested;

        Texture2D photoTexture, savedTexture;
        string current;   // numele fișierului cărții afișate
        bool busy;
        bool freshPresent;  // cartea afișată e una nouă, din Prezent: din ea se poate face un triptic

        public bool IsOpen { get; private set; }
        public bool ListOpen => !screenList.ClassListContains("hidden");

        public PostcardView(VisualElement root, UIRouter router, MonoBehaviour host, GeospatialTracker tracker,
                            Func<List<SavedTrace>> visibleTraces)
        {
            this.root = root;
            this.router = router;
            this.host = host;
            this.tracker = tracker;
            this.visibleTraces = visibleTraces;

            overlay = root.Q("postcard-overlay");
            card = root.Q("postcard-card");
            photo = root.Q("postcard-photo");
            word = root.Q<Label>("postcard-word");
            place = root.Q<Label>("postcard-place");
            date = root.Q<Label>("postcard-date");
            emotions = root.Q("postcard-emotions");
            emotionsLabel = root.Q<Label>("postcard-emotions-label");
            savedImage = root.Q("postcard-saved");
            deleteButton = root.Q<Button>("postcard-delete");
            screenList = root.Q("screen-postcards");
            grid = root.Q("postcards-grid");
            listEmpty = root.Q<Label>("postcards-empty");

            vintageHead = root.Q("postcard-vintage-head");
            vintageGreeting = root.Q<Label>("postcard-vintage-greeting");
            vintageTown = root.Q<Label>("postcard-vintage-town");
            vintageYear = root.Q<Label>("postcard-vintage-year");

            triptych = root.Q("postcard-triptych");
            triptychPast = root.Q("triptych-photo-past");
            triptychPresent = root.Q("triptych-photo-present");
            triptychFuture = root.Q("triptych-photo-future");
            triptychPastWord = root.Q<Label>("triptych-word-past");
            triptychPlace = root.Q<Label>("triptych-place");
            triptychDate = root.Q<Label>("triptych-date");
            triptychButton = root.Q<Button>("postcard-triptych-btn");
            if (triptychButton != null)
                triptychButton.clicked += () =>
                {
                    if (busy) return;
                    Close();
                    TriptychRequested?.Invoke();
                };

            root.Q<Button>("postcard-close").clicked += Close;
            root.Q<Button>("postcard-share").clicked += Share;
            root.Q<Button>("postcard-save").clicked += SaveToGallery;
            deleteConfirm = root.Q("postcard-delete-confirm");
            // „Șterge din aplicație” întreabă întâi: „Ștergi cartea poștală din aplicație?” Nu / Da, șterge.
            deleteButton.clicked += () =>
            {
                if (busy || current == null) return;
                UIRouter.SetVisible(deleteButton, false);
                UIRouter.SetVisible(deleteConfirm, true);
            };
            root.Q<Button>("postcard-delete-no").clicked += HideDeleteConfirm;
            root.Q<Button>("postcard-delete-yes").clicked += () => { HideDeleteConfirm(); DeleteCurrent(); };
            root.Q<Button>("postcards-back").clicked += CloseList;
        }

        // ---------------------------------------------------------------- facerea cărții

        /// <summary>Face o carte poștală nouă din imaginea de acum. modeWord: „acum”, „1989”, „2030”.</summary>
        public void Create(string modeWord)
        {
            if (busy || IsOpen) return;
            host.StartCoroutine(CreateRoutine(modeWord, null));
        }

        /// <summary>
        /// „Fotografia în timp”: în Trecut, cartea poștală e una de epocă (hârtie veche, salutul vremii, ștampila cu anul,
        /// poza cu filtrul de atunci: sepia, film color decolorat sau alb-negru). placeText: unde (ex. „Temesvár”).
        /// </summary>
        public void CreateVintage(int year, string placeText)
        {
            if (busy || IsOpen) return;
            host.StartCoroutine(CreateRoutine(year.ToString(), placeText));
        }

        IEnumerator CreateRoutine(string modeWord, string vintagePlace)
        {
            bool vintage = vintagePlace != null;
            busy = true;

            // 1. Poza: ascundem toată interfața un cadru, ca să rămână doar ce se vede prin cameră (cu urmele).
            var previous = root.style.display;
            root.style.display = DisplayStyle.None;
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            root.style.display = previous;

            // 2. Rama: modul, locul, data, emoțiile din jur.
            ClearPhoto();
            photoTexture = shot;
            photo.style.backgroundImage = new StyleBackground(photoTexture);
            word.text = modeWord;
            var now = DateTime.Now;
            card.EnableInClassList("postcard-card--vintage", vintage);
            if (vintageHead != null) UIRouter.SetVisible(vintageHead, vintage);
            if (vintage)
            {
                int year = int.TryParse(modeWord, out int y) ? y : 1900;
                bool romanian = year >= 1919;
                if (vintageGreeting != null)
                    vintageGreeting.text = year == 1989 ? "Timișoara, decembrie 1989" : romanian ? "Salutări din Timișoara!" : "Üdvözlet Temesvárról!";
                if (vintageTown != null) vintageTown.text = romanian ? "TIMIȘOARA" : "TEMESVÁR";
                if (vintageYear != null) vintageYear.text = modeWord;
                place.text = vintagePlace;
                date.text = $"trimisă din {now.Year}, pe {now.Day} {Months[now.Month - 1]}";
                emotions.Clear();
                emotionsLabel.text = "";
            }
            else
            {
                place.text = "";
                date.text = $"{now.Day} {Months[now.Month - 1]} {now.Year} · {now:HH:mm}";
                FillEmotions();
            }

            current = null;
            freshPresent = !vintage && modeWord == "acum";
            ShowCard(true);

            // Locul (strada și orașul) vine de la server; cartea se salvează după ce îl avem (sau fără el).
            if (!vintage) yield return ResolvePlace(name => place.text = name);

            // 3. Așteptăm să se așeze rama pe ecran, apoi salvăm exact zona cărții ca imagine (fără mesajul de jos).
            router.HideToast();
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            current = SaveCardFromScreen(card);
            busy = false;
            router.Toast(current != null
                ? "Cartea poștală e salvată în aplicație (Meniu → Cărțile mele poștale)."
                : "Cartea poștală nu s-a putut salva.", 3.5f);
        }

        /// <summary>
        /// Unde e făcută cartea: în Piața Victoriei știm noi numele; în rest strada și orașul, de la server
        /// (OpenStreetMap). Fără localizare sau fără răspuns: gol (cartea apare doar cu data).
        /// </summary>
        IEnumerator ResolvePlace(Action<string> done)
        {
            if (tracker == null || !tracker.Fix.HasValue) { done(""); yield break; }
            var f = tracker.Fix.Value;
            if (f.Latitude > 45.7505 && f.Latitude < 45.7560 && f.Longitude > 21.2235 && f.Longitude < 21.2275)
            {
                done("Piața Victoriei, Timișoara");
                yield break;
            }
            string name = "";
            yield return PlaceApi.Name(f.Latitude, f.Longitude, n => name = n);
            bool inTimisoara = f.Latitude > 45.70 && f.Latitude < 45.81 && f.Longitude > 21.14 && f.Longitude < 21.33;
            done(name.Length > 0 ? name : inTimisoara ? "Timișoara" : "");
        }

        /// <summary>Iconițele emoțiilor din jur (cel mult 5, fără repetări) și câte urme sunt.</summary>
        void FillEmotions()
        {
            emotions.Clear();
            var traces = visibleTraces?.Invoke() ?? new List<SavedTrace>();
            var seen = new HashSet<string>();
            foreach (var t in traces)
            {
                var style = TraceStyle.Of(t);
                if (seen.Contains(style.Label) || seen.Count >= 5) continue;
                seen.Add(style.Label);
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("postcard-emotion");
                icon.style.backgroundImage = new StyleBackground(TraceIcon.Get(style));
                emotions.Add(icon);
            }
            emotionsLabel.text = traces.Count == 0 ? "" : traces.Count == 1 ? "o urmă aici" : $"{traces.Count} urme aici";
        }

        /// <summary>Decupează din ecran zona cărții și o salvează (JPEG). Întoarce numele fișierului.</summary>
        string SaveCardFromScreen(VisualElement card)
        {
            var screen = ScreenCapture.CaptureScreenshotAsTexture();
            if (screen == null) return null;
            try
            {
                float scale = Screen.width / root.layout.width;
                Rect bound = card.worldBound;
                int x = Mathf.Clamp(Mathf.RoundToInt(bound.xMin * scale), 0, Screen.width - 1);
                int w = Mathf.Clamp(Mathf.RoundToInt(bound.width * scale), 1, Screen.width - x);
                int h = Mathf.Clamp(Mathf.RoundToInt(bound.height * scale), 1, Screen.height);
                int yTop = Mathf.RoundToInt(bound.yMin * scale);
                int y = Mathf.Clamp(Screen.height - yTop - h, 0, Screen.height - h); // textura are originea jos

                var cardTexture = new Texture2D(w, h, TextureFormat.RGB24, false);
                cardTexture.SetPixels(screen.GetPixels(x, y, w, h));
                cardTexture.Apply();
                string name = PostcardStore.Save(cardTexture.EncodeToJPG(90));
                UnityEngine.Object.Destroy(cardTexture);
                return name;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[3Times] Nu am putut decupa cartea poștală: {e.Message}");
                return null;
            }
            finally
            {
                UnityEngine.Object.Destroy(screen);
            }
        }

        // ---------------------------------------------------------------- tripticul

        /// <summary>O poză din ce se vede prin cameră, fără interfață (ca la cartea poștală).</summary>
        public IEnumerator CaptureClean(Action<Texture2D> done)
        {
            var previous = root.style.display;
            root.style.display = DisplayStyle.None;
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            root.style.display = previous;
            done?.Invoke(shot);
        }

        /// <summary>
        /// Pune cele trei poze în tripticul de pe ecran (1900 · acum · visat), apoi îl salvează ca o carte poștală.
        /// Pozele trec în grija tripticului (se șterg la închidere).
        /// </summary>
        public IEnumerator ShowTriptych(Texture2D past, string pastWord, Texture2D present, Texture2D future)
        {
            if (triptych == null) yield break;
            busy = true;
            ClearPhoto();
            ClearTriptych();
            triptychTextures.AddRange(new[] { past, present, future });
            if (past != null) triptychPast.style.backgroundImage = new StyleBackground(past);
            if (present != null) triptychPresent.style.backgroundImage = new StyleBackground(present);
            if (future != null) triptychFuture.style.backgroundImage = new StyleBackground(future);
            triptychPastWord.text = string.IsNullOrEmpty(pastWord) ? "1900" : pastWord;
            var now = DateTime.Now;
            triptychPlace.text = "";
            triptychDate.text = $"{now.Day} {Months[now.Month - 1]} {now.Year} · {now:HH:mm}";

            current = null;
            freshPresent = false;
            ShowCard(true, true);

            yield return ResolvePlace(name => triptychPlace.text = name);
            router.HideToast();
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            current = SaveCardFromScreen(triptych);
            busy = false;
            router.Toast(current != null
                ? "Tripticul e salvat în aplicație (Meniu → Cărțile mele poștale)."
                : "Tripticul nu s-a putut salva.", 3.5f);
        }

        // ---------------------------------------------------------------- afișare

        /// <summary>fresh = cartea tocmai făcută (rama vie); altfel o carte din colecție (imaginea salvată).</summary>
        void ShowCard(bool fresh, bool isTriptych = false)
        {
            IsOpen = true;
            UIRouter.SetVisible(card, fresh && !isTriptych);
            if (triptych != null) UIRouter.SetVisible(triptych, fresh && isTriptych);
            UIRouter.SetVisible(savedImage, !fresh);
            UIRouter.SetVisible(deleteButton, !fresh);
            UIRouter.SetVisible(deleteConfirm, false);
            if (triptychButton != null) UIRouter.SetVisible(triptychButton, fresh && !isTriptych && freshPresent);
            UIRouter.SetVisible(overlay, true);
        }

        public void Close()
        {
            if (!IsOpen || busy) return;
            IsOpen = false;
            UIRouter.SetVisible(overlay, false);
            UIRouter.SetVisible(deleteConfirm, false);
            ClearPhoto();
            ClearSaved();
            ClearTriptych();
            current = null;
            freshPresent = false;
        }

        void ClearPhoto()
        {
            photo.style.backgroundImage = StyleKeyword.None;
            if (photoTexture != null) UnityEngine.Object.Destroy(photoTexture);
            photoTexture = null;
        }

        void ClearTriptych()
        {
            foreach (var p in new[] { triptychPast, triptychPresent, triptychFuture })
                if (p != null) p.style.backgroundImage = StyleKeyword.None;
            foreach (var t in triptychTextures)
                if (t != null) UnityEngine.Object.Destroy(t);
            triptychTextures.Clear();
        }

        void ClearSaved()
        {
            savedImage.style.backgroundImage = StyleKeyword.None;
            if (savedTexture != null) UnityEngine.Object.Destroy(savedTexture);
            savedTexture = null;
        }

        // ---------------------------------------------------------------- trimite / salvează / șterge

        void Share()
        {
            if (busy || current == null) return;
            if (!AndroidGallery.Available)
            {
                router.Toast("Trimiterea merge doar pe telefon.");
                return;
            }
            string uri = EnsureInGallery();
            if (uri == null || !AndroidGallery.ShareImage(uri, "Din 3Times"))
                router.Toast("Nu am putut deschide trimiterea.");
        }

        void SaveToGallery()
        {
            if (busy || current == null) return;
            if (!AndroidGallery.Available)
            {
                router.Toast("Salvarea în galerie merge doar pe telefon. În aplicație e deja salvată.");
                return;
            }
            bool already = PostcardStore.GalleryUri(current).Length > 0;
            string uri = EnsureInGallery();
            router.Toast(uri == null ? "Nu am putut salva în galerie."
                       : already ? "E deja în galerie (Poze → 3Times)."
                       : "Salvată în galerie (Poze → 3Times).");
        }

        /// <summary>Pune cartea în galerie o singură dată și întoarce adresa ei de acolo.</summary>
        string EnsureInGallery()
        {
            string uri = PostcardStore.GalleryUri(current);
            if (uri.Length > 0) return uri;
            var bytes = PostcardStore.Bytes(current);
            if (bytes == null) return null;
            uri = AndroidGallery.SaveJpeg(bytes, current);
            if (uri != null) PostcardStore.SetGalleryUri(current, uri);
            return uri;
        }

        void HideDeleteConfirm()
        {
            UIRouter.SetVisible(deleteConfirm, false);
            if (IsOpen && current != null && !savedImage.ClassListContains("hidden")) UIRouter.SetVisible(deleteButton, true);
        }

        void DeleteCurrent()
        {
            if (busy || current == null) return;
            PostcardStore.Delete(current);
            router.Toast("Cartea poștală a fost ștearsă din aplicație.");
            Close();
            if (ListOpen) FillList();
        }

        // ---------------------------------------------------------------- colecția (Meniu → Cărțile mele poștale)

        public void OpenList()
        {
            FillList();
            UIRouter.SetVisible(screenList, true);
        }

        public void CloseList()
        {
            UIRouter.SetVisible(screenList, false);
            foreach (var child in grid.Children())
                if (child.userData is Texture2D t) UnityEngine.Object.Destroy(t);
            grid.Clear();
        }

        void FillList()
        {
            foreach (var child in grid.Children())
                if (child.userData is Texture2D t) UnityEngine.Object.Destroy(t);
            grid.Clear();

            var names = PostcardStore.All();
            UIRouter.SetVisible(listEmpty, names.Count == 0);
            foreach (var name in names)
            {
                var texture = PostcardStore.Load(name);
                if (texture == null) continue;
                var thumb = new Button { userData = texture };
                thumb.AddToClassList("postcard-thumb");
                thumb.style.backgroundImage = new StyleBackground(texture);
                string n = name;
                thumb.clicked += () => OpenSaved(n);
                grid.Add(thumb);
            }
        }

        void OpenSaved(string name)
        {
            ClearSaved();
            savedTexture = PostcardStore.Load(name);
            if (savedTexture == null) return;
            current = name;
            savedImage.style.backgroundImage = new StyleBackground(savedTexture);
            ShowCard(false);
        }
    }
}
