using System.Collections;
using Google.XR.ARCoreExtensions;
using ThreeTimes.AR;
using ThreeTimes.Core;
using ThreeTimes.Data;
using ThreeTimes.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Al doilea loc al Trecutului: clădirea Electro a Politehnicii (Bd. Vasile Pârvan 2), în 1976, când a fost dată în
    /// folosință ca noul local al Facultății de Electrotehnică (arhitect Petru Svoboda). Cu cursorul pe Trecut, lângă
    /// clădire: trecerea în timp duce anul la 1976, clădirea se construiește cărămidă cu cărămidă peste cea de azi, apoi
    /// apar notițele (cu ghidul vocal): clădirea, bustul lui Traian Vuia (privindu-l) și primele calculatoare.
    /// Se ancorează pe teren, ca palatele (AnchorStand, cu aliniere „UPT Electro”).
    /// Se pornește singur la încărcarea scenei.
    /// </summary>
    public class UptElectro : MonoBehaviour
    {
        public const string AlignId = "UPT Electro";
        public const string BuildingTitle = "Clădirea Electro";
        public const string BuildingNote =
            "Dată în folosință în 1976, ca noul local al Facultății de Electrotehnică: trei corpuri, 21.350 m², " +
            "proiectate de arhitectul Petru Svoboda. Din ea s-au născut, în 1990, facultățile AC și ETC.";
        public const string VuiaTitle = "Bustul lui Traian Vuia";
        public const string VuiaNote =
            "Din 1970 până în 1991, Institutul Politehnic din Timișoara a purtat numele lui Traian Vuia, bănățeanul " +
            "care a zburat în 1906, la Paris, cu un aparat mai greu decât aerul.";
        public const string ComputersTitle = "Primele calculatoare";
        public const string ComputersNote =
            "1961: MECIPT-1, primul calculator construit într-o universitate din România. 1966: primul departament de " +
            "calculatoare din țară, la Electrotehnică. Vezi MECIPT-1 din Meniu → „MECIPT-1 în sală”.";

        [SerializeField] float visibleRadius = 260f;
        [SerializeField] float buildDelay = 1.6f;
        [SerializeField] float buildSeconds = 9f;
        [SerializeField] float noteSeconds = 8f;

        PastManager past;
        PastEra era;
        PastTransition transition;
        MainScreenView mainView;
        UIRouter router;
        GeospatialTracker tracker;
        ARAnchorManager anchorManager;
        Camera cam;

        GameObject anchor, view;
        ElectroBuilder.Geometry geometry;
        bool resolving, waitHint, active;
        float shownAt = -1f, lastReveal = -1f, nextNoteAt;
        int notesShown;
        bool vuiaShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<UptElectro>() != null) return;
            new GameObject("Trecut: clădirea Electro (UPT)").AddComponent<UptElectro>();
        }

        void Start()
        {
            past = FindFirstObjectByType<PastManager>();
            era = FindFirstObjectByType<PastEra>();
            transition = FindFirstObjectByType<PastTransition>();
            mainView = FindFirstObjectByType<MainScreenView>();
            router = FindFirstObjectByType<UIRouter>();
            tracker = FindFirstObjectByType<GeospatialTracker>();
            anchorManager = FindFirstObjectByType<ARAnchorManager>();
            cam = Camera.main;
        }

        void Update()
        {
            if (tracker == null || mainView == null || anchorManager == null) return;
            if (cam == null) cam = Camera.main;
            if (!tracker.Running)
            {
                Forget();
                SetActive(false);
                PastPlaces.NearUpt = false;
                return;
            }

            bool want = mainView.Mode == TimeMode.Past && !tracker.Simulated && tracker.Fix.HasValue;
            bool near = false;
            if (want)
            {
                var fix = tracker.Fix.Value;
                near = PastManager.Distance(fix.Latitude, fix.Longitude, ElectroBuilder.Lat, ElectroBuilder.Lon) <= visibleRadius;
            }
            PastPlaces.NearUpt = near;
            if (!near)
            {
                waitHint = false;
                SetActive(false);
                return;
            }

            if (anchor == null)
            {
                if (!tracker.IsPrecise)
                {
                    if (!waitHint)
                    {
                        waitHint = true;
                        Toast("Îndreaptă telefonul spre clădirea Electro și spre clădirile din jur câteva secunde.", 4f);
                    }
                    return;
                }
                if (!resolving) StartCoroutine(Resolve());
                return;
            }
            SetActive(true);
            Build();
            Notes();
        }

        void SetActive(bool on)
        {
            if (on == active) return;
            active = on;
            PastPlaces.UptActive = on;
            if (on)
            {
                shownAt = Time.realtimeSinceStartup;
                lastReveal = -1f;
                notesShown = 0;
                vuiaShown = false;
                nextNoteAt = float.MaxValue;
                if (mainView != null) mainView.SetPastEra(true);
                TestLog.Add("Trecut: clădirea Electro, 1976");
            }
            else
            {
                if (view != null) view.SetActive(false);
                if (mainView != null && (past == null || !past.Active) && !PastPlaces.MeciptActive) mainView.SetPastEra(false);
            }
        }

        // ---------------------------------------------------------------- clădirea

        void Build()
        {
            if (view == null)
            {
                var materials = era != null ? era.BodyMaterials : null;
                if (materials == null || materials.Length < FacadeMesh.MaterialCount) return;
                geometry = ElectroBuilder.Build();
                view = new GameObject("Electro 1976");
                view.transform.SetParent(anchor.transform, false);
                var mesh = new Mesh { name = "Electro 1976", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(geometry.Body.Vertices);
                mesh.SetNormals(geometry.Body.Normals);
                mesh.subMeshCount = FacadeMesh.MaterialCount;
                for (int i = 0; i < FacadeMesh.MaterialCount; i++) mesh.SetTriangles(geometry.Body.Triangles[i], i, false);
                mesh.RecalculateBounds();
                view.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = view.AddComponent<MeshRenderer>();
                r.sharedMaterials = materials;
                r.shadowCastingMode = ShadowCastingMode.Off;
                // Culorile: cărămidă roșiatică, beton deschis, soclu gri, acoperiș terasă închis.
                Tint(r, FacadeMaterial.Stone, new Color(0.62f, 0.36f, 0.27f));
                Tint(r, FacadeMaterial.Trim, new Color(0.86f, 0.85f, 0.81f));
                Tint(r, FacadeMaterial.Rustic, new Color(0.55f, 0.55f, 0.53f));
                Tint(r, FacadeMaterial.Roof, new Color(0.33f, 0.33f, 0.34f));
                TestLog.Add($"Electro 1976: {geometry.Body.TriangleCount} triunghiuri");
            }
            if (!view.activeSelf)
            {
                view.SetActive(true);
                shownAt = Time.realtimeSinceStartup;
                lastReveal = -1f;
            }
            float t = PastReveal.Ease(Mathf.Clamp01((Time.realtimeSinceStartup - shownAt - buildDelay) / buildSeconds));
            if (t != lastReveal || t <= 0f)
            {
                lastReveal = t;
                PastReveal.Apply(view, t, geometry.Origin, geometry.Span);
            }
            if (t > 0f && t < 1f && transition != null)
                transition.EmitDustFront(anchor.transform, geometry.SegmentStarts, geometry.SegmentEnds, 20f, geometry.Origin,
                    Mathf.Max(0f, (t * 1.15f - 0.06f) / 0.88f) * geometry.Span, 200f);
            if (t >= 1f && notesShown == 0 && nextNoteAt == float.MaxValue) nextNoteAt = Time.realtimeSinceStartup + 0.6f;
        }

        static void Tint(Renderer r, FacadeMaterial index, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            r.SetPropertyBlock(block, (int)index);
        }

        // ---------------------------------------------------------------- notițele

        void Notes()
        {
            if (era == null) return;
            bool speaking = GuideVoice.Instance != null && GuideVoice.Instance.Speaking;
            if (notesShown < 2 && Time.realtimeSinceStartup >= nextNoteAt && !speaking)
            {
                if (notesShown == 0) era.ShowNoteAt(BuildingTitle, 1976, BuildingNote, noteSeconds);
                else era.ShowNoteAt(ComputersTitle, 1966, ComputersNote, noteSeconds + 2f);
                notesShown++;
                nextNoteAt = Time.realtimeSinceStartup + noteSeconds + 6f;
            }
            // Privind bustul lui Traian Vuia (la vest de turn).
            if (!vuiaShown && notesShown > 0 && cam != null && anchor != null && !speaking)
            {
                var bust = anchor.transform.TransformPoint(PalaceCatalog.ToLocal(ElectroBuilder.VuiaLat, ElectroBuilder.VuiaLon,
                    ElectroBuilder.Lat, ElectroBuilder.Lon));
                var to = bust - cam.transform.position;
                float distance = new Vector2(to.x, to.z).magnitude;
                var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (distance > 3f && distance < 80f && forward.sqrMagnitude > 0.01f &&
                    Vector3.Angle(forward, Vector3.ProjectOnPlane(to, Vector3.up)) < 14f)
                {
                    vuiaShown = true;
                    era.ShowNoteAt(VuiaTitle, 1976, VuiaNote, noteSeconds);
                    nextNoteAt = Mathf.Max(nextNoteAt, Time.realtimeSinceStartup + noteSeconds + 4f);
                }
            }
        }

        // ---------------------------------------------------------------- ancora

        IEnumerator Resolve()
        {
            resolving = true;
            var fix = tracker.Fix.Value;
            var promise = anchorManager.ResolveAnchorOnTerrainAsync(ElectroBuilder.Lat, ElectroBuilder.Lon, 0, Quaternion.identity);
            yield return promise;
            GameObject raw = null;
            bool fallback = false;
            var r = promise.State == PromiseState.Done ? promise.Result : null;
            if (r != null && r.TerrainAnchorState == TerrainAnchorState.Success && r.Anchor != null) raw = r.Anchor.gameObject;
            else
            {
                var a = anchorManager.AddAnchor(ElectroBuilder.Lat, ElectroBuilder.Lon, fix.Altitude - 1.4, Quaternion.identity);
                raw = a != null ? a.gameObject : null;
                fallback = true;
            }
            if (!tracker.Running)
            {
                if (raw != null) Destroy(raw);
            }
            else if (raw != null)
            {
                anchor = AnchorStand.Create("UPT Electro (ancoră)", raw, fix, fallback, AlignId).gameObject;
                TestLog.Add("Electro: ancorată" + (fallback ? " (fără teren)" : ""));
            }
            yield return new WaitForSeconds(raw == null ? 4f : 0f);
            resolving = false;
        }

        void Forget()
        {
            if (anchor != null) Destroy(anchor);
            anchor = null;
            view = null;
        }

        void Toast(string message, float seconds)
        {
            if (router != null) router.Toast(message, seconds);
        }
    }
}
