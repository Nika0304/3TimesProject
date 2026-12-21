using System.Collections.Generic;
using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Clădirea Electro a Politehnicii (Bd. Vasile Pârvan 2), așa cum era nouă, în 1976: trei corpuri (B, turnul de 9
    /// etaje; A, de 4 etaje, spre bulevard; C, de 5 etaje, spre est). Contururile vin din OpenStreetMap (way 40892455,
    /// 40891717, 40891709; © OpenStreetMap contributors, ODbL). Fațada e o schemă tipică pentru clădirile de
    /// învățământ din anii '70: planșee de beton aparente (benzi deschise), cărămidă între ferestre (OSM:
    /// building:material = brick), ferestre mari în benzi, aticuri și acoperiș terasă. De potrivit cu fotografiile.
    /// Coordonatele: x est, y sus, z nord, în metri, față de mijlocul clădirii (Lat, Lon).
    /// </summary>
    public static class ElectroBuilder
    {
        public const double Lat = 45.7472706, Lon = 21.2270890;

        public class Part
        {
            public string Name;
            public double[] Outline;   // lat, lon, lat, lon, …
            public int Floors;
        }

        public static readonly Part[] Parts =
        {
            new Part
            {
                Name = "Corp B", Floors = 9,
                Outline = new[] { 45.7475229, 21.2264372, 45.7475211, 21.2262399, 45.7474213, 21.2262418, 45.7474184, 21.2259119,
                    45.7472914, 21.2259142, 45.7472927, 21.2260654, 45.7472404, 21.2260664, 45.7470922, 21.2260691,
                    45.7470941, 21.2262757, 45.7472041, 21.2262737, 45.7472056, 21.226443, 45.747354, 21.2264403 },
            },
            new Part
            {
                Name = "Corp A", Floors = 4,
                Outline = new[] { 45.7472374, 21.2274253, 45.7472532, 21.227425, 45.7472544, 21.2275501, 45.747367, 21.227548,
                    45.7473649, 21.2273117, 45.7473582, 21.226914, 45.747354, 21.2264403, 45.7472056, 21.226443,
                    45.7471842, 21.2264434, 45.747186, 21.2266399, 45.7471904, 21.2271241, 45.7471488, 21.2271249,
                    45.7471505, 21.2273165, 45.7472358, 21.227313 },
            },
            new Part
            {
                Name = "Corp C", Floors = 5,
                Outline = new[] { 45.7472374, 21.2274253, 45.7472358, 21.227313, 45.7471505, 21.2273165, 45.7470634, 21.2273182,
                    45.7470652, 21.227514, 45.7471157, 21.227513, 45.7471234, 21.2282663, 45.747246, 21.228264,
                    45.7472386, 21.2275522 },
            },
        };

        /// <summary>Bustul lui Traian Vuia (OSM node 7233178929), la vest de turn.</summary>
        public const double VuiaLat = 45.7471513, VuiaLon = 21.2257999;

        const float GroundFloor = 4.0f;   // parterul, mai înalt
        const float FloorHeight = 3.5f;
        const float Push = 0.3f;          // zidurile ies puțin în afara celor reale, ca să le acopere
        const float Recess = 0.14f;       // cât de adânci stau ferestrele

        public class Geometry
        {
            public readonly FacadeMesh Body = new FacadeMesh();
            public readonly List<Vector3> SegmentStarts = new List<Vector3>();
            public readonly List<Vector3> SegmentEnds = new List<Vector3>();
            public Vector3 Origin;
            public float Span;
        }

        public static float WallHeight(int floors) => GroundFloor + (floors - 1) * FloorHeight;

        public static Geometry Build()
        {
            var g = new Geometry();
            var polys = new List<List<Vector3>>();
            foreach (var p in Parts)
            {
                var pts = new List<Vector3>();
                for (int i = 0; i + 1 < p.Outline.Length; i += 2) pts.Add(PalaceCatalog.ToLocal(p.Outline[i], p.Outline[i + 1], Lat, Lon));
                if (SignedArea(pts) < 0f) pts.Reverse();   // în sens trigonometric (privit de sus): normala spre exterior = (dz, −dx)
                polys.Add(pts);
            }

            for (int k = 0; k < Parts.Length; k++)
            {
                var pts = polys[k];
                float h = WallHeight(Parts[k].Floors);
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i];
                    var b = pts[(i + 1) % pts.Count];
                    // Peretele dintre două corpuri: doar partea care trece de acoperișul vecinului (dacă trece).
                    float from = 0f;
                    for (int q = 0; q < Parts.Length; q++)
                    {
                        if (q == k) continue;
                        if (OnBoundary(a, polys[q]) && OnBoundary(b, polys[q]) && OnBoundary((a + b) * 0.5f, polys[q]))
                            from = Mathf.Max(from, WallHeight(Parts[q].Floors) + 0.9f);
                    }
                    if (from >= h) continue;
                    Wall(g, a, b, Parts[k].Floors, h, from);
                    if (from <= 0f) { g.SegmentStarts.Add(a); g.SegmentEnds.Add(b); }
                }
                // Colțurile: stâlpi de beton care închid rosturile dintre pereții împinși în afară.
                for (int i = 0; i < pts.Count; i++)
                {
                    var c = pts[i];
                    bool shared = false;
                    for (int q = 0; q < Parts.Length; q++) if (q != k && OnBoundary(c, polys[q])) shared = true;
                    if (shared) continue;
                    var prev = pts[(i + pts.Count - 1) % pts.Count];
                    var next = pts[(i + 1) % pts.Count];
                    var n1 = Outward(prev, c);
                    var n2 = Outward(c, next);
                    var at = c + (n1 + n2) * Push;
                    g.Body.Box(new Vector3(at.x - 0.25f, 0f, at.z - 0.25f), new Vector3(at.x + 0.25f, h + 0.9f, at.z + 0.25f), FacadeMaterial.Trim, true);
                }
                Roof(g.Body, pts, h + 0.45f);
            }

            // Construcția pornește din colțul de vest al turnului.
            var origin = new Vector3(float.MaxValue, 0f, 0f);
            foreach (var p in polys[0]) if (p.x < origin.x) origin = new Vector3(p.x, 0f, p.z);
            g.Origin = origin;
            float far = 1f;
            for (int k = 0; k < polys.Count; k++)
                foreach (var p in polys[k])
                    far = Mathf.Max(far, Vector3.Distance(p, origin) + WallHeight(Parts[k].Floors) * 0.6f);
            g.Span = far;
            return g;
        }

        static Vector3 Outward(Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            return new Vector3(d.z, 0f, -d.x);
        }

        // ---------------------------------------------------------------- un perete cu ferestre

        static void Wall(Geometry g, Vector3 a, Vector3 b, int floors, float h, float from)
        {
            var m = g.Body;
            float length = Vector3.Distance(a, b);
            if (length < 0.4f) return;
            var along = (b - a) / length;
            var n = new Vector3(along.z, 0f, -along.x);
            var o = a + n * Push;

            // Punctul (u de-a lungul zidului, y în sus, d spre exterior).
            System.Func<float, float, float, Vector3> P = (u, y, d) => o + along * u + Vector3.up * y + n * d;
            System.Action<float, float, float, float, float, FacadeMaterial> Face = (u0, u1, y0, y1, d, mat) =>
            {
                if (u1 - u0 < 0.01f || y1 - y0 < 0.01f) return;
                m.Quad(P(u0, y0, d), P(u1, y0, d), P(u1, y1, d), P(u0, y1, d), n, mat);
            };
            // O cutie în fața zidului (planșeu, glaf, atic): fața, sus, jos și capetele.
            System.Action<float, float, float, float, float, float, FacadeMaterial> Ledge = (u0, u1, y0, y1, d0, d1, mat) =>
            {
                Face(u0, u1, y0, y1, d1, mat);
                m.Quad(P(u0, y1, d0), P(u1, y1, d0), P(u1, y1, d1), P(u0, y1, d1), Vector3.up, mat);
                m.Quad(P(u0, y0, d0), P(u0, y0, d1), P(u1, y0, d1), P(u1, y0, d0), Vector3.down, mat);
                m.Quad(P(u0, y0, d0), P(u0, y1, d0), P(u0, y1, d1), P(u0, y0, d1), -along, mat);
                m.Quad(P(u1, y0, d0), P(u1, y0, d1), P(u1, y1, d1), P(u1, y1, d0), along, mat);
            };

            if (from > 0f)
            {
                // Doar zid plin deasupra corpului vecin, cu atic.
                Face(0f, length, from, h, 0f, FacadeMaterial.Stone);
                Ledge(0f, length, h, h + 0.9f, -0.35f, 0.08f, FacadeMaterial.Trim);
                return;
            }

            // Câte travee încap: ~3,2 m fiecare, cu 0,6 m de zid plin la capete.
            int bays = Mathf.Max(1, Mathf.RoundToInt((length - 1.2f) / 3.2f));
            float bay = (length - 1.2f) / bays;
            bool windows = length >= 2.6f;
            float glass = Mathf.Min(bay * 0.72f, 2.4f);

            for (int f = 0; f < floors; f++)
            {
                float yb = f == 0 ? 0f : GroundFloor + (f - 1) * FloorHeight;
                float yt = f == 0 ? GroundFloor : yb + FloorHeight;
                float w0 = yb + (f == 0 ? 0.7f : 0.95f);
                float w1 = yt - (f == 0 ? 0.5f : 0.4f);
                // Planșeul (bandă de beton) sau soclul.
                if (f == 0) Ledge(0f, length, 0f, 0.55f, 0f, 0.06f, FacadeMaterial.Rustic);
                else Ledge(0f, length, yb - 0.18f, yb + 0.24f, 0f, 0.1f, FacadeMaterial.Trim);
                float zb = f == 0 ? 0.55f : yb + 0.24f;
                float zt = f + 1 < floors ? yt - 0.18f : yt;
                if (!windows)
                {
                    Face(0f, length, zb, zt, 0f, FacadeMaterial.Stone);
                    continue;
                }
                // Zidul de sub și de deasupra ferestrelor, pe toată lungimea.
                Face(0f, length, zb, w0, 0f, FacadeMaterial.Stone);
                Face(0f, length, w1, zt, 0f, FacadeMaterial.Stone);
                float u = 0f;
                for (int i = 0; i < bays; i++)
                {
                    float c = 0.6f + bay * (i + 0.5f);
                    float g0 = c - glass * 0.5f, g1 = c + glass * 0.5f;
                    Face(u, g0, w0, w1, 0f, FacadeMaterial.Stone);   // spaletul de cărămidă dintre ferestre
                    // Fereastra: geamul retras, glafurile și golul.
                    Face(g0, g1, w0, w1, -Recess, FacadeMaterial.Glass);
                    m.Quad(P(g0, w0, 0f), P(g0, w1, 0f), P(g0, w1, -Recess), P(g0, w0, -Recess), along, FacadeMaterial.Shadow);
                    m.Quad(P(g1, w0, 0f), P(g1, w0, -Recess), P(g1, w1, -Recess), P(g1, w1, 0f), -along, FacadeMaterial.Shadow);
                    m.Quad(P(g0, w1, 0f), P(g0, w1, -Recess), P(g1, w1, -Recess), P(g1, w1, 0f), Vector3.down, FacadeMaterial.Shadow);
                    Ledge(g0 - 0.05f, g1 + 0.05f, w0 - 0.06f, w0, -Recess, 0.07f, FacadeMaterial.Trim);   // glaful
                    // Montantul din mijloc (ferestrele mari aveau două canate).
                    Ledge(c - 0.04f, c + 0.04f, w0, w1, -Recess, -Recess + 0.05f, FacadeMaterial.Trim);
                    u = g1;
                }
                Face(u, length, w0, w1, 0f, FacadeMaterial.Stone);
            }
            // Aticul.
            Ledge(0f, length, h, h + 0.9f, -0.35f, 0.08f, FacadeMaterial.Trim);
            Face(0f, length, h - 0.18f, h, 0f, FacadeMaterial.Stone);
        }

        // ---------------------------------------------------------------- acoperișul terasă

        static void Roof(FacadeMesh m, List<Vector3> pts, float y)
        {
            var idx = new List<int>();
            for (int i = 0; i < pts.Count; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 500)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    var a = pts[idx[(i + idx.Count - 1) % idx.Count]];
                    var b = pts[idx[i]];
                    var c = pts[idx[(i + 1) % idx.Count]];
                    if (Cross(a, b, c) <= 1e-4f) continue;   // colț intrând
                    bool inside = false;
                    for (int j = 0; j < idx.Count && !inside; j++)
                    {
                        var p = pts[idx[j]];
                        if (p == a || p == b || p == c) continue;
                        inside = InTriangle(p, a, b, c);
                    }
                    if (inside) continue;
                    m.Tri(new Vector3(a.x, y, a.z), new Vector3(b.x, y, b.z), new Vector3(c.x, y, c.z), Vector3.up, FacadeMaterial.Roof);
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3)
                m.Tri(new Vector3(pts[idx[0]].x, y, pts[idx[0]].z), new Vector3(pts[idx[1]].x, y, pts[idx[1]].z),
                      new Vector3(pts[idx[2]].x, y, pts[idx[2]].z), Vector3.up, FacadeMaterial.Roof);
        }

        static float Cross(Vector3 a, Vector3 b, Vector3 c) => (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);

        static bool InTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
            return d1 > 0f && d2 > 0f && d3 > 0f;
        }

        static float SignedArea(List<Vector3> pts)
        {
            float s = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                s += a.x * b.z - b.x * a.z;
            }
            return s * 0.5f;
        }

        static bool OnBoundary(Vector3 p, List<Vector3> poly)
        {
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                var ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                if ((a + ab * t - p).sqrMagnitude < 0.36f) return true;
            }
            return false;
        }
    }
}
