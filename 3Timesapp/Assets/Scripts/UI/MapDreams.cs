using System;
using System.Collections.Generic;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Harta → „Visat”: cele mai dorite schimbări din Orașul visat. Fiecare idee e un cerc cu numărul de voturi
    /// (mai mare cu cât e mai dorită); jos, cardul spune primele trei sau, la atingere, ideea aleasă.
    /// </summary>
    public class MapDreams
    {
        const int Limit = 30;
        const float TapRadius = 34f;

        readonly MonoBehaviour host;
        readonly Action relayout;
        readonly VisualElement layer, panel;
        readonly Label title, body;
        readonly List<(DreamIdea idea, VisualElement e, Vector2 at)> markers = new List<(DreamIdea, VisualElement, Vector2)>();
        List<DreamIdea> ideas = new List<DreamIdea>();
        DreamIdea selected;

        public bool Active { get; private set; }

        public MapDreams(VisualElement root, MonoBehaviour host, Action relayout)
        {
            this.host = host;
            this.relayout = relayout;
            layer = root.Q("map-dreams");
            panel = root.Q("map-dreams-panel");
            title = root.Q<Label>("map-dreams-title");
            body = root.Q<Label>("map-dreams-body");
        }

        public void Show(bool on)
        {
            Active = on && layer != null;
            if (layer == null) return;
            UIRouter.SetVisible(layer, Active);
            UIRouter.SetVisible(panel, Active);
            selected = null;
            if (!Active) return;
            title.text = "Cele mai dorite schimbări";
            body.text = "Se încarcă ideile…";
            host.StartCoroutine(DreamApi.Top(Limit, (list, error) =>
            {
                if (!Active) return;
                if (list == null) { body.text = "Nu am putut încărca ideile: " + error; return; }
                ideas = list;
                Build();
                Summary();
                relayout?.Invoke();
            }));
        }

        void Build()
        {
            layer.Clear();
            markers.Clear();
            int max = 1;
            foreach (var i in ideas) max = Mathf.Max(max, i.votes);
            foreach (var idea in ideas)
            {
                float k = Mathf.Sqrt(idea.votes / (float)max);
                float size = Mathf.Lerp(26f, 46f, k);
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.AddToClassList("map-dream");
                e.style.width = size;
                e.style.height = size;
                e.style.borderTopLeftRadius = e.style.borderTopRightRadius =
                    e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = size / 2f;
                var n = new Label(idea.votes.ToString()) { pickingMode = PickingMode.Ignore };
                n.AddToClassList("map-dream__votes");
                e.Add(n);
                layer.Add(e);
                markers.Add((idea, e, Vector2.zero));
            }
        }

        void Summary()
        {
            if (ideas.Count == 0)
            {
                body.text = "Încă nu e nicio idee. În Viitor, cu camera pornită, atinge „+ Visează aici”.";
                return;
            }
            var lines = new List<string>();
            for (int i = 0; i < Mathf.Min(3, ideas.Count); i++)
            {
                var idea = ideas[i];
                string what = DreamApi.LabelOf(idea);
                string phrase = string.IsNullOrEmpty(idea.text) ? "" : $": „{Short(idea.text)}”";
                lines.Add($"{i + 1}. {what}{phrase} ({Votes(idea.votes)})");
            }
            body.text = string.Join("\n", lines);
            title.text = "Cele mai dorite schimbări";
        }

        static string Short(string s) => s.Length <= 48 ? s : s.Substring(0, 46).TrimEnd() + "…";
        static string Votes(int n) => n == 1 ? "un vot" : n < 20 ? $"{n} voturi" : $"{n} de voturi";

        public void Layout(Func<double, double, Vector2> project, float w, float h)
        {
            if (!Active) return;
            for (int i = 0; i < markers.Count; i++)
            {
                var (idea, e, _) = markers[i];
                Vector2 p = project(idea.latitude, idea.longitude);
                bool inside = p.x > -40 && p.x < w + 40 && p.y > -40 && p.y < h + 40;
                e.style.display = inside ? DisplayStyle.Flex : DisplayStyle.None;
                float size = e.resolvedStyle.width > 0 ? e.resolvedStyle.width : 30f;
                e.style.left = p.x - size / 2f;
                e.style.top = p.y - size / 2f;
                e.EnableInClassList("map-dream--on", selected != null && selected.id == idea.id);
                markers[i] = (idea, e, p);
            }
        }

        /// <summary>Atingerea unei idei pe hartă: o arată în card. Altfel, cardul revine la primele trei.</summary>
        public void Tap(Vector2 tap)
        {
            DreamIdea best = null;
            float bestDistance = TapRadius;
            foreach (var (idea, e, at) in markers)
            {
                if (e.style.display == DisplayStyle.None) continue;
                float d = (at - tap).magnitude;
                if (d < bestDistance) { bestDistance = d; best = idea; }
            }
            selected = best;
            if (best == null) Summary();
            else
            {
                title.text = best.kind == "OTHER" ? "Ceva nou aici" : $"Aici: {DreamApi.PhraseOf(best)}";
                body.text = (string.IsNullOrEmpty(best.text) ? "" : $"„{best.text}”\n") +
                            $"{Votes(best.votes)}. Mergi acolo, în Viitor, ca s-o vezi prin cameră și s-o votezi.";
            }
            relayout?.Invoke();
        }
    }
}
