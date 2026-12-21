using System;
using System.Collections.Generic;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Un traseu ghidat pe hartă: drumul se desenează animat, de la prima oprire la ultima, cu un punct de lumină în
    /// frunte, iar opririle (numerotate) apar pe rând când trece linia pe lângă ele. Pe traseu: partea parcursă e plină,
    /// restul punctat și mai pal; oprirea următoare pulsează.
    /// </summary>
    public class MapRoute
    {
        const float DrawSeconds = 3.2f;
        const float StopSize = 26f;

        readonly VisualElement layer, stopsLayer;
        readonly List<Vector2> screen = new List<Vector2>();
        readonly List<float> cumulative = new List<float>();
        readonly List<VisualElement> stopMarks = new List<VisualElement>();
        readonly List<float> stopAlong = new List<float>();   // unde e fiecare oprire pe drum (0..1)
        RouteSpec route;
        float shownAt = -1f;
        IVisualElementScheduledItem ticker;
        Action relayout;

        public bool Active => route != null;
        public RouteSpec Route => route;
        /// <summary>Până unde s-a mers (0..1) și care e următoarea oprire (−1: neînceput).</summary>
        public float Walked { get; set; }
        public int Next { get; set; } = -1;

        public MapRoute(VisualElement root, Action relayout)
        {
            this.relayout = relayout;
            layer = root.Q("map-route");
            stopsLayer = root.Q("map-route-stops");
            if (layer != null) layer.generateVisualContent += Draw;
        }

        public void Show(RouteSpec r)
        {
            Hide();
            route = r;
            Walked = 0f;
            Next = -1;
            UIRouter.SetVisible(layer, true);
            UIRouter.SetVisible(stopsLayer, true);
            for (int i = 0; i < r.Stops.Length; i++)
            {
                var mark = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
                mark.AddToClassList("route-stop");
                mark.style.backgroundColor = r.Color;
                mark.style.opacity = 0f;
                stopsLayer.Add(mark);
                stopMarks.Add(mark);
            }
            // Unde cade fiecare oprire pe drum (cel mai apropiat punct).
            for (int i = 0; i < r.Stops.Length; i++) stopAlong.Add(Along(r.Stops[i].Lat, r.Stops[i].Lon));
            Replay();
        }

        public void Replay()
        {
            shownAt = Time.realtimeSinceStartup;
            ticker?.Pause();
            ticker = layer.schedule.Execute(() =>
            {
                relayout?.Invoke();
                if (Progress >= 1f && Next < 0) ticker.Pause();
            }).Every(16);
        }

        public void Hide()
        {
            route = null;
            ticker?.Pause();
            stopsLayer?.Clear();
            stopMarks.Clear();
            stopAlong.Clear();
            screen.Clear();
            UIRouter.SetVisible(layer, false);
            UIRouter.SetVisible(stopsLayer, false);
        }

        /// <summary>Cât s-a desenat (0..1), pornind încet și încetinind la final.</summary>
        float Progress
        {
            get
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - shownAt) / DrawSeconds);
                return t * t * (3f - 2f * t);
            }
        }

        /// <summary>Pe traseu: punctul care pulsează la oprirea următoare are nevoie de redesenare continuă.</summary>
        public void Navigate(bool on)
        {
            if (on) Replay();
        }

        public void Layout(Func<double, double, Vector2> project)
        {
            if (route == null) return;
            screen.Clear();
            cumulative.Clear();
            float total = 0f;
            for (int i = 0; i + 1 < route.Path.Length; i += 2)
            {
                var p = project(route.Path[i], route.Path[i + 1]);
                if (screen.Count > 0) total += Vector2.Distance(screen[screen.Count - 1], p);
                screen.Add(p);
                cumulative.Add(total);
            }
            if (total > 0f) for (int i = 0; i < cumulative.Count; i++) cumulative[i] /= total;
            float progress = Progress;
            float pulse = 1f + 0.18f * Mathf.Sin(Time.realtimeSinceStartup * 4f);
            for (int i = 0; i < stopMarks.Count; i++)
            {
                var s = route.Stops[i];
                var p = project(s.Lat, s.Lon);
                var m = stopMarks[i];
                // Oprirea apare când trece linia pe lângă ea, cu o mică creștere.
                float k = Mathf.Clamp01((progress - stopAlong[i]) / 0.06f + (stopAlong[i] <= 0.001f && progress > 0f ? 1f : 0f));
                float scale = (0.6f + 0.4f * k) * (i == Next ? pulse : 1f);
                m.style.opacity = k;
                m.style.left = p.x - StopSize * 0.5f;
                m.style.top = p.y - StopSize * 0.5f;
                m.style.scale = new Scale(new Vector3(scale, scale, 1f));
                m.EnableInClassList("route-stop--done", Next >= 0 && i < Next);
                m.EnableInClassList("route-stop--next", i == Next);
            }
            layer.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (route == null || screen.Count < 2) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            float progress = Progress;
            var color = route.Color;

            // O umbră albă sub linie, ca drumul să se citească peste orice fundal.
            Stroke(p, 0f, progress, new Color(1f, 1f, 1f, 0.9f), 9f, false);
            if (Next >= 0)
            {
                // Pe traseu: parcurs = plin; rămas = punctat, mai pal.
                Stroke(p, 0f, Mathf.Min(progress, Walked), color, 5f, false);
                var pale = color; pale.a = 0.55f;
                Stroke(p, Walked, progress, pale, 4f, true);
            }
            else Stroke(p, 0f, progress, color, 5f, false);

            // Punctul de lumină din fruntea liniei, cât se desenează.
            if (progress < 1f)
            {
                var head = PointAt(progress);
                p.fillColor = new Color(1f, 1f, 1f, 0.95f);
                p.BeginPath(); p.Arc(head, 7f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                p.fillColor = color;
                p.BeginPath(); p.Arc(head, 4.5f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }
        }

        void Stroke(Painter2D p, float from, float to, Color color, float width, bool dashed)
        {
            if (to <= from) return;
            p.strokeColor = color;
            p.lineWidth = width;
            if (!dashed)
            {
                p.BeginPath();
                p.MoveTo(PointAt(from));
                for (int i = 0; i < screen.Count; i++)
                    if (cumulative[i] > from && cumulative[i] < to) p.LineTo(screen[i]);
                p.LineTo(PointAt(to));
                p.Stroke();
                return;
            }
            // Punctat: bucăți scurte, în pixeli.
            float total = 0f;
            for (int i = 1; i < screen.Count; i++) total += Vector2.Distance(screen[i - 1], screen[i]);
            if (total <= 0f) return;
            float dash = 7f / total, gap = 8f / total;
            for (float a = from; a < to; a += dash + gap)
            {
                float b = Mathf.Min(to, a + dash);
                p.BeginPath();
                p.MoveTo(PointAt(a));
                p.LineTo(PointAt(b));
                p.Stroke();
            }
        }

        Vector2 PointAt(float t)
        {
            if (screen.Count == 0) return Vector2.zero;
            if (t <= 0f) return screen[0];
            for (int i = 1; i < screen.Count; i++)
            {
                if (cumulative[i] >= t)
                {
                    float span = cumulative[i] - cumulative[i - 1];
                    float k = span > 1e-6f ? (t - cumulative[i - 1]) / span : 0f;
                    return Vector2.Lerp(screen[i - 1], screen[i], k);
                }
            }
            return screen[screen.Count - 1];
        }

        /// <summary>Unde e un punct pe drum (0..1), după cel mai apropiat vârf (în metri, nu pe ecran).</summary>
        public float Along(double lat, double lon)
        {
            if (route == null) return 0f;
            double best = double.MaxValue;
            int bestI = 0;
            var meters = new List<double> { 0 };
            for (int i = 0; i + 1 < route.Path.Length; i += 2)
            {
                if (i > 0) meters.Add(meters[meters.Count - 1] + Meters(route.Path[i - 2], route.Path[i - 1], route.Path[i], route.Path[i + 1]));
                double d = Meters(lat, lon, route.Path[i], route.Path[i + 1]);
                if (d < best) { best = d; bestI = i / 2; }
            }
            double total = meters[meters.Count - 1];
            return total > 0 ? (float)(meters[bestI] / total) : 0f;
        }

        public static double Meters(double lat1, double lon1, double lat2, double lon2)
        {
            double x = (lon2 - lon1) * Math.Cos((lat1 + lat2) * 0.5 * Math.PI / 180.0) * 111320.0;
            double y = (lat2 - lat1) * 110574.0;
            return Math.Sqrt(x * x + y * y);
        }

        /// <summary>Oprirea atinsă pe hartă (sau −1).</summary>
        public int StopAt(Vector2 tap, Func<double, double, Vector2> project)
        {
            if (route == null) return -1;
            for (int i = 0; i < route.Stops.Length; i++)
                if (Vector2.Distance(project(route.Stops[i].Lat, route.Stops[i].Lon), tap) < 22f) return i;
            return -1;
        }
    }
}
