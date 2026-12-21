using System;
using System.Collections.Generic;
using ThreeTimes.Core;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Prezentul în culoarea zilei: în jurul tău, aerul capătă discret culoarea emoției care domină urmele de azi
    /// (sau, dacă azi nu s-a lăsat nimic, a celor din jur): marginile ecranului se colorează abia vizibil și câteva
    /// particule fine, în aceeași culoare, plutesc încet prin aer. La prima apariție, un rând scurt spune emoția.
    /// Doar în Prezent, cu camera pornită. Se pornește singur la încărcarea scenei.
    /// </summary>
    public class EmotionAir : MonoBehaviour
    {
        const float MaxTint = 0.2f;
        const int MaxParticles = 36;

        MainScreenView mainView;
        VisualElement air;
        Label airLabel;
        ParticleSystem motes;
        Camera cam;
        Color color = Color.white;
        string emotion;
        float weight, nextCheck, labelUntil;
        bool labelShown;
        static Texture2D vignette;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<EmotionAir>() != null) return;
            new GameObject("Aerul zilei (Prezent)").AddComponent<EmotionAir>();
        }

        void Start()
        {
            mainView = FindFirstObjectByType<MainScreenView>();
            cam = Camera.main;
            var doc = FindFirstObjectByType<UIDocument>();
            var root = doc != null ? doc.rootVisualElement : null;
            air = root?.Q("present-air");
            airLabel = root?.Q<Label>("present-air-label");
            if (air != null)
            {
                if (vignette == null) vignette = MakeVignette();
                air.style.backgroundImage = new StyleBackground(vignette);
            }
            BuildMotes();
        }

        void Update()
        {
            bool on = mainView != null && mainView.CameraOn && mainView.Mode == TimeMode.Present;
            if (on && Time.realtimeSinceStartup >= nextCheck)
            {
                nextCheck = Time.realtimeSinceStartup + 5f;
                Dominant();
            }
            float target = on && emotion != null ? 1f : 0f;
            weight = Mathf.MoveTowards(weight, target, Time.deltaTime / 2.5f);

            if (air != null)
            {
                var c = color;
                c.a = MaxTint * weight;
                air.style.unityBackgroundImageTintColor = c;
                air.style.display = weight > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (airLabel != null)
            {
                if (on && emotion != null && !labelShown && weight > 0.6f)
                {
                    labelShown = true;
                    labelUntil = Time.realtimeSinceStartup + 4f;
                    airLabel.text = $"Aerul de azi, aici: {emotion}";
                }
                bool show = on && Time.realtimeSinceStartup < labelUntil;
                airLabel.EnableInClassList("present-air-label--on", show);
            }
            Motes(on && emotion != null);
        }

        /// <summary>Emoția cea mai des întâlnită: întâi în urmele de azi, altfel în cele din jur.</summary>
        void Dominant()
        {
            var traces = mainView.VisibleTraces?.Invoke();
            if (traces == null || traces.Count == 0) { emotion = null; return; }
            var today = new List<SavedTrace>();
            var now = DateTime.UtcNow;
            foreach (var t in traces)
                if (!t.IsCapsule && DateTime.TryParse(t.createdAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var when)
                    && (now - when).TotalHours < 24) today.Add(t);
            var pool = today.Count > 0 ? today : traces;
            var counts = new Dictionary<string, int>();
            var colors = new Dictionary<string, Color>();
            foreach (var t in pool)
            {
                if (t.IsCapsule) continue;
                var style = TraceStyle.Of(t);
                counts.TryGetValue(style.Label, out int n);
                counts[style.Label] = n + 1;
                colors[style.Label] = style.Color;
            }
            string best = null;
            int bestN = 0;
            foreach (var kv in counts) if (kv.Value > bestN) { best = kv.Key; bestN = kv.Value; }
            if (best == null) { emotion = null; return; }
            if (emotion != null && best != emotion) labelShown = false;   // s-a schimbat: o spunem din nou
            emotion = best;
            color = colors[best];
        }

        // ---------------------------------------------------------------- particulele

        void BuildMotes()
        {
            var material = Resources.Load<Material>("Present/EmotionMotes");
            if (material == null) return;
            var go = new GameObject("Particulele aerului");
            go.transform.SetParent(transform, false);
            motes = go.AddComponent<ParticleSystem>();
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = motes.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = MaxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.004f;
            var emission = motes.emission;
            emission.rateOverTime = 4f;
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 4f;
            var fade = motes.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var noise = motes.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.3f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
        }

        void Motes(bool on)
        {
            if (motes == null) return;
            if (cam == null) cam = Camera.main;
            if (cam != null) motes.transform.position = cam.transform.position;
            var main = motes.main;
            var c = color;
            c.a = 0.45f * weight;
            main.startColor = c;
            if (on && !motes.isPlaying) motes.Play();
            else if (!on && motes.isPlaying && weight <= 0.001f) motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>O ramă moale: marginile colorate, mijlocul liber (culoarea vine din nuanța imaginii).</summary>
        static Texture2D MakeVignette()
        {
            const int w = 64, h = 128;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 0.9f + dy * dy);
                    float a = Mathf.Clamp01((r - 0.55f) / 0.75f);
                    a = a * a * (3f - 2f * a);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
