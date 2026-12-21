using System;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Meniu → „Trasee” (sau „Trasee” pe hartă): cartonașele traseelor ghidate. Fiecare are, sus, forma drumului desenată
    /// din liniile lui (fără hartă: un desen simplu, în culoarea traseului), apoi titlul, o frază, durata, lungimea,
    /// câte opriri are și anii poveștilor. Atingerea deschide harta cu drumul animat (RouteGuide).
    /// </summary>
    public class RoutesView
    {
        readonly VisualElement screen, list;
        readonly Action<RouteSpec> openRoute;

        public bool IsOpen => screen != null && !screen.ClassListContains("hidden");

        public RoutesView(VisualElement root, Action<RouteSpec> openRoute)
        {
            this.openRoute = openRoute;
            screen = root.Q("screen-routes");
            list = root.Q("routes-list");
            root.Q<Button>("routes-back").clicked += Close;
            Fill();
        }

        public void Open() => UIRouter.SetVisible(screen, true);
        public void Close() => UIRouter.SetVisible(screen, false);

        void Fill()
        {
            list.Clear();
            foreach (var r in RouteCatalog.Routes)
            {
                var route = r;
                var card = new Button();
                card.AddToClassList("route-card");
                card.clicked += () => { Close(); openRoute(route); };

                var shape = new VisualElement { pickingMode = PickingMode.Ignore };
                shape.AddToClassList("route-card__shape");
                shape.generateVisualContent += ctx => DrawShape(ctx, shape, route);
                card.Add(shape);

                var body = new VisualElement { pickingMode = PickingMode.Ignore };
                body.AddToClassList("route-card__body");
                var title = new Label(route.Title) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("route-card__title");
                var sub = new Label(route.Subtitle) { pickingMode = PickingMode.Ignore };
                sub.AddToClassList("route-card__subtitle");
                var meta = new Label($"{route.Minutes} min · {Km(route.Meters)} · {route.Stops.Length} opriri") { pickingMode = PickingMode.Ignore };
                meta.AddToClassList("route-card__meta");
                var years = new Label(route.Years) { pickingMode = PickingMode.Ignore };
                years.AddToClassList("route-card__years");
                years.style.color = route.Color;
                body.Add(title);
                body.Add(sub);
                body.Add(meta);
                body.Add(years);
                card.Add(body);
                list.Add(card);
            }
        }

        static string Km(int meters) => meters < 1000 ? $"{meters} m" : $"{meters / 1000f:0.0} km".Replace('.', ',');

        /// <summary>Forma drumului, încadrată în cartonaș, cu opririle ca puncte.</summary>
        static void DrawShape(MeshGenerationContext ctx, VisualElement e, RouteSpec r)
        {
            float w = e.contentRect.width, h = e.contentRect.height;
            if (w <= 0f || h <= 0f || r.Path.Length < 4) return;
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            double k = Math.Cos(r.Path[0] * Math.PI / 180.0);
            for (int i = 0; i + 1 < r.Path.Length; i += 2)
            {
                double x = r.Path[i + 1] * k, y = r.Path[i];
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
            const float pad = 18f;
            double scale = Math.Min((w - 2 * pad) / Math.Max(1e-9, maxX - minX), (h - 2 * pad) / Math.Max(1e-9, maxY - minY));
            float ox = (float)((w - (maxX - minX) * scale) / 2), oy = (float)((h - (maxY - minY) * scale) / 2);
            Func<double, double, Vector2> P = (lat, lon) => new Vector2(ox + (float)((lon * k - minX) * scale), oy + (float)((maxY - lat) * scale));

            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = r.Color;
            p.lineWidth = 3.5f;
            p.BeginPath();
            p.MoveTo(P(r.Path[0], r.Path[1]));
            for (int i = 2; i + 1 < r.Path.Length; i += 2) p.LineTo(P(r.Path[i], r.Path[i + 1]));
            p.Stroke();
            foreach (var s in r.Stops)
            {
                var c = P(s.Lat, s.Lon);
                p.fillColor = Color.white;
                p.BeginPath(); p.Arc(c, 5.5f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                p.fillColor = r.Color;
                p.BeginPath(); p.Arc(c, 3.5f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }
        }
    }
}
