using System;
using ThreeTimes.AR;
using ThreeTimes.Core;
using ThreeTimes.Data;
using ThreeTimes.Past;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Pe traseu, prin cameră: cardul mic de deasupra butoanelor. Spune oprirea următoare și cât mai ai până la ea,
    /// cu o săgeată care arată încotro s-o iei (după drumul desenat pe jos de RouteTrail). Când ajungi, se deschide
    /// cu notița opririi (și povestea ghidului, dacă e pornit). „Harta” te duce pe hartă, la traseu; × îl oprește.
    /// </summary>
    public class RouteHud
    {
        readonly MainScreenView main;
        readonly GeospatialTracker tracker;
        readonly VisualElement hud, stopBox, compass, arrow, modeHint;
        readonly Label title, meta, stopTitle, stopNote;
        readonly Button mapButton, guideButton, onwardButton, closeButton;
        Color arrowColor = Color.white;
        float nextFeed;
        int shownArrival = -1;

        public RouteHud(VisualElement root, MainScreenView main, GeospatialTracker tracker, Action openMap)
        {
            this.main = main;
            this.tracker = tracker;
            hud = root.Q("route-hud");
            if (hud == null) return;
            modeHint = root.Q("mode-hint");
            stopBox = root.Q("route-hud-stop");
            compass = root.Q("route-hud-compass");
            title = root.Q<Label>("route-hud-title");
            meta = root.Q<Label>("route-hud-meta");
            stopTitle = root.Q<Label>("route-hud-stop-title");
            stopNote = root.Q<Label>("route-hud-stop-note");
            mapButton = root.Q<Button>("route-hud-map");
            guideButton = root.Q<Button>("route-hud-guide");
            onwardButton = root.Q<Button>("route-hud-onward");
            closeButton = root.Q<Button>("route-hud-close");

            arrow = new VisualElement { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("route-hud__arrow");
            arrow.generateVisualContent += DrawArrow;
            compass.Add(arrow);

            mapButton.clicked += () => openMap();
            guideButton.clicked += () => RouteGuide.Live?.ToggleGuide();
            onwardButton.clicked += () => RouteGuide.Live?.Onward();
            closeButton.clicked += () =>
            {
                var live = RouteGuide.Live;
                if (live == null) return;
                GuideVoice.Instance?.Stop();
                live.Close();
                UIRouter.SetVisible(hud, false);
            };
            stopBox.RegisterCallback<ClickEvent>(_ => UIRouter.SetVisible(stopBox, false));

            hud.schedule.Execute(Tick).Every(60);
        }

        void Tick()
        {
            var live = RouteGuide.Live;
            bool show = live != null && live.OnRoute && !main.MapOpen && main.Mode == TimeMode.Present;
            UIRouter.SetVisible(hud, show);
            // Pe traseu, sfatul de sub cameră („Atinge o urmă…”) face loc cardului.
            if (modeHint != null) modeHint.style.display = show ? new StyleEnum<DisplayStyle>(DisplayStyle.None) : new StyleEnum<DisplayStyle>(StyleKeyword.Null);
            if (!show) return;

            var r = live.Current;
            if (r.Color != arrowColor)
            {
                arrowColor = r.Color;
                hud.style.borderTopColor = r.Color;
                arrow.MarkDirtyRepaint();
            }

            // Poziția din ARCore (cu harta deschisă, o dă harta).
            if (Time.realtimeSinceStartup >= nextFeed && tracker != null && tracker.Running && tracker.Fix.HasValue)
            {
                nextFeed = Time.realtimeSinceStartup + 0.3f;
                var f = tracker.Fix.Value;
                live.SetMe(f.Latitude, f.Longitude);
            }

            // Ai ajuns la o oprire: notița ei.
            if (live.LastArrived != shownArrival)
            {
                shownArrival = live.LastArrived;
                if (shownArrival >= 0 && shownArrival < r.Stops.Length)
                {
                    var s = r.Stops[shownArrival];
                    stopTitle.text = $"Ai ajuns: {s.Name}, {s.Year}";
                    stopNote.text = s.Note;
                    UIRouter.SetVisible(stopBox, true);
                }
                else UIRouter.SetVisible(stopBox, false);
            }

            guideButton.text = live.GuideOn ? "Ghid: pornit" : "Ghid: oprit";

            if (live.Finished)
            {
                title.text = "Ai parcurs tot traseul";
                meta.text = "Mulțumim că te-ai plimbat cu noi!";
                UIRouter.SetVisible(onwardButton, false);
                UIRouter.SetVisible(compass, false);
                return;
            }

            int n = Mathf.Clamp(live.NextIndex, 0, r.Stops.Length - 1);
            var next = r.Stops[n];
            title.text = $"{n + 1} · {next.Name}";
            UIRouter.SetVisible(onwardButton, true);

            float? angle = RouteTrail.Instance != null ? RouteTrail.Instance.TargetAngle : null;
            UIRouter.SetVisible(compass, angle.HasValue);
            if (angle.HasValue) arrow.style.rotate = new Rotate(new Angle(angle.Value, AngleUnit.Degree));

            if (!main.CameraOn) meta.text = "Pornește camera ca să vezi drumul pe jos.";
            else if (live.NextDistance < 0) meta.text = "Caut poziția ta…";
            else if (!angle.HasValue) meta.text = $"{Distance(live.NextDistance)} · ține telefonul spre clădiri";
            else meta.text = $"{Distance(live.NextDistance)} · urmează drumul luminos";
        }

        static string Distance(double m) =>
            m < 1000 ? $"{Math.Round(m / 5) * 5:0} m" : $"{m / 1000:0.0} km".Replace('.', ',');

        /// <summary>Săgeata: un vârf ascuțit, în sus (o rotim spre drum).</summary>
        void DrawArrow(MeshGenerationContext ctx)
        {
            var rect = arrow.contentRect;
            float w = rect.width, h = rect.height;
            if (float.IsNaN(w) || w <= 0f) return;
            var p = ctx.painter2D;
            p.fillColor = arrowColor;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.5f, h * 0.1f));
            p.LineTo(new Vector2(w * 0.86f, h * 0.86f));
            p.LineTo(new Vector2(w * 0.5f, h * 0.66f));
            p.LineTo(new Vector2(w * 0.14f, h * 0.86f));
            p.ClosePath();
            p.Fill();
        }
    }
}
