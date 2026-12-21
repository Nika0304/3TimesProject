using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Plasa lui MECIPT-1: x spre dreapta, y în sus, z spre privitor (pupitrul e în față), originea pe podea.
    /// Patru dulapuri cu câte două uși (sus, geamuri prin care se văd tuburile; jos, jaluzele), pupitrul de comandă cu
    /// patru rânduri de câte 31 de becuri, tamburul magnetic, masa cu teleimprimatorul și cititorul de bandă, un scaun.
    /// </summary>
    public class MeciptMesh
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<Vector2> uv1 = new List<Vector2>(), uv2 = new List<Vector2>();
        readonly List<int> t = new List<int>();
        int seed;

        static readonly Color Enamel = new Color(0.47f, 0.52f, 0.48f);
        static readonly Color EnamelDark = new Color(0.36f, 0.40f, 0.37f);
        static readonly Color Dark = new Color(0.07f, 0.08f, 0.08f);
        static readonly Color Metal = new Color(0.72f, 0.73f, 0.72f);
        static readonly Color TubeGlass = new Color(0.25f, 0.22f, 0.2f);
        static readonly Color Lamp = new Color(0.35f, 0.3f, 0.25f);
        static readonly Color Cream = new Color(0.86f, 0.83f, 0.74f);
        static readonly Color Wood = new Color(0.42f, 0.29f, 0.18f);

        public static Mesh Build()
        {
            var m = new MeciptMesh();
            m.Machine();
            var mesh = new Mesh { name = "MECIPT-1", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(m.v);
            mesh.SetNormals(m.n);
            mesh.SetColors(m.c);
            mesh.SetUVs(1, m.uv1);
            mesh.SetUVs(2, m.uv2);
            mesh.SetTriangles(m.t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Când apare o piesă la montaj: de la stânga la dreapta, de jos în sus.</summary>
        static float Appear(Vector3 p, float extra) => Mathf.Clamp01((p.x + 3.8f) / 7.6f * 0.55f + p.y / 2.1f * 0.25f + extra);

        void Machine()
        {
            // Dulapurile.
            float cw = 1.12f, front = -0.7f, back = -1.35f;
            for (int k = 0; k < 4; k++)
            {
                float cx = (k - 1.5f) * (cw + 0.03f);
                float x0 = cx - cw * 0.5f, x1 = cx + cw * 0.5f;
                Box(new Vector3(x0 + 0.03f, 0f, back + 0.03f), new Vector3(x1 - 0.03f, 0.08f, front - 0.03f), Dark, 0, 0f);
                Box(new Vector3(x0, 0.08f, back), new Vector3(x1, 1.95f, front), Enamel, 0, 0f);
                Box(new Vector3(x0 - 0.01f, 1.95f, back - 0.01f), new Vector3(x1 + 0.01f, 2.02f, front + 0.02f), EnamelDark, 0, 0f);
                for (int d = 0; d < 2; d++)
                {
                    float dx0 = d == 0 ? x0 + 0.03f : cx + 0.006f;
                    float dx1 = d == 0 ? cx - 0.006f : x1 - 0.03f;
                    Box(new Vector3(dx0, 0.12f, front), new Vector3(dx1, 1.9f, front + 0.015f), Enamel * 1.04f, 0, 0.02f);
                    // Geamul de sus, cu tuburile încinse în spatele lui.
                    float wx0 = dx0 + 0.06f, wx1 = dx1 - 0.06f;
                    Box(new Vector3(wx0, 1.0f, front + 0.015f), new Vector3(wx1, 1.78f, front + 0.02f), Dark, 0, 0.05f);
                    Box(new Vector3(wx0 - 0.02f, 0.98f, front + 0.015f), new Vector3(wx1 + 0.02f, 1.0f, front + 0.024f), Metal, 0, 0.05f);
                    Box(new Vector3(wx0 - 0.02f, 1.78f, front + 0.015f), new Vector3(wx1 + 0.02f, 1.8f, front + 0.024f), Metal, 0, 0.05f);
                    for (int row = 0; row < 6; row++)
                        for (int col = 0; col < 5; col++)
                        {
                            float tx = Mathf.Lerp(wx0 + 0.05f, wx1 - 0.05f, col / 4f);
                            float ty = 1.06f + row * 0.12f;
                            Box(new Vector3(tx - 0.011f, ty, front + 0.02f), new Vector3(tx + 0.011f, ty + 0.055f, front + 0.024f), TubeGlass, 1, 0.08f);
                        }
                    // Jaluzelele de jos și mânerul.
                    for (int l = 0; l < 7; l++)
                    {
                        float ly = 0.28f + l * 0.07f;
                        Box(new Vector3(dx0 + 0.07f, ly, front + 0.015f), new Vector3(dx1 - 0.07f, ly + 0.025f, front + 0.03f), EnamelDark, 0, 0.03f);
                    }
                    float hx = d == 0 ? dx1 - 0.05f : dx0 + 0.05f;
                    Box(new Vector3(hx - 0.01f, 0.88f, front + 0.015f), new Vector3(hx + 0.01f, 1.0f, front + 0.045f), Metal, 0, 0.06f);
                }
            }

            // Pupitrul de comandă, cu fața spre operator (spre +z).
            Box(new Vector3(-1.0f, 0f, -0.1f), new Vector3(1.0f, 0.74f, 0.6f), Enamel, 0, 0.12f);
            Box(new Vector3(-1.03f, 0.74f, -0.12f), new Vector3(1.03f, 0.78f, 0.64f), new Color(0.22f, 0.23f, 0.24f), 0, 0.14f);
            Box(new Vector3(-1.0f, 0.78f, -0.1f), new Vector3(1.0f, 1.45f, -0.02f), Enamel, 0, 0.16f);
            Box(new Vector3(-0.95f, 1.36f, -0.02f), new Vector3(0.95f, 1.41f, -0.012f), Cream, 0, 0.18f);   // banda cu inscripții
            for (int row = 0; row < 4; row++)
                for (int b = 0; b < 31; b++)
                {
                    float lx = -0.84f + b * 0.056f;
                    float ly = 1.06f + row * 0.075f;
                    Box(new Vector3(lx - 0.011f, ly - 0.011f, -0.02f), new Vector3(lx + 0.011f, ly + 0.011f, -0.004f), Lamp, 2, 0.2f);
                }
            for (int b = 0; b < 31; b++)
            {
                float sx = -0.84f + b * 0.056f;
                Box(new Vector3(sx - 0.007f, 0.88f, -0.02f), new Vector3(sx + 0.007f, 0.93f, 0.01f), Metal, 0, 0.22f);
            }
            // Butoane mari pe pupitru.
            for (int b = 0; b < 6; b++)
            {
                float bx = -0.5f + b * 0.2f;
                Box(new Vector3(bx - 0.03f, 0.78f, 0.2f), new Vector3(bx + 0.03f, 0.8f, 0.26f), b % 2 == 0 ? new Color(0.6f, 0.12f, 0.1f) : Dark, 0, 0.24f);
            }

            // Tamburul magnetic: un dulap scund, cu cilindrul de metal deasupra.
            Box(new Vector3(2.6f, 0f, -1.35f), new Vector3(3.5f, 0.85f, -0.65f), Enamel, 0, 0.3f);
            Cylinder(new Vector3(2.72f, 1.12f, -1.0f), new Vector3(3.38f, 1.12f, -1.0f), 0.26f, 18, Metal, 0.34f);
            Cylinder(new Vector3(2.62f, 1.12f, -1.0f), new Vector3(2.72f, 1.12f, -1.0f), 0.1f, 10, Dark, 0.36f);
            Box(new Vector3(2.75f, 0.85f, -1.2f), new Vector3(2.85f, 1.0f, -0.8f), EnamelDark, 0, 0.33f);
            Box(new Vector3(3.25f, 0.85f, -1.2f), new Vector3(3.35f, 1.0f, -0.8f), EnamelDark, 0, 0.33f);

            // Masa cu teleimprimatorul (imprimanta electromecanică) și cititorul de bandă perforată.
            float tx0 = -3.7f, tx1 = -2.6f, tz0 = -0.6f, tz1 = 0.1f;
            Box(new Vector3(tx0, 0.7f, tz0), new Vector3(tx1, 0.74f, tz1), Wood, 0, 0.4f);
            foreach (var leg in new[] { new Vector2(tx0 + 0.05f, tz0 + 0.05f), new Vector2(tx1 - 0.05f, tz0 + 0.05f), new Vector2(tx0 + 0.05f, tz1 - 0.05f), new Vector2(tx1 - 0.05f, tz1 - 0.05f) })
                Box(new Vector3(leg.x - 0.025f, 0f, leg.y - 0.025f), new Vector3(leg.x + 0.025f, 0.7f, leg.y + 0.025f), Wood * 0.8f, 0, 0.38f);
            Box(new Vector3(-3.6f, 0.74f, -0.5f), new Vector3(-3.05f, 0.98f, -0.1f), EnamelDark, 0, 0.44f);
            Box(new Vector3(-3.6f, 0.74f, -0.1f), new Vector3(-3.05f, 0.82f, 0.05f), Dark, 0, 0.45f);   // tastatura
            Cylinder(new Vector3(-3.55f, 1.03f, -0.42f), new Vector3(-3.1f, 1.03f, -0.42f), 0.06f, 12, Cream, 0.46f);   // rola de hârtie
            Box(new Vector3(-2.95f, 0.74f, -0.45f), new Vector3(-2.68f, 0.9f, -0.2f), EnamelDark, 0, 0.47f);
            Cylinder(new Vector3(-2.88f, 0.98f, -0.33f), new Vector3(-2.88f, 0.98f, -0.3f), 0.07f, 12, Metal, 0.48f);   // bobinele
            Cylinder(new Vector3(-2.75f, 0.98f, -0.33f), new Vector3(-2.75f, 0.98f, -0.3f), 0.07f, 12, Metal, 0.48f);
            Box(new Vector3(-2.84f, 0.74f, -0.18f), new Vector3(-2.8f, 0.745f, 0.25f), Cream, 0, 0.5f);   // banda perforată

            // Scaunul operatorului.
            Cylinder(new Vector3(0f, 0.44f, 1.0f), new Vector3(0f, 0.5f, 1.0f), 0.19f, 14, Wood, 0.52f);
            Cylinder(new Vector3(0f, 0f, 1.0f), new Vector3(0f, 0.44f, 1.0f), 0.03f, 6, Metal, 0.5f);
            Cylinder(new Vector3(0f, 0f, 1.0f), new Vector3(0f, 0.03f, 1.0f), 0.2f, 12, Metal, 0.5f);

            // Conturul de așezare (se vede doar cât alegi locul).
            Outline(-3.8f, 3.6f, -1.45f, 1.3f);
        }

        void Outline(float x0, float x1, float z0, float z1)
        {
            const float w = 0.025f, h = 0.012f;
            Box(new Vector3(x0, 0f, z0), new Vector3(x1, h, z0 + w), Color.white, 3, 0f);
            Box(new Vector3(x0, 0f, z1 - w), new Vector3(x1, h, z1), Color.white, 3, 0f);
            Box(new Vector3(x0, 0f, z0), new Vector3(x0 + w, h, z1), Color.white, 3, 0f);
            Box(new Vector3(x1 - w, 0f, z0), new Vector3(x1, h, z1), Color.white, 3, 0f);
            foreach (var p in new[] { new Vector2(x0, z0), new Vector2(x1 - w, z0), new Vector2(x0, z1 - w), new Vector2(x1 - w, z1 - w) })
                Box(new Vector3(p.x, 0f, p.y), new Vector3(p.x + w, 0.5f, p.y + w), Color.white, 3, 0f);
        }

        void Add(Vector3 p, Vector3 normal, Color color, int kind, float appear)
        {
            v.Add(p); n.Add(normal); c.Add(color);
            uv1.Add(new Vector2(kind, seed));
            uv2.Add(new Vector2(appear, 0f));
        }

        void Box(Vector3 min, Vector3 max, Color color, int kind, float extra)
        {
            seed++;
            float appear = kind == 3 ? 0f : Appear((min + max) * 0.5f, extra);
            var faces = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var center = (min + max) * 0.5f;
            var half = (max - min) * 0.5f;
            foreach (var f in faces)
            {
                var u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                var w = Vector3.Cross(f, u);
                var c0 = center + Vector3.Scale(f, half);
                var du = Vector3.Scale(u, half);
                var dw = Vector3.Scale(w, half);
                int s = v.Count;
                Add(c0 - du - dw, f, color, kind, appear);
                Add(c0 + du - dw, f, color, kind, appear);
                Add(c0 + du + dw, f, color, kind, appear);
                Add(c0 - du + dw, f, color, kind, appear);
                // Fața vizibilă din afară (Unity: sens orar privit din exterior).
                if (Vector3.Dot(Vector3.Cross(v[s + 1] - v[s], v[s + 2] - v[s]), f) > 0f)
                {
                    t.Add(s); t.Add(s + 1); t.Add(s + 2);
                    t.Add(s); t.Add(s + 2); t.Add(s + 3);
                }
                else
                {
                    t.Add(s); t.Add(s + 2); t.Add(s + 1);
                    t.Add(s); t.Add(s + 3); t.Add(s + 2);
                }
            }
        }

        void Cylinder(Vector3 a, Vector3 b, float r, int sides, Color color, float extra)
        {
            seed++;
            float appear = Appear((a + b) * 0.5f, extra);
            var axis = (b - a).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var other = Vector3.Cross(axis, side);
            int s0 = v.Count;
            for (int end = 0; end < 2; end++)
                for (int i = 0; i < sides; i++)
                {
                    float ang = i * Mathf.PI * 2f / sides;
                    var dir = side * Mathf.Cos(ang) + other * Mathf.Sin(ang);
                    Add((end == 0 ? a : b) + dir * r, dir, color, 0, appear);
                }
            for (int i = 0; i < sides; i++)
            {
                int i0 = s0 + i, i1 = s0 + (i + 1) % sides, j0 = i0 + sides, j1 = i1 + sides;
                Facing(i0, i1, j1, v[i0] - (a + b) * 0.5f);
                Facing(i0, j1, j0, v[i0] - (a + b) * 0.5f);
            }
            // Capacele.
            for (int end = 0; end < 2; end++)
            {
                var o = end == 0 ? a : b;
                var nrm = end == 0 ? -axis : axis;
                int cs = v.Count;
                Add(o, nrm, color, 0, appear);
                for (int i = 0; i < sides; i++)
                {
                    float ang = i * Mathf.PI * 2f / sides;
                    Add(o + (side * Mathf.Cos(ang) + other * Mathf.Sin(ang)) * r, nrm, color, 0, appear);
                }
                for (int i = 0; i < sides; i++) Facing(cs, cs + 1 + i, cs + 1 + (i + 1) % sides, nrm);
            }
        }

        void Facing(int a, int b, int d, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[d] - v[a]), outward) > 0f) { t.Add(a); t.Add(b); t.Add(d); }
            else { t.Add(a); t.Add(d); t.Add(b); }
        }
    }
}
