using System;
using System.Collections.Generic;
using ThreeTimes.AR;
using ThreeTimes.Core;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Drumul prin cameră, pe traseu: pe jos apar săgeți de lumină (alb în mijloc, cu marginea în culoarea traseului),
    /// la ~1,8 m una de alta, până la oprirea următoare; o undă de lumină curge pe ele spre oprire. Deasupra opririi
    /// stă un stâlp subțire de lumină, iar pe jos, la ea, un cerc care pulsează. Așa drumul se deosebește de urme
    /// (care plutesc la înălțimea ochilor, în culorile emoțiilor).
    ///
    /// Drumul vine din RouteCatalog (lat/lon). Îl punem în lumea AR cu poziția și orientarea camerei din ARCore
    /// (Geospatial): de unde ești și încotro privești. Ambele se netezesc, ca drumul să nu tremure; înălțimea e
    /// pământul de sub telefon (~1,45 m sub cameră). Se vede doar în Prezent, cu camera pornită și harta închisă.
    /// </summary>
    public class RouteTrail : MonoBehaviour
    {
        public static RouteTrail Instance { get; private set; }

        const float Spacing = 1.8f;      // m între săgeți
        const float Ahead = 45f;         // m de drum arătați în față
        const float EyeHeight = 1.45f;
        const float BeaconHeight = 7f;
        const float BeaconWidth = 1.1f;
        const float BeaconRange = 400f;  // m: de mai departe, stâlpul nu se mai vede
        const double TrustHorizontal = 20, TrustYaw = 25;

        /// <summary>Încotro e drumul față de unde privești, în grade (pozitiv = la dreapta); null dacă nu știm.</summary>
        public float? TargetAngle { get; private set; }

        MainScreenView main;
        GeospatialTracker tracker;
        Camera cam;
        GameObject holder;
        Mesh mesh;
        MeshRenderer meshRenderer;

        // Traseul, în metri față de primul punct al drumului (x = est, y = nord).
        RouteSpec geomFor;
        double refLat, refLon, cosRef;
        Vector2[] pts;
        float[] cum;
        float[] stopAlong;

        // Legătura dintre hartă și lumea AR: orientarea (în jurul verticalei) și punctul de pe hartă al originii AR.
        bool frameOk;
        float yaw;
        Vector2 origin;
        float groundY;
        bool hasGround;

        // Ce e desenat acum
        int builtNext = -2;
        Vector2 builtMe;
        float nextBuild;
        Vector2 target;
        bool hasTarget;

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector2> uv0 = new List<Vector2>();
        readonly List<Vector2> uv1 = new List<Vector2>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> tris = new List<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<RouteTrail>() != null) return;
            new GameObject("Drumul traseului (Prezent)").AddComponent<RouteTrail>();
        }

        void Awake() => Instance = this;

        void Start()
        {
            main = FindFirstObjectByType<MainScreenView>();
            tracker = FindFirstObjectByType<GeospatialTracker>();

            holder = new GameObject("Drumul (plasă)");
            holder.transform.SetParent(transform, false);
            mesh = new Mesh { name = "Drumul traseului" };
            mesh.MarkDynamic();
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = holder.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            var mat = Resources.Load<Material>("Present/RouteTrail");
            if (mat != null) meshRenderer.sharedMaterial = mat;
            else Debug.LogWarning("[3Times] Lipsește Resources/Present/RouteTrail.mat");
            holder.SetActive(false);
        }

        void Update()
        {
            var live = RouteGuide.Live;
            bool on = live != null && live.Walking && main != null && main.CameraOn && main.Mode == TimeMode.Present
                      && !main.MapOpen && tracker != null && tracker.Running;
            if (!on)
            {
                Hide();
                return;
            }
            if (cam == null) cam = Camera.main;
            if (cam == null) { Hide(); return; }

            Geometry(live.Current);
            UpdateGround();
            if (!UpdateFrame()) { Hide(); return; }

            // Pe hartă, unde ești (din poziția camerei în lumea AR, prin legătura netezită: nu tremură).
            Vector2 me = WorldToMap(cam.transform.position);

            int next = live.NextIndex;
            if (next != builtNext || (me - builtMe).sqrMagnitude > 0.6f * 0.6f || Time.realtimeSinceStartup >= nextBuild)
            {
                Build(live.Current, next, me);
                builtNext = next;
                builtMe = me;
                nextBuild = Time.realtimeSinceStartup + 0.5f;
            }

            holder.transform.SetPositionAndRotation(MapToWorld(Vector2.zero, groundY + 0.03f), Quaternion.Euler(0f, yaw, 0f));
            if (!holder.activeSelf) holder.SetActive(true);

            // Săgeata din card: spre un punct de pe drum, la ~8 m în față.
            if (hasTarget)
            {
                Vector3 to = MapToWorld(target, groundY) - cam.transform.position;
                to.y = 0f;
                Vector3 look = Flat(cam.transform);
                TargetAngle = to.sqrMagnitude > 0.01f && look.sqrMagnitude > 0.01f
                    ? Vector3.SignedAngle(look, to, Vector3.up)
                    : (float?)null;
            }
            else TargetAngle = null;
        }

        void Hide()
        {
            TargetAngle = null;
            if (holder != null && holder.activeSelf) holder.SetActive(false);
            builtNext = -2;
        }

        // ---------------------------------------------------------------- legătura hartă ↔ lume AR

        Vector2 ToMap(double lat, double lon) =>
            new Vector2((float)((lon - refLon) * cosRef * 111320.0), (float)((lat - refLat) * 110574.0));

        Vector3 MapToWorld(Vector2 p, float y)
        {
            Vector2 d = p - origin;
            Vector3 w = Quaternion.Euler(0f, yaw, 0f) * new Vector3(d.x, 0f, d.y);
            return new Vector3(w.x, y, w.z);
        }

        Vector2 WorldToMap(Vector3 w)
        {
            Vector3 m = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(w.x, 0f, w.z);
            return origin + new Vector2(m.x, m.z);
        }

        /// <summary>Direcția în care privește camera, culcată pe orizontală (sau „susul” ei, dacă privești în jos).</summary>
        static Vector3 Flat(Transform t)
        {
            Vector3 f = t.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.09f) { f = t.up; f.y = 0f; }
            return f;
        }

        bool UpdateFrame()
        {
            var fixOrNull = tracker.Fix;
            if (!fixOrNull.HasValue) return frameOk;
            var f = fixOrNull.Value;
            if (f.HorizontalAccuracy > TrustHorizontal || f.YawAccuracy > TrustYaw) return frameOk;

            // Orientarea: unde privește camera în lumea AR, față de unde privește pe glob (est-sus-nord).
            Vector3 fw = cam.transform.forward; fw.y = 0f;
            Vector3 fe = f.EunRotation * Vector3.forward; fe.y = 0f;
            if (fw.sqrMagnitude < 0.09f || fe.sqrMagnitude < 0.09f)
            {
                fw = cam.transform.up; fw.y = 0f;
                fe = f.EunRotation * Vector3.up; fe.y = 0f;
                if (fw.sqrMagnitude < 0.09f || fe.sqrMagnitude < 0.09f) return frameOk;
            }
            float targetYaw = Mathf.Atan2(fw.x, fw.z) * Mathf.Rad2Deg - Mathf.Atan2(fe.x, fe.z) * Mathf.Rad2Deg;

            Vector2 me = ToMap(f.Latitude, f.Longitude);
            Vector3 c = cam.transform.position;

            if (!frameOk)
            {
                yaw = targetYaw;
                origin = me - Rotate(new Vector2(c.x, c.z), -yaw);
                frameOk = true;
                return true;
            }

            // Netezim: orientarea în ~1 s, poziția în ~1,5 s (cu cât e mai precisă localizarea, cu atât mai repede).
            float trust = Mathf.Clamp01((float)(1.0 - f.HorizontalAccuracy / TrustHorizontal));
            float k = 1f - Mathf.Exp(-Time.deltaTime * Mathf.Lerp(0.3f, 1.2f, trust));
            yaw = Mathf.LerpAngle(yaw, targetYaw, k);
            Vector2 targetOrigin = me - Rotate(new Vector2(c.x, c.z), -yaw);
            if ((targetOrigin - origin).sqrMagnitude > 25f * 25f) origin = targetOrigin;
            else origin = Vector2.Lerp(origin, targetOrigin, k * 0.8f);
            return true;
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            // Aceeași rotire ca Quaternion.Euler(0, degrees, 0) aplicată pe (x, 0, y).
            float r = degrees * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            return new Vector2(v.x * cs + v.y * sn, -v.x * sn + v.y * cs);
        }

        void UpdateGround()
        {
            float y = cam.transform.position.y - EyeHeight;
            if (!hasGround) { groundY = y; hasGround = true; }
            else groundY = Mathf.Lerp(groundY, y, 1f - Mathf.Exp(-Time.deltaTime * 0.3f));
        }

        // ---------------------------------------------------------------- traseul pe hartă

        void Geometry(RouteSpec r)
        {
            if (r == geomFor) return;
            geomFor = r;
            frameOk = false;
            refLat = r.Path[0];
            refLon = r.Path[1];
            cosRef = Math.Cos(refLat * Math.PI / 180.0);
            int n = r.Path.Length / 2;
            pts = new Vector2[n];
            cum = new float[n];
            for (int i = 0; i < n; i++)
            {
                pts[i] = ToMap(r.Path[2 * i], r.Path[2 * i + 1]);
                cum[i] = i == 0 ? 0f : cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            }
            // Fiecare oprire, pe drum (în ordine: o caută doar după cea dinainte).
            stopAlong = new float[r.Stops.Length];
            float from = 0f;
            for (int s = 0; s < r.Stops.Length; s++)
            {
                stopAlong[s] = Project(ToMap(r.Stops[s].Lat, r.Stops[s].Lon), from, cum[n - 1], out _);
                from = stopAlong[s];
            }
        }

        /// <summary>Cel mai apropiat punct de pe drum, între două distanțe de-a lungul lui; întoarce distanța lui.</summary>
        float Project(Vector2 p, float lo, float hi, out float offPath)
        {
            float best = float.MaxValue, bestAlong = lo;
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                if (cum[i + 1] < lo - 0.5f || cum[i] > hi + 0.5f) continue;
                Vector2 a = pts[i], b = pts[i + 1], ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                float along = Mathf.Clamp(cum[i] + t * (cum[i + 1] - cum[i]), lo, hi);
                Vector2 q = PointAt(along, out _);
                float d = (p - q).sqrMagnitude;
                if (d < best) { best = d; bestAlong = along; }
            }
            offPath = Mathf.Sqrt(best);
            return bestAlong;
        }

        Vector2 PointAt(float along, out Vector2 dir)
        {
            int i = 0;
            while (i + 2 < pts.Length && cum[i + 1] < along) i++;
            Vector2 a = pts[i], b = pts[Mathf.Min(i + 1, pts.Length - 1)];
            float seg = cum[Mathf.Min(i + 1, pts.Length - 1)] - cum[i];
            float t = seg > 1e-4f ? Mathf.Clamp01((along - cum[i]) / seg) : 0f;
            dir = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : Vector2.up;
            return Vector2.Lerp(a, b, t);
        }

        // ---------------------------------------------------------------- plasa

        void Build(RouteSpec r, int next, Vector2 me)
        {
            verts.Clear(); uv0.Clear(); uv1.Clear(); colors.Clear(); tris.Clear();
            hasTarget = false;
            next = Mathf.Clamp(next, 0, r.Stops.Length - 1);
            Color col = r.Color;

            float lo = next > 0 ? stopAlong[next - 1] : 0f;
            float hi = stopAlong[next];
            Vector2 stop = PointAt(hi, out _);
            float meAlong = Project(me, lo, hi, out float off);

            // Departe de drum (>4 m): întâi o legătură dreaptă până la el.
            Vector2 join = PointAt(meAlong, out _);
            float travelled = 0f;   // m de la tine, de-a lungul a ce desenăm
            if (off > 4f)
            {
                Vector2 dir = (join - me).normalized;
                for (float s = 1.5f; s < off - 0.6f && s < Ahead; s += Spacing)
                    Chevron(me + dir * s, dir, s, s, col);
                travelled = off;
                if (!hasTarget) SetTarget(me + dir * Mathf.Min(8f, off));
            }

            // Pe drum: săgeți la poziții fixe de-a lungul lui (nu „înoată” când mergi).
            float first = Mathf.Ceil((meAlong + 0.6f) / Spacing) * Spacing;
            for (float a = first; a < hi - 1.2f; a += Spacing)
            {
                float fromMe = travelled + (a - meAlong);
                if (fromMe > Ahead) break;
                Vector2 p = PointAt(a, out Vector2 d);
                Chevron(p, d, a, fromMe, col);
                if (!hasTarget && fromMe >= 8f) SetTarget(p);
            }
            if (!hasTarget) SetTarget(stop);

            // Oprirea: stâlpul de lumină și cercul de pe jos.
            float toStop = Vector2.Distance(me, stop);
            if (toStop < BeaconRange)
            {
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BeaconRange * 0.7f, BeaconRange, toStop));
                // Foarte aproape, stâlpul se stinge (să nu-ți stea în față); rămâne cercul.
                float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 12f, toStop));
                Beacon(stop, col, fade * near);
                Ring(stop, col, fade);
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            // Nu tăiem plasa când nu e în cadru (stâlpul e înalt, săgețile pe jos): limite generoase.
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one * 10f);
        }

        void SetTarget(Vector2 p)
        {
            target = p;
            hasTarget = true;
        }

        void Chevron(Vector2 c, Vector2 d, float along, float fromMe, Color col)
        {
            // Apar încet de lângă tine, se sting spre capătul celor 45 m.
            float a = Mathf.InverseLerp(0.8f, 2.5f, fromMe) * (1f - Mathf.InverseLerp(Ahead - 12f, Ahead, fromMe));
            if (a <= 0.01f) return;
            col.a = a;
            Vector2 right = new Vector2(d.y, -d.x);
            const float hw = 0.42f, hl = 0.34f;
            Quad(c - right * hw - d * hl, c + right * hw - d * hl, c + right * hw + d * hl, c - right * hw + d * hl,
                 0f, col, along, 0f);
        }

        void Ring(Vector2 c, Color col, float alpha)
        {
            if (alpha <= 0.01f) return;
            col.a = alpha;
            const float h = 1.6f;
            Quad(c + new Vector2(-h, -h), c + new Vector2(h, -h), c + new Vector2(h, h), c + new Vector2(-h, h),
                 0.01f, col, 0f, 2f);
        }

        void Beacon(Vector2 c, Color col, float alpha)
        {
            if (alpha <= 0.01f) return;
            col.a = alpha;
            // Două panouri încrucișate: din orice parte se vede un stâlp.
            for (int k = 0; k < 2; k++)
            {
                Vector2 side = (k == 0 ? Vector2.right : Vector2.up) * (BeaconWidth * 0.5f);
                int b = verts.Count;
                AddVertex(new Vector3(c.x - side.x, 0f, c.y - side.y), new Vector2(0f, 0f), col, 0f, 1f);
                AddVertex(new Vector3(c.x + side.x, 0f, c.y + side.y), new Vector2(1f, 0f), col, 0f, 1f);
                AddVertex(new Vector3(c.x + side.x, BeaconHeight, c.y + side.y), new Vector2(1f, 1f), col, 0f, 1f);
                AddVertex(new Vector3(c.x - side.x, BeaconHeight, c.y - side.y), new Vector2(0f, 1f), col, 0f, 1f);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }
        }

        /// <summary>Un dreptunghi culcat pe jos (colțurile în ordine: stânga-spate, dreapta-spate, dreapta-față, stânga-față).</summary>
        void Quad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float lift, Color col, float along, float kind)
        {
            int b = verts.Count;
            AddVertex(new Vector3(p0.x, lift, p0.y), new Vector2(0f, 0f), col, along, kind);
            AddVertex(new Vector3(p1.x, lift, p1.y), new Vector2(1f, 0f), col, along, kind);
            AddVertex(new Vector3(p2.x, lift, p2.y), new Vector2(1f, 1f), col, along, kind);
            AddVertex(new Vector3(p3.x, lift, p3.y), new Vector2(0f, 1f), col, along, kind);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
        }

        /// <summary>Vârfurile sunt în cadrul hărții (x = est, z = nord, față de primul punct al drumului).</summary>
        void AddVertex(Vector3 p, Vector2 uv, Color col, float along, float kind)
        {
            verts.Add(p);
            uv0.Add(uv);
            uv1.Add(new Vector2(along, kind));
            colors.Add(col);
        }
    }
}
