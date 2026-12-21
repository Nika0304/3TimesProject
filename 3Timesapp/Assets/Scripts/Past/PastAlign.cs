using System.Collections.Generic;
using ThreeTimes.Data;
using ThreeTimes.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Alinierea pe loc: dacă GPS-ul pune o clădire veche puțin alături, o muți cu degetul peste cea reală.
    /// Butonul cu țintă (sus, doar în Trecut) sau „Aliniază clădirile” din meniu deschide panoul de jos. Se aliniază
    /// clădirea spre care te uiți (Opera, un palat sau Catedrala); „Altă clădire” trece la următoarea.
    ///  - un deget: tragi clădirea pe pământ (o urmează exact pe sub deget);
    ///  - două degete: o rotești (ca pe o hartă);
    ///  - „Sus” / „Jos”: câte 25 cm; „De la zero”: renunți la corectură; „Gata”: se ține minte (AlignStore).
    /// În Editor: mouse-ul stânga mută, rotița rotește.
    /// Se pornește singur la încărcarea scenei.
    /// </summary>
    public class PastAlign : MonoBehaviour
    {
        PastManager past;
        UIRouter router;
        Camera cam;
        VisualElement root, panel;
        Label title;
        bool aligning;

        Target current;
        readonly List<Target> candidates = new List<Target>();
        float nextPick;
        bool locked;          // ales cu „Altă clădire”: nu se mai schimbă după privire
        bool dragging;
        Vector2 lastA, lastB;
        int lastCount;

        class Target
        {
            public string Id, Name;
            public Transform Pivot;
            public Quaternion Base;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<PastAlign>() != null) return;
            new GameObject("Aliniere pe loc").AddComponent<PastAlign>();
        }

        void Start()
        {
            past = FindFirstObjectByType<PastManager>();
            router = FindFirstObjectByType<UIRouter>();
            cam = Camera.main;
            var doc = FindFirstObjectByType<UIDocument>();
            root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return;
            panel = root.Q("align-panel");
            title = root.Q<Label>("align-title");
            Bind("align-button", Open);
            Bind("menu-align", () =>
            {
                var menu = root.Q("screen-menu");
                if (menu != null) UIRouter.SetVisible(menu, false);
                Open();
            });
            Bind("align-up", () => Nudge(new Vector4(0f, 0.25f, 0f, 0f)));
            Bind("align-down", () => Nudge(new Vector4(0f, -0.25f, 0f, 0f)));
            Bind("align-reset", ResetCurrent);
            Bind("align-next", Next);
            Bind("align-done", Close);
        }

        void Bind(string name, System.Action action)
        {
            var b = root.Q<Button>(name);
            if (b != null) b.clicked += action;
        }

        void Open()
        {
            if ((past == null || !past.Active) && !PastPlaces.UptActive)
            {
                Toast("Intră în Trecut, lângă Operă, ca să aliniezi clădirile vechi.", 3.5f);
                return;
            }
            aligning = true;
            locked = false;
            current = null;
            AnchorStand.Snappy = true;
            if (panel != null) UIRouter.SetVisible(panel, true);
            Pick(true);
            TestLog.Add("Aliniere: pornită");
        }

        void Close()
        {
            aligning = false;
            dragging = false;
            AnchorStand.Snappy = false;
            AlignStore.Save();
            // Alinierile schimbate ajung și în admin („Alinieri făcute pe telefoane”), de unde pot deveni comune.
            foreach (var id in changed)
                if (AlignStore.HasLocal(id)) StartCoroutine(PastContent.SendAlignment(id, AlignStore.Get(id)));
            changed.Clear();
            if (panel != null) UIRouter.SetVisible(panel, false);
            if (current != null)
            {
                var o = AlignStore.Get(current.Id);
                TestLog.Add($"Aliniere {current.Id}: {o.x:0.0} / {o.y:0.0} / {o.z:0.0} m, {o.w:0.0}°");
            }
            Toast("Am ținut minte poziția. La următoarea vizită clădirile apar direct aici.", 3.5f);
        }

        void Update()
        {
            if (!aligning) return;
            if (cam == null) cam = Camera.main;
            if ((past == null || !past.Active) && !PastPlaces.UptActive)
            {
                Close();
                return;
            }
            if (!dragging && !locked && Time.realtimeSinceStartup >= nextPick) Pick(false);
            Gestures();
        }

        // ---------------------------------------------------------------- ce clădire aliniem

        void Collect()
        {
            candidates.Clear();
            if (past != null && past.AlignRoot != null && past.Anchor != null)
                candidates.Add(new Target
                {
                    Id = PastManager.AlignId, Name = "Opera", Pivot = past.AlignRoot,
                    Base = Quaternion.Euler(0f, past.Anchor.eulerAngles.y, 0f),
                });
            foreach (var stand in FindObjectsByType<AnchorStand>(FindObjectsSortMode.None))
            {
                if (string.IsNullOrEmpty(stand.Id) || !Visible(stand.transform)) continue;
                candidates.Add(new Target { Id = stand.Id, Name = stand.Id, Pivot = stand.transform, Base = stand.BaseRotation });
            }
        }

        static bool Visible(Transform t)
        {
            for (int i = 0; i < t.childCount; i++)
                if (t.GetChild(i).gameObject.activeSelf) return true;
            return false;
        }

        /// <summary>Clădirea cea mai apropiată de mijlocul ecranului.</summary>
        void Pick(bool force)
        {
            nextPick = Time.realtimeSinceStartup + 0.4f;
            if (cam == null) return;
            Collect();
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            Target best = null;
            float bestAngle = 40f;
            foreach (var c in candidates)
            {
                var to = Vector3.ProjectOnPlane(c.Pivot.position - cam.transform.position, Vector3.up);
                if (to.magnitude > 450f) continue;
                float a = Vector3.Angle(forward, to);
                if (a < bestAngle) { bestAngle = a; best = c; }
            }
            if (best == null && force && candidates.Count > 0) best = candidates[0];
            if (best != null && (current == null || best.Id != current.Id)) current = best;
            else if (current != null)
            {
                // Același obiect: îi reîmprospătăm orientarea de bază (ancora se poate corecta între timp).
                foreach (var c in candidates) if (c.Id == current.Id) current = c;
            }
            ShowTitle();
        }

        void Next()
        {
            Collect();
            if (candidates.Count == 0) return;
            int i = current == null ? -1 : candidates.FindIndex(c => c.Id == current.Id);
            current = candidates[(i + 1) % candidates.Count];
            locked = true;
            ShowTitle();
        }

        void ShowTitle()
        {
            if (title == null) return;
            title.text = current == null ? "Îndreaptă telefonul spre o clădire veche" : "Aliniezi: " + current.Name;
        }

        // ---------------------------------------------------------------- degetele

        void Gestures()
        {
            if (current == null || current.Pivot == null) { dragging = false; return; }
            var points = new List<Vector2>(2);
            var screen = Touchscreen.current;
            if (screen != null)
                foreach (var touch in screen.touches)
                {
                    if (!touch.press.isPressed) continue;
                    var p = touch.position.ReadValue();
                    if (OverUi(p)) continue;
                    points.Add(p);
                    if (points.Count == 2) break;
                }
#if UNITY_EDITOR
            var mouse = Mouse.current;
            if (points.Count == 0 && mouse != null)
            {
                if (mouse.leftButton.isPressed && !OverUi(mouse.position.ReadValue())) points.Add(mouse.position.ReadValue());
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Nudge(new Vector4(0f, 0f, 0f, -Mathf.Sign(scroll) * 1.5f));
            }
#endif
            if (points.Count == 0 || points.Count != lastCount)
            {
                // Început (sau schimbarea numărului de degete): doar ținem minte unde sunt.
                dragging = points.Count > 0;
                lastCount = points.Count;
                if (points.Count > 0) lastA = points[0];
                if (points.Count > 1) lastB = points[1];
                return;
            }

            if (points.Count == 1)
            {
                // Mutare pe pământ: punctul de sub deget rămâne sub deget.
                if (Ground(lastA, out var from) && Ground(points[0], out var to))
                {
                    var delta = Vector3.ClampMagnitude(to - from, 6f);
                    var local = Quaternion.Inverse(current.Base) * delta;
                    Nudge(new Vector4(local.x, 0f, local.z, 0f));
                }
                lastA = points[0];
            }
            else
            {
                // Rotire: unghiul dintre cele două degete.
                float before = Mathf.Atan2(lastB.y - lastA.y, lastB.x - lastA.x) * Mathf.Rad2Deg;
                float now = Mathf.Atan2(points[1].y - points[0].y, points[1].x - points[0].x) * Mathf.Rad2Deg;
                float turn = Mathf.DeltaAngle(before, now);
                Nudge(new Vector4(0f, 0f, 0f, -turn));
                lastA = points[0];
                lastB = points[1];
            }
        }

        /// <summary>Panoul de jos și bara de sus nu mută clădirea.</summary>
        static bool OverUi(Vector2 p) => p.y < Screen.height * 0.3f || p.y > Screen.height * 0.86f;

        bool Ground(Vector2 screenPoint, out Vector3 hit)
        {
            hit = default;
            var ray = cam.ScreenPointToRay(screenPoint);
            var plane = new Plane(Vector3.up, current.Pivot.position);
            if (!plane.Raycast(ray, out float d) || d > 600f) return false;
            hit = ray.GetPoint(d);
            return true;
        }

        void Nudge(Vector4 change)
        {
            if (current == null) return;
            var o = AlignStore.Get(current.Id) + change;
            o.y = Mathf.Clamp(o.y, -8f, 8f);
            o.w = Mathf.Repeat(o.w + 180f, 360f) - 180f;
            AlignStore.Set(current.Id, o);
            changed.Add(current.Id);
        }

        readonly System.Collections.Generic.HashSet<string> changed = new System.Collections.Generic.HashSet<string>();

        void ResetCurrent()
        {
            if (current == null) return;
            AlignStore.ClearLocal(current.Id);
            changed.Remove(current.Id);
            Toast(current.Name + (AlignStore.Get(current.Id) == Vector4.zero
                ? ": poziția de la GPS, fără corectură."
                : ": poziția comună, stabilită de echipă."), 2.5f);
        }

        void Toast(string message, float seconds)
        {
            if (router != null) router.Toast(message, seconds);
            else Debug.Log("[3Times] " + message);
        }
    }
}
