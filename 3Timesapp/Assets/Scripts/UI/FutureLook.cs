using System;
using ThreeTimes.AR;
using ThreeTimes.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Aspectul Viitorului (perechea sepiei din Trecut), doar cu camera pornită:
    /// <list type="bullet">
    /// <item><b>Trecerea</b>: o linie de lumină trece de sus în jos peste ecran, ca o scanare; pe jos pornește din
    /// dreptul tău un cerc de lumină; se aude un ton sintetic care urcă; anul se derulează înainte, până la anul
    /// capsulei celei mai apropiate (sau 2030).</item>
    /// <item><b>Privirea</b>: o tentă rece, albastru-violet (un Volume URP: Color Adjustments și Vignette), o rețea fină
    /// de lumină pe sol, în jurul tău, și câteva particule reci în aer.</item>
    /// <item><b>Pe cer</b>: două-trei drone mici de lumină care trec încet, departe, cu luminița de poziție.</item>
    /// <item><b>Sunetul</b>: o ambianță sintetică liniștită; un ton când apare o capsulă, un arpegiu la deschidere.
    /// Toate sunetele sunt generate din cod (fără fișiere, fără licențe).</item>
    /// <item><b>Interfața</b>: clasa „time-future” pe ecran (App.uss): panouri semitransparente cu margini fine de
    /// lumină; anul pâlpâie rar, digital.</item>
    /// </list>
    /// Se pornește singur la încărcarea scenei.
    /// </summary>
    public class FutureLook : MonoBehaviour
    {
        /// <summary>Cât de „viitor” e imaginea acum, 0..1 (PastLook ține post-procesarea pornită cât e peste 0).</summary>
        public static float Weight { get; private set; }

        const float FadeSeconds = 1.2f;
        const float GridRadius = 14f;
        const float EyeHeight = 1.45f;

        static readonly Color Cyan = new Color(0.45f, 0.86f, 1f);
        static readonly Color Violet = new Color(0.66f, 0.55f, 1f);

        MainScreenView main;
        TraceManager traces;
        Camera cam;
        VisualElement uiRoot, screenMain, scanLine;
        Label modeWord;
        Volume volume;
        ColorAdjustments colorAdjust;
        Vignette vignette;
        GameObject grid;
        Material gridMaterial;
        ParticleSystem motes;
        Transform[] drones;
        ParticleSystemRenderer[] droneRenderers;
        Vector3[] droneSeeds;
        AudioSource ambience, oneShots;
        AudioClip padClip, riseClip, chimeClip, unlockClip;

        bool wasOn;
        float startedAt = -10f;
        float groundY;
        bool hasGround;
        float nextFlicker;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<FutureLook>() != null) return;
            new GameObject("Aspectul Viitorului").AddComponent<FutureLook>();
        }

        void Start()
        {
            main = FindFirstObjectByType<MainScreenView>();
            traces = FindFirstObjectByType<TraceManager>();
            var doc = FindFirstObjectByType<UIDocument>();
            uiRoot = doc != null ? doc.rootVisualElement : null;
            screenMain = uiRoot?.Q("screen-main");
            modeWord = uiRoot?.Q<Label>("mode-word");
            if (screenMain != null)
            {
                scanLine = new VisualElement { name = "future-scan", pickingMode = PickingMode.Ignore };
                scanLine.AddToClassList("future-scan");
                var bright = new VisualElement { pickingMode = PickingMode.Ignore };
                bright.AddToClassList("future-scan__line");
                scanLine.Add(bright);
                scanLine.style.display = DisplayStyle.None;
                screenMain.Add(scanLine);
            }

            BuildVolume();
            BuildGrid();
            BuildMotes();
            BuildDrones();
            BuildSound();

            CapsuleVisual.Appeared += OnCapsuleAppeared;
            CapsuleVisual.Opening += OnCapsuleOpening;
        }

        void OnDestroy()
        {
            CapsuleVisual.Appeared -= OnCapsuleAppeared;
            CapsuleVisual.Opening -= OnCapsuleOpening;
            Weight = 0f;
        }

        void Update()
        {
            bool on = main != null && main.CameraOn && main.Mode == TimeMode.Future;
            if (on && !wasOn) Begin();
            wasOn = on;

            Weight = Mathf.MoveTowards(Weight, on ? 1f : 0f, Time.deltaTime / FadeSeconds);
            if (uiRoot != null) uiRoot.EnableInClassList("time-future", main != null && main.Mode == TimeMode.Future);

            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                float y = cam.transform.position.y - EyeHeight;
                if (!hasGround) { groundY = y; hasGround = true; }
                else groundY = Mathf.Lerp(groundY, y, 1f - Mathf.Exp(-Time.deltaTime * 0.3f));
            }

            float since = Time.realtimeSinceStartup - startedAt;
            UpdateVolume();
            UpdateGrid(since);
            UpdateMotes(on);
            UpdateDrones();
            UpdateScanLine(since);
            UpdateSound(on);
            Flicker(on);
        }

        // ---------------------------------------------------------------- trecerea

        void Begin()
        {
            startedAt = Time.realtimeSinceStartup;
            if (oneShots != null && riseClip != null) oneShots.PlayOneShot(riseClip, 0.55f);
            int now = RomaniaTime.Today.Year;
            int target = traces != null ? traces.NearestCapsuleYear() : 0;
            if (target <= now) target = Math.Max(now + 4, 2030);
            main.RollYear(now, target, 2.2f);
        }

        void UpdateScanLine(float since)
        {
            if (scanLine == null) return;
            const float duration = 1.1f;
            if (since < 0f || since > duration || !wasOn)
            {
                if (scanLine.style.display != DisplayStyle.None) scanLine.style.display = DisplayStyle.None;
                return;
            }
            float u = since / duration;
            scanLine.style.display = DisplayStyle.Flex;
            scanLine.style.top = Length.Percent(Mathf.Lerp(-8f, 104f, u * u * (3f - 2f * u)));
            scanLine.style.opacity = Mathf.Sin(u * Mathf.PI) * 0.95f;
        }

        // ---------------------------------------------------------------- tenta rece

        void BuildVolume()
        {
            var go = new GameObject("Tenta Viitorului");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5f;
            volume.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            colorAdjust = profile.Add<ColorAdjustments>(true);
            colorAdjust.colorFilter.Override(new Color(0.84f, 0.92f, 1.08f));
            colorAdjust.saturation.Override(-18f);
            colorAdjust.contrast.Override(8f);
            colorAdjust.postExposure.Override(0.05f);
            colorAdjust.hueShift.Override(0f);
            vignette = profile.Add<Vignette>(true);
            vignette.color.Override(new Color(0.22f, 0.12f, 0.45f));
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.5f);
            volume.sharedProfile = profile;
        }

        void UpdateVolume()
        {
            if (volume != null) volume.weight = Weight;
        }

        // ---------------------------------------------------------------- rețeaua de pe sol

        void BuildGrid()
        {
            var baseMat = Resources.Load<Material>("Future/FutureGrid");
            if (baseMat == null) { Debug.LogWarning("[3Times] Lipsește Resources/Future/FutureGrid.mat"); return; }
            gridMaterial = new Material(baseMat);
            grid = new GameObject("Rețeaua de lumină");
            grid.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Rețeaua" };
            float h = GridRadius;
            mesh.SetVertices(new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(h * 2f, 2f, h * 2f));
            grid.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = grid.AddComponent<MeshRenderer>();
            r.sharedMaterial = gridMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            grid.SetActive(false);
        }

        void UpdateGrid(float since)
        {
            if (grid == null) return;
            bool show = Weight > 0.001f && cam != null;
            if (grid.activeSelf != show) grid.SetActive(show);
            if (!show) return;
            var c = cam.transform.position;
            grid.transform.position = new Vector3(c.x, groundY + 0.02f, c.z);
            gridMaterial.SetVector("_Center", new Vector4(c.x, groundY, c.z, GridRadius));
            gridMaterial.SetFloat("_Weight", Weight);
            // Cercul trecerii: pornește din dreptul tău și se duce până la marginea rețelei.
            float scan = since >= 0f && since < 2.2f ? Mathf.Lerp(0.5f, GridRadius, since / 2.2f) : -10f;
            gridMaterial.SetFloat("_Scan", scan);
            gridMaterial.SetColor("_ColorA", Cyan);
            gridMaterial.SetColor("_ColorB", Violet);
        }

        // ---------------------------------------------------------------- particule reci

        void BuildMotes()
        {
            var material = Resources.Load<Material>("Present/EmotionMotes");
            if (material == null) return;
            var go = new GameObject("Particulele Viitorului");
            go.transform.SetParent(transform, false);
            motes = go.AddComponent<ParticleSystem>();
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = motes.main;
            m.loop = true;
            m.playOnAwake = false;
            m.maxParticles = 30;
            m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.gravityModifier = -0.006f;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(Cyan.r, Cyan.g, Cyan.b, 0.5f), new Color(Violet.r, Violet.g, Violet.b, 0.45f));
            var emission = motes.emission;
            emission.rateOverTime = 3.5f;
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 4.5f;
            var fade = motes.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.8f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var noise = motes.noise;
            noise.enabled = true;
            noise.strength = 0.06f;
            noise.frequency = 0.35f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
        }

        void UpdateMotes(bool on)
        {
            if (motes == null) return;
            if (cam != null) motes.transform.position = cam.transform.position;
            if (on && !motes.isPlaying) motes.Play();
            else if (!on && motes.isPlaying) motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        // ---------------------------------------------------------------- dronele de pe cer

        void BuildDrones()
        {
            var material = Resources.Load<Material>("Present/EmotionMotes");
            if (material == null) return;
            drones = new Transform[3];
            droneRenderers = new ParticleSystemRenderer[3];
            droneSeeds = new Vector3[3];
            var rnd = new System.Random(2030);
            for (int i = 0; i < drones.Length; i++)
            {
                var go = TraceShapeBuilder.CreateSystem("Drona " + (i + 1), transform, material, out var ps);
                // Corpul (o lumină albă, rece), patru elice (puncte mici) și un halou.
                TraceShapeBuilder.Emit(ps, Vector3.zero, 0.55f, new Color(0.85f, 0.95f, 1f, 0.9f));
                TraceShapeBuilder.Emit(ps, Vector3.zero, 1.4f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.25f));
                for (int k = 0; k < 4; k++)
                {
                    float a = (k + 0.5f) * Mathf.PI * 0.5f;
                    TraceShapeBuilder.Emit(ps, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.45f, 0.22f, new Color(0.8f, 0.9f, 1f, 0.6f));
                }
                drones[i] = go.transform;
                droneRenderers[i] = go.GetComponent<ParticleSystemRenderer>();
                droneRenderers[i].enabled = false;
                droneSeeds[i] = new Vector3((float)rnd.NextDouble() * 100f, 16f + (float)rnd.NextDouble() * 10f, 28f + (float)rnd.NextDouble() * 18f);
            }
        }

        void UpdateDrones()
        {
            if (drones == null) return;
            bool show = Weight > 0.05f && cam != null;
            for (int i = 0; i < drones.Length; i++)
            {
                if (droneRenderers[i].enabled != show) droneRenderers[i].enabled = show;
                if (!show) continue;
                // Zboară încet pe un arc mare în jurul tău, sus, departe (nu te deranjează).
                var s = droneSeeds[i];
                float t = Time.time * (0.018f + i * 0.006f) + s.x;
                float angle = t * Mathf.PI * 2f * (i % 2 == 0 ? 1f : -1f);
                var c = cam.transform.position;
                var p = new Vector3(c.x + Mathf.Cos(angle) * s.z, groundY + s.y + Mathf.Sin(t * 5f) * 1.2f,
                                    c.z + Mathf.Sin(angle) * s.z);
                drones[i].position = p;
                drones[i].localScale = Vector3.one * Weight;
                drones[i].rotation = Quaternion.Euler(0f, Time.time * 40f, 0f);
            }
        }

        // ---------------------------------------------------------------- interfața

        void Flicker(bool on)
        {
            if (modeWord == null) return;
            if (!on)
            {
                if (modeWord.style.opacity != StyleKeyword.Null) modeWord.style.opacity = StyleKeyword.Null;
                return;
            }
            // Anul pâlpâie rar și scurt, ca un afișaj digital.
            float now = Time.realtimeSinceStartup;
            if (now >= nextFlicker)
            {
                nextFlicker = now + UnityEngine.Random.Range(4f, 9f);
                modeWord.style.opacity = 0.55f;
                modeWord.schedule.Execute(() => modeWord.style.opacity = 1f).StartingIn(60);
                modeWord.schedule.Execute(() => modeWord.style.opacity = 0.75f).StartingIn(120);
                modeWord.schedule.Execute(() => modeWord.style.opacity = StyleKeyword.Null).StartingIn(170);
            }
        }

        // ---------------------------------------------------------------- sunetele, generate din cod

        void BuildSound()
        {
            ambience = gameObject.AddComponent<AudioSource>();
            ambience.playOnAwake = false;
            ambience.loop = true;
            ambience.spatialBlend = 0f;
            ambience.volume = 0f;
            oneShots = gameObject.AddComponent<AudioSource>();
            oneShots.playOnAwake = false;
            oneShots.spatialBlend = 0f;

            padClip = FutureSounds.Pad();
            riseClip = FutureSounds.Rise();
            chimeClip = FutureSounds.Chime();
            unlockClip = FutureSounds.Unlock();
            ambience.clip = padClip;
        }

        void UpdateSound(bool on)
        {
            if (ambience == null) return;
            float target = on ? 0.16f : 0f;
            ambience.volume = Mathf.MoveTowards(ambience.volume, target, Time.deltaTime * 0.12f);
            if (ambience.volume > 0f && !ambience.isPlaying) ambience.Play();
            else if (ambience.volume <= 0f && ambience.isPlaying) ambience.Stop();
        }

        void OnCapsuleAppeared(Vector3 position)
        {
            if (Weight < 0.5f || chimeClip == null) return;
            AudioSource.PlayClipAtPoint(chimeClip, position, 0.6f);
        }

        void OnCapsuleOpening(Vector3 position)
        {
            if (unlockClip == null || oneShots == null) return;
            oneShots.PlayOneShot(unlockClip, 0.7f);
        }
    }

    /// <summary>Sunetele Viitorului, sintetizate (sinusuri, fără fișiere și fără licențe).</summary>
    public static class FutureSounds
    {
        const int Rate = 44100;

        static AudioClip Make(string name, float seconds, Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

        /// <summary>Ambianța: un acord liniștit (La–Mi), cu o respirație lentă; 8 s, se repetă fără cusătură.</summary>
        public static AudioClip Pad() => Make("Viitor: ambianța", 8f, t =>
        {
            float breathe = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.125f * t);
            float shimmer = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 1f);
            return (0.30f * Sin(110f, t) + 0.22f * Sin(165f, t) * breathe + 0.16f * Sin(220f, t)
                    + 0.08f * Sin(330f, t) * shimmer + 0.03f * Sin(660f, t) * (1f - shimmer)) * 0.5f;
        });

        /// <summary>Trecerea: un ton care urcă (180 → 720 Hz), cu o sclipire deasupra; 1,6 s.</summary>
        public static AudioClip Rise() => Make("Viitor: trecerea", 1.6f, t =>
        {
            const float T = 1.6f, f0 = 180f, f1 = 720f;
            float k = Mathf.Log(f1 / f0) / T;
            float phase = 2f * Mathf.PI * f0 * (Mathf.Exp(k * t) - 1f) / k;
            float env = Mathf.SmoothStep(0f, 1f, t / 0.35f) * Mathf.SmoothStep(1f, 0f, (t - 1.0f) / 0.6f);
            float sparkle = Sin(2400f + 600f * t, t) * 0.12f * Mathf.Clamp01((t - 0.6f) * 2f) * (0.5f + 0.5f * Sin(14f, t));
            return (Mathf.Sin(phase) * 0.45f + Mathf.Sin(phase * 2f) * 0.12f + sparkle) * env;
        });

        /// <summary>O capsulă apare: două note de clopoțel (La, Mi), care se sting; 1,4 s.</summary>
        public static AudioClip Chime() => Make("Viitor: capsula", 1.4f, t =>
        {
            float a = Mathf.Exp(-t * 3.2f) * (Sin(880f, t) * 0.4f + Sin(2213f, t) * 0.08f);
            float t2 = t - 0.14f;
            float b = t2 > 0f ? Mathf.Exp(-t2 * 3.0f) * (Sin(1320f, t2) * 0.32f + Sin(3317f, t2) * 0.05f) : 0f;
            return (a + b) * Mathf.SmoothStep(0f, 1f, t / 0.005f);
        });

        /// <summary>Deschiderea: un arpegiu care urcă (Do–Mi–Sol–Do); 1,8 s.</summary>
        public static AudioClip Unlock() => Make("Viitor: deschiderea", 1.8f, t =>
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float s = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float ti = t - i * 0.09f;
                if (ti <= 0f) continue;
                s += Mathf.Exp(-ti * 2.6f) * (Sin(notes[i], ti) * 0.22f + Sin(notes[i] * 2f, ti) * 0.05f)
                     * Mathf.Clamp01(ti / 0.004f);
            }
            return s;
        });
    }
}
