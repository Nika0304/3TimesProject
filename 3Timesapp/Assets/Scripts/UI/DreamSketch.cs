using System.Collections.Generic;
using ThreeTimes.AR;
using ThreeTimes.Data;
using UnityEngine;

namespace ThreeTimes.UI
{
    /// <summary>
    /// O idee din Orașul visat, în AR: o schiță în mărime naturală (un copac, o bancă, o fântână...) desenată din
    /// puncte de lumină rece, care se „construiește” de jos în sus când apare. La bază, un cerc mic de puncte: câte
    /// unul luminos pentru fiecare vot (cel mult 12). Fața schiței (+z) privește spre locul de unde a fost pusă.
    /// </summary>
    public class DreamSketch : MonoBehaviour
    {
        static readonly Color Line = new Color(0.62f, 0.90f, 1f, 0.85f);
        static readonly Color Soft = new Color(0.70f, 0.62f, 1f, 0.55f);
        static readonly Color Bright = new Color(0.95f, 0.99f, 1f, 0.95f);
        const float Step = 0.07f;          // m între puncte, pe o linie
        const float BuildingStep = 0.16f;  // la clădiri (sunt mari): puncte mai rare, dar mai mari
        float step = Step;
        float buildSeconds = 2.2f;

        public DreamIdea Idea { get; private set; }
        public Collider Touch { get; private set; }

        struct Dot { public Vector3 P; public float S; public Color C; }

        readonly List<Dot> dots = new List<Dot>();
        ParticleSystem system, votesSystem;
        Transform body;
        int emitted;
        float started, phase;
        int shownVotes = -1;

        public static DreamSketch Build(DreamIdea idea, Material material, Transform parent, bool animate)
        {
            var go = new GameObject("Idee: " + idea.kind);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<DreamSketch>();
            s.Idea = idea;
            s.phase = (idea.id?.GetHashCode() ?? 0) % 100 / 31f;
            s.body = TraceShapeBuilder.CreateSystem("Schița", go.transform, material, out s.system).transform;
            var main = s.system.main;
            main.maxParticles = 3000;
            TraceShapeBuilder.CreateSystem("Voturile", go.transform, material, out s.votesSystem);
            s.Shape(idea.kind);
            // De jos în sus, ca o construcție.
            s.dots.Sort((a, b) => a.P.y.CompareTo(b.P.y));
            s.started = Time.time;
            if (!animate) s.EmitUpTo(s.dots.Count);
            s.SetVotes(idea.votes);

            var box = go.AddComponent<BoxCollider>();
            Bounds bounds = new Bounds(Vector3.up, Vector3.one);
            if (s.dots.Count > 0)
            {
                bounds = new Bounds(s.dots[0].P, Vector3.zero);
                foreach (var d in s.dots) bounds.Encapsulate(d.P);
            }
            box.center = bounds.center;
            box.size = Vector3.Max(bounds.size + Vector3.one * 0.3f, new Vector3(1f, 1f, 1f));
            s.Touch = box;
            return s;
        }

        public void Refresh(DreamIdea idea)
        {
            Idea = idea;
            SetVotes(idea.votes);
        }

        void Update()
        {
            if (emitted < dots.Count)
            {
                float u = Mathf.Clamp01((Time.time - started) / buildSeconds);
                EmitUpTo(Mathf.CeilToInt(dots.Count * u * u * (3f - 2f * u)));
            }
            // Respiră ușor (lumina), iar cercul voturilor se rotește încet.
            float t = Time.time + phase;
            body.localScale = Vector3.one * (1f + 0.012f * Mathf.Sin(t * 1.3f));
            votesSystem.transform.localRotation = Quaternion.Euler(0f, t * 14f, 0f);
        }

        void EmitUpTo(int n)
        {
            n = Mathf.Min(n, dots.Count);
            for (; emitted < n; emitted++)
                TraceShapeBuilder.Emit(system, dots[emitted].P, dots[emitted].S, dots[emitted].C);
        }

        void SetVotes(int votes)
        {
            if (votes == shownVotes) return;
            shownVotes = votes;
            votesSystem.Clear();
            const int ring = 12;
            int lit = Mathf.Clamp(votes, 0, ring);
            for (int i = 0; i < ring; i++)
            {
                float a = i / (float)ring * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a), 0.03f, Mathf.Sin(a)) * 0.45f;
                p.y = 0.03f;
                TraceShapeBuilder.Emit(votesSystem, p, i < lit ? 0.07f : 0.035f, i < lit ? Bright : new Color(Soft.r, Soft.g, Soft.b, 0.3f));
            }
        }

        // ---------------------------------------------------------------- formele

        void Shape(string kind)
        {
            switch (kind)
            {
                case "TREE": Tree(); break;
                case "BENCH": Bench(); break;
                case "FOUNTAIN": Fountain(); break;
                case "BIKE": Bike(); break;
                case "LIGHT": Lamp(); break;
                case "PLAY": Swing(); break;
                case "FLOWERS": Flowers(); break;
                case "BUILDING": Building(Idea.variant); break;
                default: Star(); break;
            }
        }

        void Add(Vector3 p, float size, Color c) => dots.Add(new Dot { P = p, S = size, C = c });

        void Seg(Vector3 a, Vector3 b, Color c, float size = 0.05f)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / step));
            for (int i = 0; i <= n; i++) Add(Vector3.Lerp(a, b, i / (float)n), size, c);
        }

        /// <summary>Un cerc (sau un arc) în planul dat de axele u și v.</summary>
        void Circle(Vector3 center, Vector3 u, Vector3 v, float r, Color c, float size = 0.05f, float from = 0f, float to = 360f)
        {
            float length = Mathf.Abs(to - from) * Mathf.Deg2Rad * r;
            int n = Mathf.Max(6, Mathf.CeilToInt(length / step));
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
                Add(center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r, size, c);
            }
        }

        void Tree()
        {
            Seg(new Vector3(0, 0, 0), new Vector3(0, 1.7f, 0), Line, 0.06f);
            Seg(new Vector3(0, 1.2f, 0), new Vector3(0.45f, 1.75f, 0.1f), Line);
            Seg(new Vector3(0, 1.35f, 0), new Vector3(-0.4f, 1.85f, -0.1f), Line);
            var c = new Vector3(0, 2.55f, 0);
            Circle(c, Vector3.right, Vector3.up, 1.05f, Line);
            Circle(c, Vector3.forward, Vector3.up, 1.05f, Soft);
            Circle(c + Vector3.down * 0.2f, Vector3.right, Vector3.forward, 1.0f, Soft);
            var rnd = new System.Random(Idea.id?.GetHashCode() ?? 7);
            for (int i = 0; i < 40; i++)
            {
                var d = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f);
                Add(c + d * 1.5f, 0.07f, i % 3 == 0 ? Bright : Soft);
            }
        }

        void Bench()
        {
            float w = 0.85f, d = 0.22f, seat = 0.45f, back = 0.92f;
            // Șezutul și spătarul (spre spate, -z), cu picioarele.
            Rect(new Vector3(-w, seat, -d), new Vector3(w, seat, -d), new Vector3(w, seat, d), new Vector3(-w, seat, d));
            Seg(new Vector3(-w, seat, -d), new Vector3(-w, back, -d - 0.06f), Line);
            Seg(new Vector3(w, seat, -d), new Vector3(w, back, -d - 0.06f), Line);
            Seg(new Vector3(-w, back, -d - 0.06f), new Vector3(w, back, -d - 0.06f), Line);
            Seg(new Vector3(-w, (seat + back) / 2f, -d - 0.03f), new Vector3(w, (seat + back) / 2f, -d - 0.03f), Soft);
            foreach (var x in new[] { -w + 0.08f, w - 0.08f })
                foreach (var z in new[] { -d + 0.04f, d - 0.04f })
                    Seg(new Vector3(x, 0, z), new Vector3(x, seat, z), Line);
            for (float x = -w + 0.2f; x < w; x += 0.2f) Seg(new Vector3(x, seat, -d), new Vector3(x, seat, d), Soft, 0.035f);
        }

        void Rect(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Seg(a, b, Line); Seg(b, c, Line); Seg(c, d, Line); Seg(d, a, Line);
        }

        void Fountain()
        {
            Circle(new Vector3(0, 0.02f, 0), Vector3.right, Vector3.forward, 1.3f, Line);
            Circle(new Vector3(0, 0.45f, 0), Vector3.right, Vector3.forward, 1.3f, Line);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.3f;
                Seg(p, p + Vector3.up * 0.45f, Soft, 0.035f);
            }
            Seg(Vector3.zero, new Vector3(0, 1.0f, 0), Line);
            Circle(new Vector3(0, 1.0f, 0), Vector3.right, Vector3.forward, 0.35f, Line);
            // Apa: arce care cad din vârf.
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 1; j <= 12; j++)
                {
                    float u = j / 12f;
                    var p = new Vector3(0, 1.15f, 0) + dir * (u * 0.95f) + Vector3.up * (0.45f * u - 1.05f * u * u);
                    Add(p, 0.045f, j % 2 == 0 ? Bright : Line);
                }
            }
        }

        void Bike()
        {
            // Pista: două linii pe jos, întrerupte, câțiva metri înainte și înapoi.
            for (float z = -3f; z < 3f; z += 0.9f)
            {
                Seg(new Vector3(-0.8f, 0.01f, z), new Vector3(-0.8f, 0.01f, z + 0.5f), Line, 0.05f);
                Seg(new Vector3(0.8f, 0.01f, z), new Vector3(0.8f, 0.01f, z + 0.5f), Line, 0.05f);
            }
            // Bicicleta, în picioare, pe pistă.
            float r = 0.33f;
            var back = new Vector3(0, r, -0.52f);
            var front = new Vector3(0, r, 0.52f);
            Circle(back, Vector3.forward, Vector3.up, r, Line);
            Circle(front, Vector3.forward, Vector3.up, r, Line);
            var pedal = new Vector3(0, r, -0.05f);
            var seat = new Vector3(0, 0.95f, -0.2f);
            var bar = new Vector3(0, 1.0f, 0.4f);
            Seg(back, pedal, Soft); Seg(pedal, seat, Line); Seg(seat, back, Soft);
            Seg(seat + Vector3.down * 0.1f, bar + Vector3.down * 0.15f, Line);
            Seg(pedal, bar + Vector3.down * 0.15f, Line);
            Seg(bar + Vector3.down * 0.15f, front, Line);
            Seg(bar + new Vector3(-0.22f, 0.05f, 0), bar + new Vector3(0.22f, 0.05f, 0), Bright, 0.04f);
            Seg(seat + new Vector3(0, 0.02f, -0.12f), seat + new Vector3(0, 0.02f, 0.1f), Bright, 0.05f);
        }

        void Lamp()
        {
            Seg(Vector3.zero, new Vector3(0, 3.3f, 0), Line, 0.055f);
            Circle(new Vector3(0, 0.05f, 0), Vector3.right, Vector3.forward, 0.18f, Soft);
            Circle(new Vector3(0, 3.3f, 0.35f), Vector3.forward, Vector3.up, 0.35f, Line, 0.05f, 90f, 180f);
            var head = new Vector3(0, 3.25f, 0.62f);
            Circle(head, Vector3.right, Vector3.forward, 0.2f, Line);
            Add(head + Vector3.down * 0.08f, 0.35f, new Color(1f, 0.97f, 0.85f, 0.9f));
            Add(head + Vector3.down * 0.08f, 0.9f, new Color(0.7f, 0.85f, 1f, 0.25f));
            // Lumina pe jos.
            Circle(new Vector3(0, 0.02f, 0.62f), Vector3.right, Vector3.forward, 1.1f, Soft, 0.04f);
        }

        void Swing()
        {
            float w = 1.1f, h = 2.1f, spread = 0.55f;
            foreach (var x in new[] { -w, w })
            {
                Seg(new Vector3(x, 0, -spread), new Vector3(x, h, 0), Line);
                Seg(new Vector3(x, 0, spread), new Vector3(x, h, 0), Line);
            }
            Seg(new Vector3(-w, h, 0), new Vector3(w, h, 0), Line, 0.06f);
            foreach (var x in new[] { -0.5f, 0.5f })
            {
                Seg(new Vector3(x - 0.18f, h, 0), new Vector3(x - 0.18f, 0.5f, 0), Soft, 0.035f);
                Seg(new Vector3(x + 0.18f, h, 0), new Vector3(x + 0.18f, 0.5f, 0), Soft, 0.035f);
                Seg(new Vector3(x - 0.22f, 0.5f, 0), new Vector3(x + 0.22f, 0.5f, 0), Bright, 0.06f);
            }
        }

        void Flowers()
        {
            var rnd = new System.Random(Idea.id?.GetHashCode() ?? 3);
            for (int f = 0; f < 6; f++)
            {
                float a = f / 6f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.5f;
                float r = 0.3f + (float)rnd.NextDouble() * 0.8f;
                var at = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                float h = 0.35f + (float)rnd.NextDouble() * 0.3f;
                Seg(at, at + Vector3.up * h, Soft, 0.03f);
                var top = at + Vector3.up * h;
                for (int p = 0; p < 5; p++)
                {
                    float pa = p / 5f * Mathf.PI * 2f;
                    Add(top + new Vector3(Mathf.Cos(pa), 0.3f, Mathf.Sin(pa)) * 0.09f, 0.07f, f % 2 == 0 ? Line : new Color(1f, 0.8f, 0.95f, 0.85f));
                }
                Add(top, 0.06f, Bright);
            }
        }

        // ---------------------------------------------------------------- clădirile
        // Fața (+z) privește spre tine; clădirea începe la 3 m în spatele locului ideii, ca s-o vezi întreagă, și se
        // construiește etaj cu etaj (punctele apar de jos în sus). Doar contururi: clădirile reale se văd prin ea.

        const float Front = -3f;

        void Building(string variant)
        {
            step = BuildingStep;
            buildSeconds = 4.5f;
            switch (variant)
            {
                case "CAFE": Cafe(); break;
                case "LIBRARY": Library(); break;
                case "SPORT": Hall(); break;
                case "HOMES": Homes(); break;
                default: Plain(); break;
            }
        }

        const float DotSize = 0.085f;

        void Box(float w, float h, float d, Color c)
        {
            float x = w / 2f, z0 = Front, z1 = Front - d;
            foreach (var y in new[] { 0f, h })
            {
                Seg(new Vector3(-x, y, z0), new Vector3(x, y, z0), c, DotSize);
                Seg(new Vector3(-x, y, z1), new Vector3(x, y, z1), c, DotSize);
                Seg(new Vector3(-x, y, z0), new Vector3(-x, y, z1), c, DotSize);
                Seg(new Vector3(x, y, z0), new Vector3(x, y, z1), c, DotSize);
            }
            foreach (var px in new[] { -x, x })
                foreach (var pz in new[] { z0, z1 })
                    Seg(new Vector3(px, 0, pz), new Vector3(px, h, pz), c, DotSize);
        }

        /// <summary>Un dreptunghi pe fața clădirii (fereastră, ușă), cu colțul stânga-jos (x, y).</summary>
        void Pane(float x, float y, float w, float h, Color c, float z = Front)
        {
            var a = new Vector3(x, y, z + 0.02f);
            var b = new Vector3(x + w, y, z + 0.02f);
            var cc = new Vector3(x + w, y + h, z + 0.02f);
            var d = new Vector3(x, y + h, z + 0.02f);
            Seg(a, b, c, DotSize * 0.8f); Seg(b, cc, c, DotSize * 0.8f); Seg(cc, d, c, DotSize * 0.8f); Seg(d, a, c, DotSize * 0.8f);
        }

        void Floors(float w, float h, int floors, int windows, float winW, float winH, bool door)
        {
            float fh = h / floors;
            for (int f = 1; f < floors; f++)
                Seg(new Vector3(-w / 2f, f * fh, Front + 0.02f), new Vector3(w / 2f, f * fh, Front + 0.02f), Soft, DotSize * 0.7f);
            float gap = w / windows;
            for (int f = 0; f < floors; f++)
                for (int i = 0; i < windows; i++)
                {
                    if (door && f == 0 && i == windows / 2) continue;
                    float x = -w / 2f + gap * (i + 0.5f) - winW / 2f;
                    Pane(x, f * fh + (fh - winH) * 0.55f, winW, winH, i % 2 == f % 2 ? Line : Bright);
                }
            if (door) Pane(-0.8f, 0f, 1.6f, Mathf.Min(2.5f, fh * 0.85f), Bright);
        }

        void Plain()
        {
            Box(10f, 9.6f, 6f, Line);
            Floors(10f, 9.6f, 3, 4, 1.2f, 1.5f, true);
        }

        void Homes()
        {
            float w = 12f, h = 15f;
            Box(w, h, 6f, Line);
            Floors(w, h, 5, 5, 1.1f, 1.4f, true);
            // Balcoane la etaje, spre tine.
            for (int f = 1; f < 5; f++)
                foreach (var x in new[] { -3.6f, 3.6f })
                {
                    float y = f * 3f + 0.1f;
                    var a = new Vector3(x - 1f, y, Front);
                    var b = new Vector3(x - 1f, y, Front + 0.9f);
                    var c = new Vector3(x + 1f, y, Front + 0.9f);
                    var d = new Vector3(x + 1f, y, Front);
                    Seg(a, b, Soft, DotSize * 0.7f); Seg(b, c, Soft, DotSize * 0.7f); Seg(c, d, Soft, DotSize * 0.7f);
                    Seg(b + Vector3.up * 0.9f, c + Vector3.up * 0.9f, Soft, DotSize * 0.7f);
                }
        }

        void Cafe()
        {
            float w = 8f, h = 6.8f;
            Box(w, h, 5f, Line);
            Seg(new Vector3(-w / 2f, 3.6f, Front + 0.02f), new Vector3(w / 2f, 3.6f, Front + 0.02f), Soft, DotSize * 0.7f);
            // Parterul: vitrine mari și ușa.
            Pane(-3.6f, 0.3f, 2.4f, 2.7f, Bright);
            Pane(1.2f, 0.3f, 2.4f, 2.7f, Bright);
            Pane(-0.7f, 0f, 1.4f, 2.6f, Line);
            // Copertina, cu marginea în valuri.
            float ay = 3.3f;
            Seg(new Vector3(-w / 2f, ay, Front), new Vector3(-w / 2f, ay - 0.5f, Front + 1.4f), Line, DotSize);
            Seg(new Vector3(w / 2f, ay, Front), new Vector3(w / 2f, ay - 0.5f, Front + 1.4f), Line, DotSize);
            for (int i = 0; i < 8; i++)
            {
                float x0 = -w / 2f + i * w / 8f;
                Circle(new Vector3(x0 + w / 16f, ay - 0.5f, Front + 1.4f), Vector3.right, Vector3.up, w / 16f, Bright, DotSize * 0.8f, 180f, 360f);
            }
            // Etajul: trei ferestre.
            for (int i = 0; i < 3; i++) Pane(-3.3f + i * 2.4f, 4.3f, 1.8f, 1.6f, Line);
            // Două mese în față.
            foreach (var x in new[] { -2.2f, 2.2f })
            {
                var top = new Vector3(x, 0.75f, Front + 2.6f);
                Circle(top, Vector3.right, Vector3.forward, 0.4f, Soft, DotSize * 0.7f);
                Seg(top, new Vector3(x, 0f, Front + 2.6f), Soft, DotSize * 0.7f);
            }
        }

        void Library()
        {
            float w = 11f, h = 6.5f;
            Box(w, h, 7f, Line);
            // Fronton (triunghi) deasupra coloanelor.
            float py = h, top = h + 2f, z = Front + 1.6f;
            Seg(new Vector3(-w / 2f - 0.3f, py, z), new Vector3(0, top, z), Line, DotSize);
            Seg(new Vector3(0, top, z), new Vector3(w / 2f + 0.3f, py, z), Line, DotSize);
            Seg(new Vector3(-w / 2f - 0.3f, py, z), new Vector3(w / 2f + 0.3f, py, z), Line, DotSize);
            // Coloanele.
            for (int i = 0; i < 6; i++)
            {
                float x = -w / 2f + 0.8f + i * (w - 1.6f) / 5f;
                Seg(new Vector3(x, 0.6f, z), new Vector3(x, py, z), i % 2 == 0 ? Bright : Line, DotSize);
            }
            // Treptele.
            for (int k = 0; k < 3; k++)
            {
                float y = 0.2f * (k + 1), zz = Front + 2.6f - k * 0.35f;
                Seg(new Vector3(-w / 2f, y, zz), new Vector3(w / 2f, y, zz), Soft, DotSize * 0.7f);
            }
            Pane(-1f, 0.6f, 2f, 3.2f, Bright);
            Pane(-4.2f, 1.4f, 1.3f, 3f, Soft);
            Pane(2.9f, 1.4f, 1.3f, 3f, Soft);
        }

        void Hall()
        {
            float w = 16f, h = 4.2f, d = 10f, rise = 3.6f;
            Box(w, h, d, Line);
            // Acoperișul boltit: arce peste lățime, din loc în loc.
            for (int k = 0; k <= 4; k++)
            {
                float z = Front - k * d / 4f;
                int n = Mathf.CeilToInt(w * 1.3f / step);
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n;
                    float x = Mathf.Lerp(-w / 2f, w / 2f, u);
                    float y = h + Mathf.Sin(u * Mathf.PI) * rise;
                    Add(new Vector3(x, y, z), DotSize, k == 0 ? Bright : Line);
                }
            }
            // Coama.
            Seg(new Vector3(0, h + rise, Front), new Vector3(0, h + rise, Front - d), Soft, DotSize);
            // Intrarea de sticlă și ferestrele lungi.
            Pane(-2f, 0f, 4f, 3f, Bright);
            Pane(-7f, 1.2f, 3.6f, 1.6f, Line);
            Pane(3.4f, 1.2f, 3.6f, 1.6f, Line);
        }

        void Star()
        {
            var c = new Vector3(0, 1.3f, 0);
            Circle(c, Vector3.right, Vector3.up, 0.6f, Line);
            Circle(c, Vector3.forward, Vector3.up, 0.6f, Soft);
            Seg(c + Vector3.up * 0.9f, c + Vector3.down * 0.9f, Bright, 0.04f);
            Seg(c + Vector3.left * 0.9f, c + Vector3.right * 0.9f, Bright, 0.04f);
            Seg(Vector3.zero, c + Vector3.down * 0.6f, Soft, 0.035f);
        }
    }
}
