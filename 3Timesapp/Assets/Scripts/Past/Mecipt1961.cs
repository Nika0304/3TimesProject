using System.Collections.Generic;
using ThreeTimes.AR;
using ThreeTimes.Core;
using ThreeTimes.Data;
using ThreeTimes.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ThreeTimes.Past
{
    /// <summary>
    /// MECIPT-1 într-o sală: Meniu → „MECIPT-1 în sală (1961)”, cu cursorul pe Trecut. Telefonul caută podeaua
    /// (planurile AR Foundation, fără localizare: merge și înăuntru); un contur arată unde va sta; atingi ecranul și
    /// calculatorul se montează piesă cu piesă, apoi pornește: tuburile se încing, becurile registrelor clipesc,
    /// se aude zumzetul. Anul trece la 1961, imaginea devine ca un film alb-negru; ghidul povestește.
    ///
    /// Forma e după descrierile publice (Muzeul UPT, arhiva UPT): ~2000 de tuburi electronice, „cam 4 dulapuri cu câte
    /// două uși”, memorie pe tambur magnetic, cititor de bandă perforată, imprimantă electromecanică; registre de
    /// 31 de biți (de aici cele 31 de becuri pe rând). Nu e o copie fidelă piesă cu piesă.
    /// Se pornește singur la încărcarea scenei.
    /// </summary>
    public class Mecipt1961 : MonoBehaviour
    {
        public const string Title = "MECIPT-1";
        public const string Note =
            "Pus în funcțiune pe 25 martie 1961: primul calculator construit într-o universitate din România. " +
            "Aproape 2000 de tuburi electronice, memorie pe tambur magnetic, cam 50 de operații pe secundă.";

        [SerializeField] float assembleSeconds = 5f;
        [SerializeField] float powerSeconds = 3.5f;
        [Range(0f, 1f)] [SerializeField] float humLevel = 0.45f;

        PastTransition transition;
        PastEra era;
        PastManager past;
        MainScreenView mainView;
        UIRouter router;
        GeospatialTracker tracker;
        Camera cam;
        VisualElement root, panel;
        Label hint;

        ARPlaneManager planes;
        ARRaycastManager raycaster;
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

        Material material;
        AudioClip humClip;
        AudioSource hum;
        GameObject machine, anchorGo;
        bool open, placing, noted;
        float placedAt = -1f;
        bool ghostOk;

        static readonly int RevealId = Shader.PropertyToID("_Reveal");
        static readonly int PowerId = Shader.PropertyToID("_Power");
        static readonly int GhostId = Shader.PropertyToID("_Ghost");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<Mecipt1961>() != null) return;
            new GameObject("Trecut: MECIPT-1 (1961)").AddComponent<Mecipt1961>();
        }

        void Start()
        {
            transition = FindFirstObjectByType<PastTransition>();
            era = FindFirstObjectByType<PastEra>();
            past = FindFirstObjectByType<PastManager>();
            mainView = FindFirstObjectByType<MainScreenView>();
            router = FindFirstObjectByType<UIRouter>();
            tracker = FindFirstObjectByType<GeospatialTracker>();
            cam = Camera.main;
            var m = Resources.Load<Material>("Past1900/Mecipt1961");
            if (m != null) material = new Material(m);
            else Debug.LogWarning("[3Times] MECIPT-1: lipsește materialul Past1900/Mecipt1961");
            humClip = Resources.Load<AudioClip>("Past1900/Mecipt1961");

            var doc = FindFirstObjectByType<UIDocument>();
            root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return;
            panel = root.Q("mecipt-panel");
            hint = root.Q<Label>("mecipt-hint");
            Bind("menu-mecipt", () =>
            {
                var menu = root.Q("screen-menu");
                if (menu != null) UIRouter.SetVisible(menu, false);
                Open();
            });
            Bind("mecipt-move", Move);
            Bind("mecipt-close", Close);
        }

        void Bind(string name, System.Action action)
        {
            var b = root.Q<Button>(name);
            if (b != null) b.clicked += action;
        }

        // ---------------------------------------------------------------- deschis / închis

        void Open()
        {
            if (mainView == null || mainView.Mode != TimeMode.Past)
            {
                Toast("Mută cursorul pe Trecut, apoi alege din nou MECIPT-1 din meniu.", 3.5f);
                return;
            }
            if (!Application.isEditor && (tracker == null || !tracker.Running))
            {
                Toast("Pornește camera, apoi alege din nou MECIPT-1 din meniu.", 3.5f);
                return;
            }
            if (material == null) return;
            open = true;
            if (panel != null) UIRouter.SetVisible(panel, true);
            Planes(true);
            if (machine == null) machine = BuildMachine();
            Move();
            TestLog.Add("MECIPT-1: caut podeaua");
        }

        void Move()
        {
            if (!open) return;
            placing = true;
            ghostOk = false;
            placedAt = -1f;
            noted = false;
            SetPlaced(false);
            Planes(true);
            if (anchorGo != null) { Destroy(anchorGo); anchorGo = null; }
            if (machine != null)
            {
                machine.transform.SetParent(null, true);
                machine.SetActive(false);
            }
            Hint("Îndreaptă telefonul spre podea și mișcă-l încet. Când apare conturul albastru, atinge ecranul.");
        }

        void Close()
        {
            open = false;
            placing = false;
            if (panel != null) UIRouter.SetVisible(panel, false);
            Planes(false);
            SetPlaced(false);
            if (anchorGo != null) { Destroy(anchorGo); anchorGo = null; }
            if (machine != null)
            {
                machine.transform.SetParent(null, true);
                machine.SetActive(false);
            }
        }

        /// <summary>MECIPT-1 e așezat (sau nu mai e): anul, filtrul și tema de epocă.</summary>
        void SetPlaced(bool on)
        {
            if (PastPlaces.MeciptActive == on) return;
            bool others = (past != null && past.Active) || PastPlaces.UptActive;
            PastPlaces.MeciptActive = on;
            if (on)
            {
                if (mainView != null) mainView.SetPastEra(true);
                // Dacă Trecutul se vedea deja (piața sau clădirea Electro), anul sare la 1961 cu un bliț mic;
                // altfel trecerea în timp pornește singură, până la 1961.
                if (others)
                {
                    if (mainView != null) mainView.RollYear(PastPlaces.UptActive ? 1976 : era != null ? era.Year : 1900, 1961, 1.3f);
                    if (transition != null) transition.Pulse(0.7f);
                }
            }
            else if (others)
            {
                if (mainView != null) mainView.RollYear(1961, PastPlaces.UptActive ? 1976 : era != null ? era.Year : 1900, 1.0f);
            }
            else if (mainView != null) mainView.SetPastEra(false);
        }

        void Planes(bool on)
        {
            if (on && planes == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null)
                {
                    planes = origin.GetComponent<ARPlaneManager>();
                    if (planes == null) planes = origin.gameObject.AddComponent<ARPlaneManager>();
                    raycaster = origin.GetComponent<ARRaycastManager>();
                    if (raycaster == null) raycaster = origin.gameObject.AddComponent<ARRaycastManager>();
                    planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
                }
            }
            if (planes != null) planes.enabled = on;
            if (raycaster != null) raycaster.enabled = on;
        }

        // ---------------------------------------------------------------- în fiecare cadru

        void Update()
        {
            if (cam == null) cam = Camera.main;
            if (open && (mainView == null || mainView.Mode != TimeMode.Past || (!Application.isEditor && tracker != null && !tracker.Running)))
                Close();
            if (!open) { Hum(false); return; }

            if (placing) Place();
            else Run();
        }

        void Place()
        {
            if (machine == null || cam == null) return;
            Pose pose;
            bool found = FindFloor(out pose);
            if (found)
            {
                // Cu fața (și pupitrul) spre tine.
                var toCam = Vector3.ProjectOnPlane(cam.transform.position - pose.position, Vector3.up);
                var rot = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam.normalized, Vector3.up) : Quaternion.identity;
                machine.transform.SetPositionAndRotation(pose.position, rot);
                if (!machine.activeSelf) machine.SetActive(true);
                SetFloat(GhostId, 1f);
                if (!ghostOk)
                {
                    ghostOk = true;
                    Hint("Atinge ecranul ca să-l așezi aici. Are cam 7 × 3 m: alege un loc liber.");
                }
            }
            else if (machine.activeSelf && !ghostOk) machine.SetActive(false);

            if (ghostOk && Tapped())
            {
                placing = false;
                Planes(false);
#pragma warning disable CS0618 // AddComponent<ARAnchor> e încă suportat în AR Foundation 6
                anchorGo = new GameObject("MECIPT-1 (ancoră)");
                anchorGo.transform.SetPositionAndRotation(machine.transform.position, machine.transform.rotation);
                if (!Application.isEditor) anchorGo.AddComponent<ARAnchor>();
#pragma warning restore CS0618
                machine.transform.SetParent(anchorGo.transform, true);
                placedAt = Time.realtimeSinceStartup;
                SetFloat(GhostId, 0f);
                SetFloat(RevealId, 0f);
                SetFloat(PowerId, 0f);
                SetPlaced(true);
                Hint("MECIPT-1, 1961. Plimbă-te în jurul lui. „Mută” îl pune în alt loc.");
                TestLog.Add("MECIPT-1: așezat");
            }
        }

        void Run()
        {
            if (placedAt < 0f || machine == null) return;
            float t = Time.realtimeSinceStartup - placedAt;
            float reveal = PastReveal.Ease(Mathf.Clamp01((t - 1.2f) / assembleSeconds));
            float power = Mathf.Clamp01((t - 1.2f - assembleSeconds) / powerSeconds);
            SetFloat(RevealId, reveal);
            SetFloat(PowerId, power);
            Hum(power > 0f);
            if (!noted && power >= 1f && era != null)
            {
                noted = true;
                era.ShowNoteAt(Title, 1961, Note, 10f);
            }
        }

        bool FindFloor(out Pose pose)
        {
            pose = new Pose();
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (raycaster != null && raycaster.enabled && raycaster.Raycast(center, hits, TrackableType.PlaneWithinPolygon))
            {
                foreach (var h in hits)
                {
                    var plane = planes != null ? planes.GetPlane(h.trackableId) : null;
                    if (plane != null && plane.alignment != PlaneAlignment.HorizontalUp) continue;
                    // Podeaua, nu o masă: la cel puțin 0,8 m sub telefon.
                    if (cam.transform.position.y - h.pose.position.y < 0.8f) continue;
                    pose = h.pose;
                    return true;
                }
            }
            if (Application.isEditor)
            {
                var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                pose = new Pose(cam.transform.position + f * 4f + Vector3.down * 1.45f, Quaternion.identity);
                return true;
            }
            return false;
        }

        static bool Tapped()
        {
            Vector2 p;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) p = ts.primaryTouch.position.ReadValue();
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) p = Mouse.current.position.ReadValue();
            else return false;
            // Nu panoul de jos și nu bara de sus.
            return p.y > Screen.height * 0.32f && p.y < Screen.height * 0.86f;
        }

        void SetFloat(int id, float value)
        {
            if (material != null) material.SetFloat(id, value);
        }

        void Hum(bool on)
        {
            if (humClip == null) return;
            if (hum == null)
            {
                hum = gameObject.AddComponent<AudioSource>();
                hum.clip = humClip;
                hum.loop = true;
                hum.playOnAwake = false;
                hum.spatialBlend = 1f;
                hum.rolloffMode = AudioRolloffMode.Linear;
                hum.minDistance = 2f;
                hum.maxDistance = 18f;
                hum.volume = 0f;
            }
            if (machine != null) hum.transform.position = machine.transform.position + Vector3.up;
            float target = on ? humLevel : 0f;
            if (GuideVoice.Instance != null && GuideVoice.Instance.Speaking) target *= 0.35f;
            hum.volume = Mathf.MoveTowards(hum.volume, target, Time.deltaTime / 1.5f);
            if (hum.volume > 0f && !hum.isPlaying) hum.Play();
            else if (hum.volume <= 0f && hum.isPlaying) hum.Stop();
        }

        void Hint(string text)
        {
            if (hint != null) hint.text = text;
        }

        void Toast(string message, float seconds)
        {
            if (router != null) router.Toast(message, seconds);
        }

        // ---------------------------------------------------------------- calculatorul

        GameObject BuildMachine()
        {
            var m = MeciptMesh.Build();
            var go = new GameObject("MECIPT-1");
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go;
        }
    }
}
