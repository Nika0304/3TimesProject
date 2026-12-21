using System;
using ThreeTimes.Data;
using ThreeTimes.Past;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Traseul deschis pe hartă: cardul de jos (titlul, cât durează, „Pornește traseul”), drumul animat (MapRoute) și,
    /// pe traseu, oprirea următoare: cât mai e până la ea, iar când ajungi (sub 25 m), notița ei și povestea ghidului.
    /// „Mai departe” trece la următoarea și fără să ajungi (pentru probă).
    /// </summary>
    public class RouteGuide
    {
        const float ArriveMeters = 25f;

        readonly UIRouter router;
        readonly MapRoute route;
        readonly VisualElement card, intro, stopBox;
        readonly Label title, meta, next, stopTitle, stopYear, stopNote;
        readonly Button start, listen, onward, replay, camera;
        bool walking, guideOn, finished;
        int shownStop = -1;
        double meLat, meLng;
        bool hasMe;

        public bool Active => route.Active;
        public event Action Closed;

        /// <summary>Traseul pornit, văzut și din afara hărții (prin cameră: RouteHud și RouteTrail).</summary>
        public static RouteGuide Live { get; private set; }
        /// <summary>„Pornește traseul” sau „Prin cameră”: mergem pe cameră, în Prezent.</summary>
        public event Action WalkStarted;
        /// <summary>Ai ajuns la o oprire (indicele ei).</summary>
        public event Action<int> Arrived;

        /// <summary>Ești pe traseu (mergi spre o oprire).</summary>
        public bool Walking => walking && route.Route != null;
        /// <summary>Pe traseu sau tocmai l-ai terminat (cardul de sus încă se vede).</summary>
        public bool OnRoute => (walking || finished) && route.Route != null;
        public bool Finished => finished;
        public RouteSpec Current => route.Route;
        /// <summary>Oprirea spre care mergi (indice).</summary>
        public int NextIndex => route.Next;
        /// <summary>Cât mai ai până la ea, în metri (−1 dacă încă nu știm unde ești).</summary>
        public double NextDistance { get; private set; } = -1;
        public bool GuideOn => guideOn;
        /// <summary>Ultima oprire la care ai ajuns (−1 dacă niciuna).</summary>
        public int LastArrived { get; private set; } = -1;

        public RouteGuide(VisualElement root, UIRouter router, Action relayout)
        {
            this.router = router;
            Live = this;
            route = new MapRoute(root, relayout);
            card = root.Q("map-route-card");
            intro = root.Q("map-route-intro");
            stopBox = root.Q("map-route-stop");
            title = root.Q<Label>("map-route-title");
            meta = root.Q<Label>("map-route-meta");
            next = root.Q<Label>("map-route-next");
            stopTitle = root.Q<Label>("map-route-stop-title");
            stopYear = root.Q<Label>("map-route-stop-year");
            stopNote = root.Q<Label>("map-route-stop-note");
            start = root.Q<Button>("map-route-start");
            listen = root.Q<Button>("map-route-listen");
            onward = root.Q<Button>("map-route-onward");
            replay = root.Q<Button>("map-route-replay");
            camera = root.Q<Button>("map-route-camera");
            if (camera != null) camera.clicked += () => { if (walking) WalkStarted?.Invoke(); };
            start.clicked += () => { if (walking) Stop(); else Begin(); };
            listen.clicked += ToggleGuide;
            onward.clicked += Onward;
            replay.clicked += () => route.Replay();
        }

        public void Open(RouteSpec r)
        {
            route.Show(r);
            walking = false;
            finished = false;
            shownStop = -1;
            LastArrived = -1;
            NextDistance = -1;
            guideOn = false;
            UIRouter.SetVisible(card, true);
            UIRouter.SetVisible(stopBox, false);
            UIRouter.SetVisible(intro, true);
            title.text = r.Title;
            meta.text = $"{r.Minutes} min · {Km(r.Meters)} · {r.Stops.Length} opriri";
            next.text = r.Subtitle;
            start.text = "Pornește traseul";
            listen.text = "Ghid: oprit";
            card.style.borderTopColor = r.Color;
            UIRouter.SetVisible(onward, false);
            if (camera != null) UIRouter.SetVisible(camera, false);
        }

        /// <summary>Același traseu e deja pornit: harta îl reia de unde a rămas (nu-l ia de la capăt).</summary>
        public bool IsWalking(RouteSpec r) => OnRoute && route.Route == r;

        public void Close()
        {
            if (!route.Active) return;
            Stop();
            finished = false;
            route.Hide();
            UIRouter.SetVisible(card, false);
            Closed?.Invoke();
        }

        static string Km(int meters) => meters < 1000 ? $"{meters} m" : $"{meters / 1000f:0.0} km".Replace('.', ',');

        public void Layout(Func<double, double, Vector2> project) => route.Layout(project);

        /// <summary>Atingerea unei opriri pe hartă: îi arată notița.</summary>
        public bool Tap(Vector2 tap, Func<double, double, Vector2> project)
        {
            int i = route.StopAt(tap, project);
            if (i < 0) return false;
            ShowStop(i, false);
            return true;
        }

        public void SetMe(double lat, double lng)
        {
            hasMe = true;
            meLat = lat;
            meLng = lng;
            if (!walking || finished || route.Route == null) return;
            var r = route.Route;
            route.Walked = Mathf.Max(route.Walked, route.Along(lat, lng));
            var s = r.Stops[route.Next];
            double d = MapRoute.Meters(lat, lng, s.Lat, s.Lon);
            NextDistance = d;
            if (d <= ArriveMeters) Arrive();
            else if (shownStop != route.Next) next.text = $"Următoarea: {route.Next + 1} · {s.Name}, la {Distance(d)}";
        }

        static string Distance(double m) => m < 1000 ? $"{Math.Round(m / 10) * 10:0} m" : $"{m / 1000:0.0} km".Replace('.', ',');

        void Begin()
        {
            walking = true;
            finished = false;
            LastArrived = -1;
            NextDistance = -1;
            route.Next = 0;
            route.Walked = 0f;
            route.Navigate(true);
            start.text = "Oprește";
            UIRouter.SetVisible(onward, true);
            if (camera != null) UIRouter.SetVisible(camera, true);
            var s = route.Route.Stops[0];
            next.text = hasMe
                ? $"Următoarea: 1 · {s.Name}, la {Distance(MapRoute.Meters(meLat, meLng, s.Lat, s.Lon))}"
                : $"Mergi la prima oprire: {s.Name}.";
            TestLog.Add("Traseu pornit: " + route.Route.Title);
            WalkStarted?.Invoke();
        }

        void Stop()
        {
            walking = false;
            route.Next = -1;
            start.text = "Pornește traseul";
            UIRouter.SetVisible(onward, false);
            if (camera != null) UIRouter.SetVisible(camera, false);
            NextDistance = -1;
            if (route.Route != null) next.text = route.Route.Subtitle;
            GuideVoice.Instance?.Stop();
        }

        void Arrive()
        {
            int i = route.Next;
            LastArrived = i;
            NextDistance = -1;
            ShowStop(i, true);
            route.Walked = Mathf.Max(route.Walked, route.Along(route.Route.Stops[i].Lat, route.Route.Stops[i].Lon));
            if (i + 1 >= route.Route.Stops.Length)
            {
                finished = true;
                route.Next = route.Route.Stops.Length;
                route.Walked = 1f;
                next.text = "Ai parcurs tot traseul. Mulțumim că te-ai plimbat cu noi!";
                start.text = "De la capăt";
                walking = false;
                UIRouter.SetVisible(onward, false);
                if (camera != null) UIRouter.SetVisible(camera, false);
                TestLog.Add("Traseu terminat: " + route.Route.Title);
            }
            else
            {
                route.Next = i + 1;
                var s = route.Route.Stops[i + 1];
                next.text = $"Apoi: {i + 2} · {s.Name}";
            }
            Arrived?.Invoke(i);
        }

        public void Onward()
        {
            if (!walking) return;
            Arrive();
        }

        void ShowStop(int i, bool arrived)
        {
            var s = route.Route.Stops[i];
            shownStop = i;
            UIRouter.SetVisible(stopBox, true);
            stopTitle.text = $"{i + 1}. {s.Name}";
            stopYear.text = s.Year.ToString();
            stopNote.text = s.Note;
            if (guideOn && (arrived || !walking)) Tell(s);
        }

        public void ToggleGuide()
        {
            guideOn = !guideOn;
            listen.text = guideOn ? "Ghid: pornit" : "Ghid: oprit";
            if (!guideOn) { GuideVoice.Instance?.Stop(); return; }
            if (shownStop >= 0) Tell(route.Route.Stops[shownStop]);
            else router.Toast("Ghidul povestește la fiecare oprire.", 2.5f);
        }

        static void Tell(RouteStop s)
        {
            if (GuideVoice.Instance == null) return;
            GuideVoice.Instance.Tell(new GuideTexts.Story { Text = s.Guide, Clips = new[] { s.Clip } });
        }
    }
}
