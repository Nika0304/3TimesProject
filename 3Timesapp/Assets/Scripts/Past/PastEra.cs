using System.Collections;
using System.Collections.Generic;
using Google.XR.ARCoreExtensions;
using ThreeTimes.AR;
using ThreeTimes.Data;
using ThreeTimes.UI;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Anul Trecutului, după direcția în care te uiți. Trecutul începe la 1900, cu Opera. Când privești un palat
    /// (cam o secundă), dacă palatul e mai nou decât anul de acum, anul se derulează până la anul lui și palatul
    /// apare „îmbrăcat în epocă” (vitrine, copertine, firme, felinare, pavaj), cu toate celelalte palate deja
    /// terminate până atunci. Apare și o notiță despre el. Unde nu era încă nimic (restul laturii de est)
    /// apare doar notița. Spre Catedrală, cele trei momente ale ei se derulează singure: temelia (1936), schelele
    /// (1938), sfințirea (1946); de la 1920 încolo fațada Operei din 1900 dispare (Opera arăta ca azi). Atingerea
    /// anului de sus te întoarce la 1900.
    ///
    /// Fiecare palat are ancora lui pe teren (pe mijlocul marginii lui), în cadrul est-sus-nord al ARCore: o
    /// eroare de orientare a telefonului strică doar puțin fiecare clădire, nu se adună pe toată piața.
    /// </summary>
    public class PastEra : MonoBehaviour
    {
        [SerializeField] PastManager past;
        [SerializeField] PastTransition transition;
        [SerializeField] MainScreenView mainView;
        [SerializeField] UIRouter router;
        [SerializeField] GeospatialTracker tracker;
        [SerializeField] ARAnchorManager anchorManager;
        [SerializeField] Camera arCamera;

        [Header("Materiale")]
        [Tooltip("Materialele fațadei Operei, în ordinea din FacadeMaterial (7)")]
        [SerializeField] Material[] bodyMaterials = new Material[FacadeMesh.MaterialCount];
        [SerializeField] Material awningMaterial;
        [SerializeField] Material signMaterial;
        [SerializeField] Material pavingMaterial;
        [SerializeField] Material glowMaterial;
        [Tooltip("Țigla smălțuită a Catedralei")]
        [SerializeField] Material tilesMaterial;
        [SerializeField] Material flagMaterial;
        [Tooltip("Materialul „cerului pictat” (cel din pasul 7): ascunde Catedrala de azi în 1936 și 1938")]
        [SerializeField] Material skyMaterial;

        [Header("Privirea")]
        [SerializeField] int startYear = 1900;
        [Tooltip("Cât timp trebuie să privești un loc ca să se schimbe anul (s)")]
        [SerializeField] float dwellSeconds = 1.0f;
        [Tooltip("Cât de departe de centrul privirii poate fi locul (grade)")]
        [SerializeField] float lookAngle = 16f;
        [SerializeField] float maxDistance = 240f;
        [Tooltip("Cât durează derularea anului spre un palat (s)")]
        [SerializeField] float rollSeconds = 1.3f;
        [Tooltip("Cât durează construcția unui palat (s)")]
        [SerializeField] float buildSeconds = 4.5f;   // nume nou: scena păstra 1,5 s
        [SerializeField] float noteSeconds = 7f;
        [Tooltip("Cât stă fiecare moment al Catedralei (1936, 1938) înainte de următorul (s)")]
        [SerializeField] float cathedralMomentSeconds = 6.5f;   // nume nou: scena păstra 4,5 s

        /// <summary>Anul arătat acum în Trecut.</summary>
        public int Year { get; private set; }

        class Entry
        {
            public PalaceSpec Spec;
            public PalaceGeometry Geometry;
            public double Lat, Lon;
            public GameObject Anchor;
            public PalaceView View;
            public float ShownAt = -1f;
            public float Reveal = -1f;
            public bool NoteShown;
        }

        readonly List<Entry> entries = new List<Entry>();

        /// <summary>Câte palate are piața (PalaceCatalog.Palaces, în aceeași ordine).</summary>
        public int PalaceCount => entries.Count;

        /// <summary>
        /// Ancora palatului cu numărul dat, dacă palatul se vede acum (altfel null); reveal = cât s-a construit (0..1).
        /// Oamenii de pe trotuar (Promenade1900) apar abia după ce palatul e gata.
        /// </summary>
        public Transform PalaceShown(int index, out float reveal)
        {
            reveal = 0f;
            if (index < 0 || index >= entries.Count) return null;
            var e = entries[index];
            if (e.View == null || e.Anchor == null || !e.View.gameObject.activeInHierarchy) return null;
            reveal = e.Reveal;
            return e.Anchor.transform;
        }

        // Catedrala: trei momente (temelia 1936, schelele 1938, sfințirea 1946) și „cerul pictat” peste cea de azi.
        const int CathedralId = -1;
        GameObject cathedralAnchor, cathedralMask;
        readonly GameObject[] cathedralPhases = new GameObject[3];
        PalaceGeometry[] cathedralGeometry;
        int cathedralShown = -1;
        float cathedralReveal;
        float cathedralShownAt;
        int cathedralStage;
        float cathedralNextAt;
        bool operaNotePending;
        bool[] emptyNoteShown;
        bool active, resolving;
        float nextResolve;
        int focus = int.MinValue, handled = int.MinValue;
        float focusSince;

        void Start()
        {
            Year = startYear;
            foreach (var spec in PalaceCatalog.Palaces)
            {
                PalaceCatalog.Origin(spec, out double lat, out double lon);
                entries.Add(new Entry { Spec = spec, Geometry = PalaceBuilder.Build(spec), Lat = lat, Lon = lon });
            }
            emptyNoteShown = new bool[PalaceCatalog.Empty.Length];
            cathedralGeometry = new[]
            {
                CathedralBuilder.Build(CathedralPhase.Foundation),
                CathedralBuilder.Build(CathedralPhase.Scaffold),
                CathedralBuilder.Build(CathedralPhase.Complete),
            };
            if (mainView != null)
            {
                mainView.YearTapped += BackToStart;
                mainView.PastYearPicked += OnPastYearPicked;
            }
            if (arCamera == null) arCamera = Camera.main;
            AnchorStand.Tracker = tracker;
            AnchorStand.Cam = arCamera;
        }

        void OnDestroy()
        {
            if (mainView != null)
            {
                mainView.YearTapped -= BackToStart;
                mainView.PastYearPicked -= OnPastYearPicked;
            }
        }

        void Update()
        {
            if (past == null || tracker == null) return;
            if (!tracker.Running)
            {
                Forget();
                return;
            }

            bool on = past.Active;
            if (on && !active)
            {
                // Trecerea în timp (PastTransition) derulează anul până la 1900 (sau până la 1989, dacă de acolo s-a cerut).
                active = true;
                Year = startYear;
                if (mainView != null) mainView.SetPastEra(true);
                focus = handled = int.MinValue;
                // Textele și alinierea comună corectate din admin (dacă serverul răspunde).
                StartCoroutine(PastContent.Refresh());
                if (pending1989) StartCoroutine(Enter1989Soon());
            }
            else if (!on && active)
            {
                active = false;
                if (mainView != null) mainView.SetPastEra(false);
                foreach (var e in entries) Show(e, false);
                ShowCathedral(-1);
                cathedralStage = 0;
                past.OperaHidden = pending1989;
                for (int i = 0; i < emptyNoteShown.Length; i++) emptyNoteShown[i] = false;
                foreach (var e in entries) e.NoteShown = false;
            }
            if (!active) return;

            if (!resolving && Time.realtimeSinceStartup >= nextResolve && NeedsAnchors())
                StartCoroutine(ResolveAll());

            if (Year == Revolution1989.Year)
            {
                // În 1989 clădirile sunt cele de azi (cele reale): fără suprapuneri; scena e în Revolution1989.
                foreach (var e in entries) Show(e, false);
                ShowCathedral(-1);
                return;
            }
            foreach (var e in entries) Show(e, e.Anchor != null && e.Spec.Year <= Year);
            CathedralSequence();
            ShowCathedral(cathedralAnchor == null ? -1 : Year >= 1946 ? 2 : Year >= 1938 ? 1 : Year >= 1936 ? 0 : -1);
            Look();
        }

        // ---------------------------------------------------------------- privirea

        void Look()
        {
            if (arCamera == null) return;
            var cam = arCamera.transform;
            var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) { focus = int.MinValue; return; }

            int best = int.MinValue;
            float bestAngle = lookAngle;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Anchor == null) continue;
                Consider(e.Anchor.transform.TransformPoint(e.Geometry.Focus), i, cam.position, forward, ref best, ref bestAngle);
            }
            if (cathedralAnchor != null)
                Consider(cathedralAnchor.transform.TransformPoint(cathedralGeometry[2].Focus), CathedralId, cam.position, forward, ref best, ref bestAngle);
            var reference = ReferenceAnchor();
            if (reference != null)
            {
                for (int k = 0; k < PalaceCatalog.Empty.Length; k++)
                {
                    var spot = PalaceCatalog.Empty[k];
                    var local = PalaceCatalog.ToLocal(spot.Lat, spot.Lon, reference.Lat, reference.Lon) + Vector3.up * 10f;
                    Consider(reference.Anchor.transform.TransformPoint(local), -(k + 2), cam.position, forward, ref best, ref bestAngle);
                }
            }

            if (best == int.MinValue) { focus = int.MinValue; return; }
            if (best != focus)
            {
                focus = best;
                focusSince = Time.realtimeSinceStartup;
                return;
            }
            if (handled == focus || Time.realtimeSinceStartup - focusSince < dwellSeconds) return;
            handled = focus;

            if (focus == CathedralId)
            {
                if (Year < 1946 && cathedralStage == 0) StartCathedral();
            }
            else if (focus >= 0)
            {
                var e = entries[focus];
                if (e.Spec.Year > Year) AdvanceTo(e.Spec.Year);
                if (!e.NoteShown)
                {
                    e.NoteShown = true;
                    Note(e.Spec.Name, e.Spec.Note, noteSeconds);
                }
            }
            else
            {
                int k = -focus - 2;
                var spot = PalaceCatalog.Empty[k];
                if (Year < spot.UntilYear && !emptyNoteShown[k])
                {
                    emptyNoteShown[k] = true;
                    Note("Piața Victoriei", spot.Note, noteSeconds);
                }
            }
        }

        void Consider(Vector3 target, int id, Vector3 eye, Vector3 forward, ref int best, ref float bestAngle)
        {
            var to = target - eye;
            if (to.magnitude > maxDistance) return;
            var flat = Vector3.ProjectOnPlane(to, Vector3.up);
            if (flat.sqrMagnitude < 1f) return;
            float angle = Vector3.Angle(forward, flat);
            if (angle < bestAngle)
            {
                bestAngle = angle;
                best = id;
            }
        }

        Entry ReferenceAnchor()
        {
            foreach (var e in entries) if (e.Anchor != null) return e;
            return null;
        }

        void AdvanceTo(int year)
        {
            if (mainView != null) mainView.RollYear(Year, year, rollSeconds);
            TestLog.Add($"Trecut: {Year} → {year}");
            if (Year < 1920 && year >= 1920)
            {
                // După incendiul din 1920, Opera are fațada de azi: o lăsăm pe cea reală, fără suprapunere.
                past.OperaHidden = true;
                operaNotePending = true;
            }
            Year = year;
            if (transition != null) transition.Pulse(0.55f);
        }

        // ---------------------------------------------------------------- 1989

        bool pending1989;

        /// <summary>Ancora Catedralei (pentru lumânările din 1989).</summary>
        public GameObject CathedralAnchor => cathedralAnchor;

        /// <summary>O notiță venită din altă parte (scena din 1989).</summary>
        public void ShowNote(string title, string text, float seconds) => Note(title, text, seconds);

        /// <summary>O notiță cu alt an pe ștampilă (clădirea Electro, 1976; MECIPT-1, 1961).</summary>
        public void ShowNoteAt(string title, int year, string text, float seconds) => Note(title, text, seconds, year);

        /// <summary>Materialele fațadelor (aceleași ca la Operă și la palate), pentru celelalte locuri ale Trecutului.</summary>
        public Material[] BodyMaterials => bodyMaterials;

        /// <summary>Cursorul timpului: 1989 (punctul liliac) sau înapoi la 1900.</summary>
        void OnPastYearPicked(int year)
        {
            if (year == Revolution1989.Year)
            {
                pending1989 = true;
                if (past != null) past.OperaHidden = true;   // nu mai construim Opera din 1900
                if (active) Enter1989();
            }
            else
            {
                pending1989 = false;
                if (active && Year == Revolution1989.Year) BackToStart();
                else if (!active && past != null) past.OperaHidden = false;
            }
        }

        IEnumerator Enter1989Soon()
        {
            // Lăsăm întâi trecerea în timp să pornească (ea derulează spre 1900), apoi o îndreptăm spre 1989.
            yield return null;
            if (active && pending1989) Enter1989(System.DateTime.Now.Year);
        }

        void Enter1989(int from = 0)
        {
            if (Year == Revolution1989.Year) return;
            if (mainView != null) mainView.RollYear(from != 0 ? from : Year, Revolution1989.Year, rollSeconds);
            TestLog.Add($"Trecut: {Year} → {Revolution1989.Year}");
            Year = Revolution1989.Year;
            past.OperaHidden = true;
            cathedralStage = 0;
            handled = focus = int.MinValue;
            if (transition != null) transition.Pulse(0.6f);
            StartCoroutine(Note1989());
        }

        IEnumerator Note1989()
        {
            yield return new WaitForSecondsRealtime(rollSeconds + 0.6f);
            if (active && Year == Revolution1989.Year)
                Note(Revolution1989.OperaTitle, Revolution1989.OperaNote, noteSeconds + 3f);
        }

        void BackToStart()
        {
            if (!active || Year == startYear) return;
            bool from1989 = Year == Revolution1989.Year;
            pending1989 = false;
            if (from1989 && mainView != null) mainView.SetAt1989(false);
            if (mainView != null) mainView.RollYear(Year, startYear, rollSeconds);
            Year = startYear;
            handled = int.MinValue;
            cathedralStage = 0;
            past.OperaHidden = false;
            if (transition != null) transition.Pulse(0.4f);
        }

        /// <summary>O notiță nouă (clădirea sau momentul la care privești): titlu, an, text. Ghidul vocal o povestește.</summary>
        public event System.Action<string, int, string> NoteShown;
        /// <summary>Cât întoarce true, momentele Catedralei nu trec mai departe (ghidul încă vorbește).</summary>
        public System.Func<bool> HoldMoments;
        public string LastNoteTitle { get; private set; }
        public int LastNoteYear { get; private set; }
        public string LastNoteText { get; private set; }
        /// <summary>Ultima notiță a Catedralei a avut și povestea Operei arse în 1920.</summary>
        public bool LastNoteWithOpera1920 { get; private set; }
        bool withOpera1920;

        void Note(string title, string text, float seconds, int year = 0)
        {
            if (year == 0) year = Year;
            if (title != "Catedrala Mitropolitană") text = PastContent.Note(title, text);   // Catedrala: în CathedralNote
            LastNoteTitle = title;
            LastNoteYear = year;
            LastNoteText = text;
            LastNoteWithOpera1920 = withOpera1920;
            withOpera1920 = false;
            NoteShown?.Invoke(title, year, text);
            if (mainView != null) mainView.ShowPostcard(title, year, text, seconds);
            else if (router != null) router.Toast(text, seconds);
        }

        // ---------------------------------------------------------------- Catedrala

        void StartCathedral()
        {
            if (Year < 1936)
            {
                AdvanceTo(1936);
                cathedralStage = 1;
                CathedralNote(CathedralData.Note1936);
                cathedralNextAt = Time.realtimeSinceStartup + cathedralMomentSeconds;
            }
            else if (Year < 1938)
            {
                cathedralStage = 1;
                cathedralNextAt = Time.realtimeSinceStartup;
            }
            else
            {
                cathedralStage = 2;
                cathedralNextAt = Time.realtimeSinceStartup;
            }
        }

        // Momentele Catedralei se derulează singure, unul după altul, ca un film accelerat.
        void CathedralSequence()
        {
            if (cathedralStage == 0 || Time.realtimeSinceStartup < cathedralNextAt) return;
            // Cu ghidul pornit, momentul următor așteaptă până termină de povestit (plus o mică pauză).
            if (HoldMoments != null && HoldMoments())
            {
                cathedralNextAt = Time.realtimeSinceStartup + 1.2f;
                return;
            }
            if (cathedralStage == 1)
            {
                AdvanceTo(1938);
                CathedralNote(CathedralData.Note1938);
                cathedralStage = 2;
                cathedralNextAt = Time.realtimeSinceStartup + cathedralMomentSeconds;
            }
            else
            {
                AdvanceTo(1946);
                cathedralStage = 0;
                CathedralNote(CathedralData.Note1946);
            }
        }

        void CathedralNote(string text)
        {
            text = PastContent.Note(PastContent.KeyFor("Catedrala Mitropolitană", Year), text);
            if (operaNotePending)
            {
                text = text.TrimEnd() + " " + PastContent.Note("Opera 1920", CathedralData.NoteOpera1920).Trim();
                operaNotePending = false;
                withOpera1920 = true;
            }
            Note("Catedrala Mitropolitană", text, cathedralStage == 0 ? noteSeconds : cathedralMomentSeconds);
        }

        void ShowCathedral(int phase)
        {
            if (phase != cathedralShown)
            {
                for (int i = 0; i < cathedralPhases.Length; i++)
                    if (cathedralPhases[i] != null) cathedralPhases[i].SetActive(false);
                if (phase >= 0 && cathedralPhases[phase] == null) cathedralPhases[phase] = CreateCathedral(phase);
                if (phase >= 0 && cathedralPhases[phase] != null) cathedralPhases[phase].SetActive(true);
                // Catedrala de azi rămâne ascunsă în toate cele trei momente: altfel, în 1936 și 1938 se vedea
                // catedrala terminată prin șantier, iar în 1946 se vedeau două catedrale (testul din 7 dec).
                bool fresh = cathedralMask == null;
                if (fresh && phase >= 0) cathedralMask = CreateMask();
                if (cathedralMask != null)
                {
                    cathedralMask.SetActive(phase >= 0);
                    if (fresh && phase > 0) PastReveal.Apply(cathedralMask, 1f);
                }
                cathedralShown = phase;
                cathedralShownAt = Time.realtimeSinceStartup;
                cathedralReveal = 0f;
            }
            if (phase < 0 || cathedralPhases[phase] == null) return;

            // Fiecare moment se construiește din colț, cărămidă cu cărămidă; „cerul pictat” apare odată cu temelia.
            float t = PastReveal.Ease(Mathf.Clamp01((Time.realtimeSinceStartup - cathedralShownAt)
                / Mathf.Max(0.05f, Mathf.Min(buildSeconds, cathedralMomentSeconds * 0.85f))));
            var geometry = cathedralGeometry[phase];
            float height = phase == 0 ? 2.5f : phase == 1 ? 36f : CathedralData.CrossTop;
            var origin = geometry.SegmentStarts.Count > 0 ? geometry.SegmentStarts[0] : Vector3.zero;
            float span = BuildSpan(geometry, origin, height);
            if (t < 1f || cathedralReveal < 1f)
            {
                cathedralReveal = t;
                PastReveal.Apply(cathedralPhases[phase], t, origin, span);
                if (cathedralMask != null && phase == 0) PastReveal.Apply(cathedralMask, t);
            }
            if (t < 1f && transition != null)
                transition.EmitDustFront(cathedralAnchor.transform, geometry.SegmentStarts, geometry.SegmentEnds, height,
                    origin, FrontRadius(t, span), 200f);
        }

        /// <summary>Cât de departe de colț ajunge construcția: până la cel mai îndepărtat colț, sus.</summary>
        static float BuildSpan(PalaceGeometry g, Vector3 origin, float height)
        {
            float far = 1f;
            for (int i = 0; i < g.SegmentStarts.Count; i++)
            {
                far = Mathf.Max(far, Vector3.Distance(g.SegmentStarts[i], origin));
                far = Mathf.Max(far, Vector3.Distance(g.SegmentEnds[i], origin));
            }
            return Mathf.Sqrt(far * far + height * height);
        }

        /// <summary>Raza frontului construcției la progresul t (aceeași formulă ca în shaderul PastLit).</summary>
        static float FrontRadius(float t, float span) => Mathf.Max(0f, (t * 1.15f - 0.06f) / 0.88f) * span;

        GameObject CreateCathedral(int phase)
        {
            if (cathedralAnchor == null) return null;
            var go = new GameObject(phase == 0 ? "Catedrala 1936" : phase == 1 ? "Catedrala 1938" : "Catedrala 1946");
            go.transform.SetParent(cathedralAnchor.transform, false);
            go.SetActive(false);
            var spec = new PalaceSpec
            {
                Name = go.name,
                Wall = new Color(0.89f, 0.84f, 0.72f), Trim = new Color(0.60f, 0.30f, 0.20f),
                RoofColor = new Color(0.45f, 0.50f, 0.42f), Ornament = new Color(0.83f, 0.69f, 0.29f),
            };
            go.AddComponent<PalaceView>().Build(spec, cathedralGeometry[phase], bodyMaterials,
                new[] { awningMaterial, signMaterial, pavingMaterial, glowMaterial, tilesMaterial, flagMaterial });
            // Betonul temeliei, gri (în corpul Catedralei, „bosajele” sunt betonul).
            var renderer = go.GetComponentInChildren<MeshRenderer>(true);
            if (renderer != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", new Color(0.62f, 0.61f, 0.58f));
                renderer.SetPropertyBlock(block, (int)FacadeMaterial.Rustic);
                block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", new Color(0.42f, 0.32f, 0.22f));
                renderer.SetPropertyBlock(block, (int)FacadeMaterial.Shadow);
            }
            return go;
        }

        GameObject CreateMask()
        {
            if (cathedralAnchor == null || skyMaterial == null) return null;
            var data = CathedralBuilder.BuildMask();
            var all = new List<int>();
            foreach (var list in data.Triangles) all.AddRange(list);
            var mesh = new Mesh { name = "Catedrala (cer pictat)" };
            mesh.SetVertices(data.Vertices);
            mesh.SetNormals(data.Normals);
            mesh.SetTriangles(all, 0, true);
            var go = new GameObject("Catedrala de azi, ascunsă");
            go.transform.SetParent(cathedralAnchor.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = skyMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Toată catedrala de azi, de la pământ (materialul nu pictează nimic până nu primește o înălțime).
            PastReveal.SetFloat(go, "_ClipBelowY", -100000f);
            return go;
        }

        // ---------------------------------------------------------------- afișarea

        void Show(Entry e, bool on)
        {
            if (on && e.View == null) Create(e);
            if (e.View == null) return;
            var go = e.View.gameObject;
            if (on && !go.activeSelf)
            {
                go.SetActive(true);
                e.ShownAt = Time.realtimeSinceStartup;
            }
            else if (!on && go.activeSelf)
            {
                go.SetActive(false);
            }
            if (!on) return;

            // Se construiește cărămidă cu cărămidă din colțul primei laturi; praful auriu pe frontul care înaintează.
            float t = PastReveal.Ease(Mathf.Clamp01((Time.realtimeSinceStartup - e.ShownAt - 0.25f) / Mathf.Max(0.05f, buildSeconds)));
            var origin = e.Geometry.SegmentStarts.Count > 0 ? e.Geometry.SegmentStarts[0] : Vector3.zero;
            float span = BuildSpan(e.Geometry, origin, e.Spec.Height);
            if (t != e.Reveal || t <= 0f)
            {
                e.Reveal = t;
                PastReveal.Apply(go, t, origin, span);
            }
            if (t > 0f && t < 1f && transition != null)
                transition.EmitDustFront(e.Anchor.transform, e.Geometry.SegmentStarts, e.Geometry.SegmentEnds, e.Spec.Height,
                    origin, FrontRadius(t, span), 160f);
        }

        void Create(Entry e)
        {
            if (e.Anchor == null) return;
            var go = new GameObject(e.Spec.Name);
            go.transform.SetParent(e.Anchor.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.SetActive(false);
            var view = go.AddComponent<PalaceView>();
            view.Build(e.Spec, e.Geometry, bodyMaterials,
                new[] { awningMaterial, signMaterial, pavingMaterial, glowMaterial, tilesMaterial, flagMaterial });
            e.View = view;
        }

        // ---------------------------------------------------------------- ancorele

        /// <summary>Lipsește o ancoră sau localizarea s-a îmbunătățit mult față de cea a unei ancore.</summary>
        bool NeedsAnchors()
        {
            if (cathedralAnchor == null || entries.Exists(e => e.Anchor == null)) return true;
            if (!tracker.Fix.HasValue) return false;
            var fix = tracker.Fix.Value;
            if (Better(cathedralAnchor, fix)) return true;
            return entries.Exists(e => Better(e.Anchor, fix));
        }

        static bool Better(GameObject anchor, GeoFix fix)
        {
            var stand = anchor != null ? anchor.GetComponent<AnchorStand>() : null;
            return stand != null && stand.WantsBetter(fix);
        }

        /// <summary>
        /// Ancorele ARCore (pe teren) pentru palate și Catedrală, fiecare sub un AnchorStand care ține clădirea pe
        /// pământ, dreaptă și liniștită. Când localizarea devine mult mai bună, ancora se refăce și clădirea alunecă
        /// lin în locul corect.
        /// </summary>
        IEnumerator ResolveAll()
        {
            resolving = true;
            foreach (var e in entries)
            {
                if (!tracker.Running || !tracker.Fix.HasValue) break;
                var fix = tracker.Fix.Value;
                if (e.Anchor != null && !Better(e.Anchor, fix)) continue;
                GameObject raw = null;
                bool fallback = false;
                yield return Resolve(e.Lat, e.Lon, fix, (g, f) => { raw = g; fallback = f; });
                if (!tracker.Running)
                {
                    if (raw != null) Destroy(raw);
                    break;
                }
                if (raw == null) continue;
                if (e.Anchor == null) e.Anchor = AnchorStand.Create(e.Spec.Name + " (ancoră)", raw, fix, fallback, e.Spec.Name).gameObject;
                else e.Anchor.GetComponent<AnchorStand>().Replace(raw, fix, fallback);
            }
            if (tracker.Running && tracker.Fix.HasValue && (cathedralAnchor == null || Better(cathedralAnchor, tracker.Fix.Value)))
            {
                var fix = tracker.Fix.Value;
                GameObject raw = null;
                bool fallback = false;
                yield return Resolve(CathedralData.Lat, CathedralData.Lon, fix, (g, f) => { raw = g; fallback = f; });
                if (!tracker.Running) { if (raw != null) Destroy(raw); }
                else if (raw != null)
                {
                    if (cathedralAnchor == null) cathedralAnchor = AnchorStand.Create("Catedrala (ancoră)", raw, fix, fallback, "Catedrala").gameObject;
                    else cathedralAnchor.GetComponent<AnchorStand>().Replace(raw, fix, fallback);
                }
            }
            int ok = entries.FindAll(x => x.Anchor != null).Count;
            TestLog.Add($"Palatele din 1912–1914: {ok} din {entries.Count} ancorate; Catedrala: {(cathedralAnchor != null ? "ancorată" : "neancorată")}");
            resolving = false;
            // Ce n-a mers (sau o ancoră mai bună) se mai încearcă peste câteva secunde, nu la fiecare cadru.
            nextResolve = Time.realtimeSinceStartup + 6f;
        }

        IEnumerator Resolve(double lat, double lon, GeoFix fix, System.Action<GameObject, bool> done)
        {
            var promise = anchorManager.ResolveAnchorOnTerrainAsync(lat, lon, 0, Quaternion.identity);
            yield return promise;
            var r = promise.State == PromiseState.Done ? promise.Result : null;
            if (r != null && r.TerrainAnchorState == TerrainAnchorState.Success && r.Anchor != null)
            {
                done(r.Anchor.gameObject, false);
                yield break;
            }
            var fallback = anchorManager.AddAnchor(lat, lon, fix.Altitude - 1.4, Quaternion.identity);
            done(fallback != null ? fallback.gameObject : null, true);
        }

        void Forget()
        {
            foreach (var e in entries)
            {
                if (e.Anchor != null) Destroy(e.Anchor);
                e.Anchor = null;
                e.View = null;
                e.NoteShown = false;
            }
            if (cathedralAnchor != null) Destroy(cathedralAnchor);
            cathedralAnchor = null;
            AnchorStand.ResetGround();
            cathedralMask = null;
            for (int i = 0; i < cathedralPhases.Length; i++) cathedralPhases[i] = null;
            cathedralShown = -1;
            cathedralStage = 0;
            operaNotePending = false;
            if (past != null) past.OperaHidden = false;
            if (mainView != null) mainView.SetPastEra(false);
            active = false;
            resolving = false;
            StopAllCoroutines();
            Year = startYear;
        }
    }
}
