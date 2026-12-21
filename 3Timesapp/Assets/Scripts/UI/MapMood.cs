using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Harta → „Emoții”: cum s-a simțit orașul în ultimele 30 de zile. Fiecare urmă devine o pată moale de lumină în
    /// culoarea emoției ei (fără conținut, fără cine a lăsat-o); unde sunt multe, culorile se amestecă. Jos, un card
    /// discret: cele mai dese trei emoții și o bandă a timpului cu „▶” care derulează luna zi cu zi (petele apar în
    /// ziua lor și se sting încet). Datele vin de la server: GET /api/v1/traces/mood.
    /// </summary>
    public class MapMood
    {
        const int Days = 30;
        const float PlaySeconds = 9f;
        const float GlowMeters = 70f;
        const int MaxGlows = 400;

        static readonly string[] Months =
            { "ianuarie", "februarie", "martie", "aprilie", "mai", "iunie", "iulie", "august", "septembrie", "octombrie", "noiembrie", "decembrie" };

        [Serializable] class PointDto { public string emotion; public string color; public double lat; public double lng; public string createdAt; }
        [Serializable] class MoodDto { public List<PointDto> points = new List<PointDto>(); }

        class Spot
        {
            public double Lat, Lng;
            public Color Color;
            public string Emotion;
            public float Day;   // 0 = acum 30 de zile, 30 = azi
            public VisualElement Element;
        }

        readonly MonoBehaviour host;
        readonly UIRouter router;
        readonly VisualElement layer, panel, legend, track, fill, knob;
        readonly Label range, day;
        readonly Button play;
        readonly List<Spot> spots = new List<Spot>();
        static Texture2D glow;

        DateTime start;
        float cursor = Days;
        bool playing, loading, dragging;
        float playFrom;
        IVisualElementScheduledItem ticker;
        Action relayout;

        public bool Active { get; private set; }

        public MapMood(VisualElement root, MonoBehaviour host, UIRouter router, Action relayout)
        {
            this.host = host;
            this.router = router;
            this.relayout = relayout;
            layer = root.Q("map-mood");
            panel = root.Q("map-mood-panel");
            legend = root.Q("map-mood-legend");
            track = root.Q("map-mood-track");
            fill = root.Q("map-mood-fill");
            knob = root.Q("map-mood-knob");
            range = root.Q<Label>("map-mood-range");
            day = root.Q<Label>("map-mood-day");
            play = root.Q<Button>("map-mood-play");
            if (play != null) play.clicked += TogglePlay;
            if (track != null)
            {
                track.RegisterCallback<PointerDownEvent>(e => { dragging = true; Stop(); track.CapturePointer(e.pointerId); Seek(e.localPosition.x); });
                track.RegisterCallback<PointerMoveEvent>(e => { if (dragging) Seek(e.localPosition.x); });
                track.RegisterCallback<PointerUpEvent>(e => { dragging = false; if (track.HasPointerCapture(e.pointerId)) track.ReleasePointer(e.pointerId); });
            }
        }

        public void Show(bool on, double lat, double lng)
        {
            Active = on;
            UIRouter.SetVisible(layer, on);
            UIRouter.SetVisible(panel, on);
            Stop();
            if (!on) return;
            cursor = Days;
            UpdateTimeline();
            if (!ServerSettings.IsConfigured)
            {
                router.Toast("Harta emoțiilor are nevoie de server: pune adresa lui în Meniu, la „Server”.", 4f);
                return;
            }
            if (!loading) host.StartCoroutine(Load(lat, lng));
        }

        IEnumerator Load(double lat, double lng)
        {
            loading = true;
            var c = CultureInfo.InvariantCulture;
            string url = $"{ServerSettings.Url}/api/v1/traces/mood?lat={lat.ToString(c)}&lng={lng.ToString(c)}&radius=12000&days={Days}";
            var request = UnityWebRequest.Get(url);
            TraceApi.Prepare(request, 10, false);
            yield return request.SendWebRequest();
            bool ok = request.result == UnityWebRequest.Result.Success;
            string json = ok ? request.downloadHandler.text : null;
            string error = ok ? null : TraceApi.ErrorOf(request);
            request.Dispose();
            loading = false;
            if (!ok) { router.Toast("Nu am putut încărca harta emoțiilor: " + error, 4f); yield break; }
            MoodDto mood = null;
            try { mood = JsonUtility.FromJson<MoodDto>(json); } catch (Exception) { }
            Build(mood?.points ?? new List<PointDto>());
        }

        void Build(List<PointDto> points)
        {
            layer.Clear();
            spots.Clear();
            if (glow == null) glow = MakeGlow();
            start = DateTime.UtcNow.AddDays(-Days);
            foreach (var p in points)
            {
                if (!DateTime.TryParse(p.createdAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var when)) continue;
                var style = TraceStyle.Of(new SavedTrace { emotion = p.emotion, color = p.color });
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.AddToClassList("map-mood__glow");
                e.style.backgroundImage = new StyleBackground(glow);
                layer.Add(e);
                spots.Add(new Spot
                {
                    Lat = p.lat, Lng = p.lng, Color = style.Color, Emotion = style.Label,
                    Day = Mathf.Clamp((float)(when - start).TotalDays, 0f, Days), Element = e,
                });
            }
            UpdateTimeline();
            relayout?.Invoke();
            if (spots.Count == 0) router.Toast("În ultima lună nu s-au lăsat urme pe aici.", 3f);
        }

        /// <summary>Așază petele (proiecția vine de la hartă).</summary>
        public void Layout(Func<double, double, Vector2> project, double metersPerUnit, float w, float h)
        {
            if (!Active) return;
            float size = Mathf.Clamp((float)(GlowMeters * 2.0 / Math.Max(0.01, metersPerUnit)), 46f, 300f);
            int shown = 0;
            foreach (var s in spots)
            {
                var p = project(s.Lat, s.Lng);
                float weight = Weight(s.Day);
                bool on = weight > 0.01f && shown < MaxGlows && p.x > -size && p.x < w + size && p.y > -size && p.y < h + size;
                s.Element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                shown++;
                s.Element.style.left = p.x - size * 0.5f;
                s.Element.style.top = p.y - size * 0.5f;
                s.Element.style.width = size;
                s.Element.style.height = size;
                var c = s.Color;
                c.a = 0.55f * weight;
                s.Element.style.unityBackgroundImageTintColor = c;
            }
        }

        /// <summary>Cât de vie e o pată: apare în ziua ei și se stinge încet (pe hartă rămâne mereu o urmă slabă).</summary>
        float Weight(float spotDay)
        {
            if (spotDay > cursor + 0.01f) return 0f;
            float age = cursor - spotDay;
            float fade = Mathf.Exp(-age / 8f);
            float born = playing ? Mathf.Clamp01((cursor - spotDay) * 3f) : 1f;
            return Mathf.Max(0.22f, fade) * born;
        }

        // ---------------------------------------------------------------- banda timpului

        void TogglePlay()
        {
            if (playing) { Stop(); return; }
            playing = true;
            if (cursor >= Days - 0.01f) cursor = 0f;
            playFrom = Time.realtimeSinceStartup - cursor / Days * PlaySeconds;
            if (play != null) play.text = "❚❚";
            ticker = panel.schedule.Execute(Step).Every(33);
        }

        void Step()
        {
            if (!playing) return;
            cursor = Mathf.Clamp((Time.realtimeSinceStartup - playFrom) / PlaySeconds * Days, 0f, Days);
            UpdateTimeline();
            relayout?.Invoke();
            if (cursor >= Days) Stop();
        }

        void Stop()
        {
            playing = false;
            ticker?.Pause();
            if (play != null) play.text = "▶";
        }

        void Seek(float x)
        {
            float wTrack = track.layout.width;
            if (float.IsNaN(wTrack) || wTrack <= 0f) return;
            cursor = Mathf.Clamp01(x / wTrack) * Days;
            UpdateTimeline();
            relayout?.Invoke();
        }

        void UpdateTimeline()
        {
            var from = DateTime.Now.AddDays(-Days);
            var at = from.AddDays(cursor);
            if (range != null) range.text = $"{from.Day} {Months[from.Month - 1]} – {DateTime.Now.Day} {Months[DateTime.Now.Month - 1]}";
            if (day != null) day.text = cursor >= Days - 0.01f ? "toată luna" : $"{at.Day} {Months[at.Month - 1]}";
            float pct = cursor / Days * 100f;
            if (fill != null) fill.style.width = Length.Percent(pct);
            if (knob != null) knob.style.left = Length.Percent(pct);
            Legend();
        }

        /// <summary>Cele mai dese trei emoții până în ziua arătată.</summary>
        void Legend()
        {
            if (legend == null) return;
            var counts = new Dictionary<string, int>();
            var colors = new Dictionary<string, Color>();
            foreach (var s in spots)
            {
                if (s.Day > cursor) continue;
                counts.TryGetValue(s.Emotion, out int n);
                counts[s.Emotion] = n + 1;
                colors[s.Emotion] = s.Color;
            }
            var top = new List<KeyValuePair<string, int>>(counts);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            legend.Clear();
            for (int i = 0; i < top.Count && i < 3; i++)
            {
                var item = new VisualElement { pickingMode = PickingMode.Ignore };
                item.AddToClassList("map-mood__item");
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("map-mood__dot");
                dot.style.backgroundColor = colors[top[i].Key];
                var label = new Label(top[i].Key) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("map-mood__name");
                item.Add(dot);
                item.Add(label);
                legend.Add(item);
            }
            if (top.Count == 0)
            {
                var none = new Label(spots.Count == 0 ? "" : "încă nimic") { pickingMode = PickingMode.Ignore };
                none.AddToClassList("map-mood__name");
                legend.Add(none);
            }
        }

        /// <summary>O pată rotundă, moale (albă; culoarea vine din nuanța imaginii).</summary>
        static Texture2D MakeGlow()
        {
            const int n = 96;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
