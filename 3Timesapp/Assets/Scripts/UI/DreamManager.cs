using System;
using System.Collections.Generic;
using ThreeTimes.AR;
using ThreeTimes.Core;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Orașul visat, în Viitor, cu camera pornită:
    /// <list type="bullet">
    /// <item>„+ Visează aici”: alegi ce ți-ai dori în locul acela (un copac, o bancă, o fântână...) și scrii o frază;
    /// ideea apare la ~3 m în fața ta, ca o schiță din lumină care se construiește din puncte.</item>
    /// <item>Ideile celorlalți din jur (sub ~120 m) apar la locul lor; atingi una și vezi fraza, câți și-o doresc,
    /// „Îmi doresc și eu”, „Raportează” (și „Șterge”, la ideile tale).</item>
    /// </list>
    /// Pe hartă, fila „Visat” arată cele mai dorite schimbări (MapDreams). Se pornește singur la încărcarea scenei.
    /// </summary>
    public class DreamManager : MonoBehaviour
    {
        const float FetchRadius = 150f;
        const float ShowRadius = 120f;
        const float FetchEvery = 20f;
        const float PlaceAhead = 3f;

        MainScreenView main;
        GeospatialTracker tracker;
        UIRouter router;
        Camera cam;
        Material material;
        readonly GeoFrame frame = new GeoFrame();
        Transform world;
        readonly Dictionary<string, DreamIdea> ideas = new Dictionary<string, DreamIdea>();
        float nextFetch;
        bool fetching, sending;

        // Interfața
        VisualElement overlay, card, newBox, viewBox, kindsBox, buildingsBox, nav;
        Button dim, addButton, place, cancel, vote, close, report, delete, prev, next;
        TextField text;
        Label status, hint, viewKind, viewText, viewVotes, index;
        string kind = "TREE", variant = "PLAIN";
        DreamIdea shown;
        string shownSpot;
        readonly List<Button> kindButtons = new List<Button>();
        readonly List<Button> buildingButtons = new List<Button>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<DreamManager>() != null) return;
            new GameObject("Orașul visat").AddComponent<DreamManager>();
        }

        void Start()
        {
            main = FindFirstObjectByType<MainScreenView>();
            tracker = FindFirstObjectByType<GeospatialTracker>();
            router = FindFirstObjectByType<UIRouter>();
            material = Resources.Load<Material>("Present/EmotionMotes");
            world = new GameObject("Ideile (pe hartă)").transform;
            world.SetParent(transform, false);
            if (main != null) main.WorldTapped += OnWorldTapped;
            BuildUi();
        }

        void OnDestroy()
        {
            if (main != null) main.WorldTapped -= OnWorldTapped;
        }

        bool On => main != null && main.CameraOn && main.Mode == TimeMode.Future && tracker != null && tracker.Running;

        void Update()
        {
            bool on = On;
            if (addButton != null) UIRouter.SetVisible(addButton, on && !main.MapOpen);
            world.gameObject.SetActive(on && frame.Ok);
            if (!on)
            {
                // Camera oprită: o sesiune AR nouă are altă origine, deci schițele se refac de la zero.
                if (main != null && !main.CameraOn && (frame.Ok || spots.Count > 0))
                {
                    frame.Reset();
                    ClearAll();
                    nextFetch = 0f;
                }
                return;
            }
            if (cam == null) cam = Camera.main;
            frame.Update(tracker, cam);
            if (!frame.Ok) return;
            frame.Place(world);
            // Pe măsură ce mergi, alte locuri ajung cele mai apropiate: le redesenăm o dată pe secundă.
            if (Time.realtimeSinceStartup >= nextArrange)
            {
                nextArrange = Time.realtimeSinceStartup + 1f;
                Arrange(false);
            }

            if (Time.realtimeSinceStartup >= nextFetch && !fetching && tracker.Fix.HasValue)
            {
                nextFetch = Time.realtimeSinceStartup + FetchEvery;
                var f = tracker.Fix.Value;
                fetching = true;
                StartCoroutine(DreamApi.Nearby(f.Latitude, f.Longitude, FetchRadius, (list, error) =>
                {
                    fetching = false;
                    if (list == null) return;
                    Apply(list);
                }));
            }
        }

        // ---------------------------------------------------------------- schițele, pe grupuri
        // Ideile apropiate (sub 6 m una de alta) formează un loc. Dintr-un loc se desenează o singură schiță: cea mai
        // votată (sau cea aleasă în card cu ‹ ›). Schițe întregi au doar cele 3 locuri cele mai apropiate de tine, sub
        // 25 m; celelalte sunt doar o luminiță pe jos, care te cheamă să te apropii. Așa ecranul nu se încarcă.

        const float GroupMeters = 6f;
        const float FullMeters = 25f;
        const int FullCount = 3;

        class Spot
        {
            public string Key;                          // id-ul ideii celei mai votate din loc
            public List<DreamIdea> Ideas = new List<DreamIdea>();
            public Vector2 At;                          // pe hartă
            public GameObject Shown;
            public string ShownId;                      // ce idee e desenată (null = doar luminița)
        }

        readonly Dictionary<string, Spot> spots = new Dictionary<string, Spot>();
        readonly Dictionary<string, string> chosen = new Dictionary<string, string>();   // loc → idee aleasă cu ‹ ›
        float nextArrange;

        void Apply(List<DreamIdea> list)
        {
            var keep = new Dictionary<string, DreamIdea>();
            foreach (var idea in list)
                if (!string.IsNullOrEmpty(idea.id) && idea.distanceMeters <= ShowRadius) keep[idea.id] = idea;
            // Ideile mele abia puse rămân până le confirmă serverul.
            foreach (var kv in ideas) if (kv.Value.mine && !keep.ContainsKey(kv.Key)) keep[kv.Key] = kv.Value;
            ideas.Clear();
            foreach (var kv in keep) ideas[kv.Key] = kv.Value;
            Arrange(true);
        }

        /// <summary>Refă locurile (grupurile) și ce se desenează în fiecare.</summary>
        void Arrange(bool regroup)
        {
            if (!frame.Ok || cam == null) return;
            if (regroup)
            {
                var sorted = new List<DreamIdea>(ideas.Values);
                sorted.Sort((a, b) => b.votes != a.votes ? b.votes.CompareTo(a.votes) : string.CompareOrdinal(a.id, b.id));
                var fresh = new List<Spot>();
                foreach (var idea in sorted)
                {
                    Vector2 p = frame.ToMap(idea.latitude, idea.longitude);
                    Spot home = null;
                    foreach (var sp in fresh) if ((sp.At - p).magnitude < GroupMeters) { home = sp; break; }
                    if (home == null) { home = new Spot { Key = idea.id, At = p }; fresh.Add(home); }
                    home.Ideas.Add(idea);
                }
                // Păstrăm ce e deja desenat, dacă locul e același.
                var old = new Dictionary<string, Spot>(spots);
                spots.Clear();
                foreach (var sp in fresh)
                {
                    if (old.TryGetValue(sp.Key, out var was)) { sp.Shown = was.Shown; sp.ShownId = was.ShownId; old.Remove(sp.Key); }
                    spots[sp.Key] = sp;
                }
                foreach (var was in old.Values) if (was.Shown != null) Destroy(was.Shown);
            }

            // Cele mai apropiate locuri primesc schița întreagă.
            Vector2 me = frame.WorldToMap(cam.transform.position);
            var order = new List<Spot>(spots.Values);
            order.Sort((a, b) => (a.At - me).sqrMagnitude.CompareTo((b.At - me).sqrMagnitude));
            for (int i = 0; i < order.Count; i++)
            {
                var sp = order[i];
                bool full = i < FullCount && (sp.At - me).magnitude < FullMeters;
                string want = full ? Pick(sp).id : null;
                if (sp.Shown != null && sp.ShownId == want)
                {
                    if (want != null) sp.Shown.GetComponent<DreamSketch>()?.Refresh(Pick(sp));
                    continue;
                }
                if (sp.Shown != null) Destroy(sp.Shown);
                sp.Shown = want != null ? DrawSketch(sp, Pick(sp)) : DrawLight(sp);
                sp.ShownId = want;
            }
        }

        DreamIdea Pick(Spot sp)
        {
            if (chosen.TryGetValue(sp.Key, out var id))
                foreach (var i in sp.Ideas) if (i.id == id) return i;
            return sp.Ideas[0];
        }

        GameObject DrawSketch(Spot sp, DreamIdea idea)
        {
            if (material == null) return null;
            var s = DreamSketch.Build(idea, material, world, true);
            Vector2 p = frame.ToMap(idea.latitude, idea.longitude);
            s.transform.localPosition = new Vector3(p.x, 0f, p.y);
            s.transform.localRotation = Quaternion.Euler(0f, idea.headingDegrees + 180f, 0f);
            s.gameObject.AddComponent<DreamSpot>().Key = sp.Key;
            return s.gameObject;
        }

        /// <summary>De departe: o luminiță pe jos (cu un halou), cât să știi că acolo e o idee.</summary>
        GameObject DrawLight(Spot sp)
        {
            if (material == null) return null;
            var go = TraceShapeBuilder.CreateSystem("Idee (de departe)", world, material, out var ps);
            go.transform.localPosition = new Vector3(sp.At.x, 0f, sp.At.y);
            TraceShapeBuilder.Emit(ps, new Vector3(0f, 0.35f, 0f), 0.28f, new Color(0.9f, 0.97f, 1f, 0.95f));
            TraceShapeBuilder.Emit(ps, new Vector3(0f, 0.35f, 0f), 0.9f, new Color(0.62f, 0.9f, 1f, 0.3f));
            for (int i = 1; i < Mathf.Min(sp.Ideas.Count, 6); i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                TraceShapeBuilder.Emit(ps, new Vector3(Mathf.Cos(a) * 0.35f, 0.1f, Mathf.Sin(a) * 0.35f), 0.08f, new Color(0.7f, 0.62f, 1f, 0.8f));
            }
            var touch = go.AddComponent<SphereCollider>();
            touch.radius = 0.8f;
            touch.center = new Vector3(0f, 0.35f, 0f);
            go.AddComponent<DreamSpot>().Key = sp.Key;
            return go;
        }

        void ClearAll()
        {
            foreach (var sp in spots.Values) if (sp.Shown != null) Destroy(sp.Shown);
            spots.Clear();
            ideas.Clear();
            chosen.Clear();
        }

        void OnWorldTapped(Vector2 screen)
        {
            if (!On || cam == null || spots.Count == 0) return;
            var ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            DreamSpot best = null;
            float bestDistance = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(ray, 120f))
            {
                var s = hit.collider.GetComponent<DreamSpot>();
                if (s != null && hit.distance < bestDistance) { best = s; bestDistance = hit.distance; }
            }
            if (best == null || !spots.TryGetValue(best.Key, out var sp)) return;
            float far = (sp.At - frame.WorldToMap(cam.transform.position)).magnitude;
            if (sp.ShownId == null && far > FullMeters)
            {
                router?.Toast($"Acolo {(sp.Ideas.Count == 1 ? "e o idee" : $"sunt {sp.Ideas.Count} idei")}, la vreo {Mathf.RoundToInt(far / 5f) * 5} m. Apropie-te ca s-o vezi.", 4f);
                return;
            }
            OpenSpot(sp.Key);
        }

        // ---------------------------------------------------------------- interfața

        void BuildUi()
        {
            var doc = FindFirstObjectByType<UIDocument>();
            var root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return;
            overlay = root.Q("dream-overlay");
            addButton = root.Q<Button>("dream-add");
            if (overlay == null || addButton == null) return;
            card = root.Q("dream-card");
            dim = root.Q<Button>("dream-dim");
            newBox = root.Q("dream-new");
            viewBox = root.Q("dream-view");
            kindsBox = root.Q("dream-kinds");
            buildingsBox = root.Q("dream-buildings");
            text = root.Q<TextField>("dream-text");
            status = root.Q<Label>("dream-status");
            hint = root.Q<Label>("dream-hint");
            place = root.Q<Button>("dream-place");
            cancel = root.Q<Button>("dream-cancel");
            viewKind = root.Q<Label>("dream-view-kind");
            viewText = root.Q<Label>("dream-view-text");
            viewVotes = root.Q<Label>("dream-view-votes");
            vote = root.Q<Button>("dream-vote");
            close = root.Q<Button>("dream-close");
            report = root.Q<Button>("dream-report");
            delete = root.Q<Button>("dream-delete");
            nav = root.Q("dream-nav");
            prev = root.Q<Button>("dream-prev");
            next = root.Q<Button>("dream-next");
            index = root.Q<Label>("dream-index");
            text.textEdition.placeholder = "De ce? O frază, dacă vrei (cel mult 140 de caractere).";

            foreach (var k in DreamApi.Kinds)
            {
                var b = new Button { text = k.Label };
                b.AddToClassList("dream-kind");
                string id = k.Id;
                b.clicked += () => PickKind(id);
                kindButtons.Add(b);
                kindsBox.Add(b);
            }
            foreach (var k in DreamApi.Buildings)
            {
                var b = new Button { text = k.Label };
                b.AddToClassList("dream-kind");
                b.AddToClassList("dream-kind--small");
                string id = k.Id;
                b.clicked += () => PickVariant(id);
                buildingButtons.Add(b);
                buildingsBox?.Add(b);
            }
            PickKind(kind);
            PickVariant(variant);

            addButton.clicked += OpenNew;
            dim.clicked += Close;
            cancel.clicked += Close;
            close.clicked += Close;
            place.clicked += PlaceIdea;
            vote.clicked += ToggleVote;
            report.clicked += ReportIdea;
            delete.clicked += DeleteIdea;
            if (prev != null) prev.clicked += () => Step(-1);
            if (next != null) next.clicked += () => Step(1);
        }

        void PickKind(string id)
        {
            kind = id;
            for (int i = 0; i < kindButtons.Count; i++)
                kindButtons[i].EnableInClassList("dream-kind--on", DreamApi.Kinds[i].Id == id);
            if (buildingsBox != null) UIRouter.SetVisible(buildingsBox, id == "BUILDING");
            if (hint != null)
            {
                hint.text = id == "OTHER" ? "Scrie ce ți-ai dori aici: alegem noi forma care se potrivește." :
                            id == "BUILDING" ? "Clădirea apare mai în spate, ca s-o vezi întreagă." : "";
                UIRouter.SetVisible(hint, hint.text.Length > 0);
            }
        }

        void PickVariant(string id)
        {
            variant = id;
            for (int i = 0; i < buildingButtons.Count; i++)
                buildingButtons[i].EnableInClassList("dream-kind--on", DreamApi.Buildings[i].Id == id);
        }

        void OpenCard(bool creating)
        {
            UIRouter.SetVisible(newBox, creating);
            UIRouter.SetVisible(viewBox, !creating);
            UIRouter.SetVisible(overlay, true);
            card.schedule.Execute(() =>
            {
                card.RemoveFromClassList("detail-card--closed");
                dim.RemoveFromClassList("sheet-dim--hidden");
            }).StartingIn(30);
        }

        public bool IsOpen => overlay != null && !overlay.ClassListContains("hidden");

        public void Close()
        {
            if (overlay == null) return;
            shownSpot = null;
            card.AddToClassList("detail-card--closed");
            dim.AddToClassList("sheet-dim--hidden");
            overlay.schedule.Execute(() => UIRouter.SetVisible(overlay, false)).StartingIn(400);
        }

        void OpenNew()
        {
            if (tracker == null || tracker.Quality != LocalizationQuality.Good || !frame.Ok)
            {
                router?.Toast("Localizarea nu e încă destul de precisă. Îndreaptă telefonul spre clădiri.");
                return;
            }
            text.value = "";
            status.text = "";
            OpenCard(true);
        }

        void PlaceIdea()
        {
            if (sending || cam == null || !tracker.Fix.HasValue) return;
            if (kind == "OTHER" && string.IsNullOrWhiteSpace(text.value))
            {
                status.text = "La „Altceva”, scrie ce ți-ai dori, ca să știm ce formă să-i dăm.";
                return;
            }
            var f = tracker.Fix.Value;
            // Ideea stă pe jos, la ~3 m în fața ta, cu fața spre tine (o clădire începe abia la ~6 m).
            Vector3 forward = cam.transform.forward; forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) { forward = cam.transform.up; forward.y = 0f; }
            forward.Normalize();
            Vector3 at = cam.transform.position + forward * PlaceAhead;
            frame.ToGeo(frame.WorldToMap(at), out double lat, out double lon);
            float heading = GeoFrame.Heading(f) ?? 0f;

            var idea = new DreamIdea
            {
                id = Guid.NewGuid().ToString(),
                kind = kind,
                variant = kind == "BUILDING" ? variant : "",
                text = (text.value ?? "").Trim(),
                latitude = lat,
                longitude = lon,
                altitude = f.Altitude,
                headingDegrees = heading,
                votes = 1,
                myVote = true,
                mine = true
            };
            sending = true;
            place.SetEnabled(false);
            status.text = kind == "OTHER" ? "Se trimite (alegem forma după frază)…" : "Se trimite…";
            string askedKind = kind;
            StartCoroutine(DreamApi.Create(idea, (float)f.HorizontalAccuracy, (saved, error) =>
            {
                sending = false;
                place.SetEnabled(true);
                if (saved == null)
                {
                    status.text = "Ideea nu a plecat: " + error;
                    return;
                }
                Close();
                ideas[saved.id] = saved;
                Arrange(true);
                // Ideea ta e cea desenată în locul ei (chiar dacă acolo mai sunt altele, mai votate).
                foreach (var sp in spots.Values)
                    foreach (var i in sp.Ideas)
                        if (i.id == saved.id) chosen[sp.Key] = saved.id;
                Arrange(false);
                TestLog.Add($"Orașul visat: idee nouă ({saved.kind} {saved.variant})");
                router?.Toast(askedKind == "OTHER"
                    ? (saved.kind == "OTHER" ? "Ideea ta e aici, ca o stea de lumină." : $"Ideea ta e aici: am desenat-o ca {DreamApi.PhraseOf(saved)}.")
                    : "Ideea ta e aici. Cine trece pe lângă ea o poate vota.", 4f);
            }));
        }

        /// <summary>Cardul unui loc: ideea desenată acum; cu ‹ › treci la celelalte idei din același loc.</summary>
        void OpenSpot(string key)
        {
            if (!spots.TryGetValue(key, out var sp)) return;
            shownSpot = key;
            ShowIdea(Pick(sp), sp);
            OpenCard(false);
        }

        void ShowIdea(DreamIdea idea, Spot sp)
        {
            shown = idea;
            viewKind.text = idea.kind == "OTHER" ? "Ceva nou aici" : $"Aici: {DreamApi.PhraseOf(idea)}";
            viewText.text = string.IsNullOrEmpty(idea.text) ? "Fără o frază." : $"„{idea.text}”";
            UIRouter.SetVisible(report, !idea.mine && !idea.reported);
            UIRouter.SetVisible(delete, idea.mine);
            if (nav != null)
            {
                int n = sp.Ideas.Count;
                UIRouter.SetVisible(nav, n > 1);
                index.text = $"{sp.Ideas.IndexOf(idea) + 1} din {n} idei în locul acesta";
            }
            ShowVotes();
        }

        void Step(int delta)
        {
            if (shownSpot == null || !spots.TryGetValue(shownSpot, out var sp) || sp.Ideas.Count < 2) return;
            int i = sp.Ideas.IndexOf(Pick(sp));
            i = (i + delta + sp.Ideas.Count) % sp.Ideas.Count;
            chosen[sp.Key] = sp.Ideas[i].id;
            Arrange(false);       // schița se destramă și se construiește cea nouă
            ShowIdea(sp.Ideas[i], sp);
        }

        void ShowVotes()
        {
            int n = shown.votes;
            viewVotes.text = n == 0 ? "Încă nu și-o dorește nimeni." : n == 1 ? "Și-o dorește un om." :
                             $"Și-o doresc {n} {(n < 20 ? "oameni" : "de oameni")}.";
            vote.text = shown.myVote ? "Îmi retrag votul" : "Îmi doresc și eu";
        }

        void ToggleVote()
        {
            if (shown == null || sending) return;
            sending = true;
            var idea = shown;
            StartCoroutine(DreamApi.Vote(idea.id, !idea.myVote, (saved, error) =>
            {
                sending = false;
                if (saved == null) { router?.Toast("Votul nu a mers: " + error); return; }
                Replace(saved);
                if (shown != null && shown.id == saved.id) { shown = saved; ShowVotes(); }
            }));
        }

        /// <summary>O idee s-a schimbat (voturi): o punem în locul ei, fără să reorganizăm locurile.</summary>
        void Replace(DreamIdea idea)
        {
            ideas[idea.id] = idea;
            foreach (var sp in spots.Values)
            {
                int i = sp.Ideas.FindIndex(x => x.id == idea.id);
                if (i < 0) continue;
                sp.Ideas[i] = idea;
                if (sp.ShownId == idea.id) sp.Shown?.GetComponent<DreamSketch>()?.Refresh(idea);
            }
        }

        void ReportIdea()
        {
            if (shown == null) return;
            var idea = shown;
            StartCoroutine(DreamApi.Report(idea.id, "", (ok, error) =>
            {
                if (!ok) { router?.Toast("Nu a mers: " + error); return; }
                idea.reported = true;
                UIRouter.SetVisible(report, false);
                router?.Toast("Mulțumim. O verificăm.");
            }));
        }

        void DeleteIdea()
        {
            if (shown == null) return;
            var idea = shown;
            StartCoroutine(DreamApi.Delete(idea.id, (ok, error) =>
            {
                if (!ok) { router?.Toast("Nu a mers: " + error); return; }
                Close();
                ideas.Remove(idea.id);
                Arrange(true);
            }));
        }
    }

    /// <summary>Pe schița sau luminița unui loc din Orașul visat: ce loc e (pentru atingere).</summary>
    public class DreamSpot : MonoBehaviour
    {
        public string Key;
    }
}
