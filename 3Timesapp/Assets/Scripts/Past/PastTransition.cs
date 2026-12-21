using System;
using ThreeTimes.UI;
using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// „Trecerea în timp”: de fiecare dată când intri în Trecut, pornește proiectorul. Un bliț cald, imaginea
    /// pâlpâie tare și anul de sus se derulează de la anul de azi la 1900. Apoi fațada din 1900 se construiește
    /// cărămidă cu cărămidă din colțul din stânga jos, extinzându-se în arc peste Opera de azi (PastManager + shaderul
    /// PastLit), cu praf auriu pe frontul care înaintează. Apoi rămâne filmul vechi liniștit (PastFilm) și sunetul
    /// de proiector în surdină.
    /// </summary>
    public class PastTransition : MonoBehaviour
    {
        [SerializeField] PastManager past;
        [SerializeField] PastFilm film;
        [SerializeField] MainScreenView mainView;
        [Tooltip("Materialul prafului auriu (shader ThreeTimes/GoldDust, îl creează Tools → 3Times → 8)")]
        [SerializeField] Material dustMaterial;

        [Header("Sunet (opțional)")]
        [Tooltip("Proiectorul pornește (se aude o dată, la trecere)")]
        [SerializeField] AudioClip projectorStart;
        [Tooltip("Proiectorul merge (buclă, în surdină, doar în primele secunde după trecere)")]
        [SerializeField] AudioClip projectorLoop;
        [Range(0f, 1f)] [SerializeField] float startVolume = 0.8f;
        // Nume nou intenționat: scena păstra 0,12, iar țăcănitul continuu deranja (testul din 13 dec).
        [Range(0f, 1f)] [SerializeField] float projectorLevel = 0.06f;
        [Tooltip("Cât se aude proiectorul după trecere (s), apoi se stinge")]
        [SerializeField] float projectorSeconds = 7f;

        [Header("Cum arată")]
        [SerializeField] int pastYear = 1900;
        [Tooltip("Cât urcă blițul (s)")]
        [SerializeField] float flashSeconds = 0.35f;
        [Tooltip("Cât de tare e blițul (0..1)")]
        [Range(0f, 1f)] [SerializeField] float flashStrength = 0.75f;
        [Tooltip("Cât durează derularea anului (s)")]
        [SerializeField] float rollSeconds = 2.2f;
        [Tooltip("Lățimea și înălțimea fațadei modelului (m), pentru praf")]
        [SerializeField] Vector2 facadeSize = new Vector2(43f, 28f);
        [Tooltip("Câte particule de praf pe secundă, pe frontul construcției")]
        [SerializeField] float dustPerSecond = 220f;

        ParticleSystem dust;
        AudioSource startSource, loopSource;
        bool wasVisible;
        float startedAt = -1f;
        float dustBudget, lineBudget, frontBudget;
        float pulseAt = -1f, pulseStrength;


        void Start()
        {
            CreateDust();
            startSource = gameObject.AddComponent<AudioSource>();
            startSource.playOnAwake = false;
            startSource.spatialBlend = 0f;
            loopSource = gameObject.AddComponent<AudioSource>();
            loopSource.playOnAwake = false;
            loopSource.loop = true;
            loopSource.spatialBlend = 0f;
            loopSource.volume = 0f;
        }

        void Update()
        {
            // Trecutul se vede în piață sau în celelalte locuri (clădirea Electro, MECIPT-1).
            bool visible = (past != null && past.Active) || PastPlaces.Any;
            if (visible && !wasVisible) Begin();
            wasVisible = visible;
            // Praful auriu ține cât se construiește fațada, oricât ar întârzia ancora (nu doar în primele secunde).
            if (visible && past != null && past.FacadeVisible) EmitDust();

            // Sunetul de proiector, în surdină, doar cât ține trecerea în timp; apoi se stinge încet.
            if (loopSource != null && loopSource.clip != null)
            {
                bool running = visible && startedAt >= 0f && Time.realtimeSinceStartup - startedAt < projectorSeconds;
                float target = running ? projectorLevel : 0f;
                loopSource.volume = Mathf.MoveTowards(loopSource.volume, target, Time.deltaTime * 0.5f);
                if (loopSource.volume <= 0f && loopSource.isPlaying) loopSource.Stop();
            }

            float mainFlash = 0f, mainFlicker = 0f;
            if (startedAt >= 0f)
            {
                float t = Time.realtimeSinceStartup - startedAt;
                float flash = t < flashSeconds
                    ? Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, flashSeconds))
                    : Mathf.Exp(-(t - flashSeconds) * 3.5f);
                mainFlash = flashStrength * flash;
                mainFlicker = Mathf.Clamp01(1f - t / (rollSeconds + 0.6f));
                if (t > rollSeconds + 3f || !visible) startedAt = -1f;
            }

            // Un „puls” mai mic: când se schimbă anul spre un palat.
            float pulseFlash = 0f, pulseFlicker = 0f;
            if (pulseAt >= 0f)
            {
                float tp = Time.realtimeSinceStartup - pulseAt;
                pulseFlash = pulseStrength * (tp < 0.12f ? tp / 0.12f : Mathf.Exp(-(tp - 0.12f) * 4f));
                pulseFlicker = pulseStrength * Mathf.Clamp01(1f - tp / 1.3f);
                if (tp > 2f) pulseAt = -1f;
            }

            // Masca mare peste Opera de azi a fost scoasă: părea un fundal alb lipit. Opera de azi dispare acoperită
            // de cea veche, pe măsură ce se construiește.

            if (film != null)
            {
                film.Flash = visible ? Mathf.Max(mainFlash, pulseFlash) : 0f;
                film.Flicker = visible ? Mathf.Max(mainFlicker, pulseFlicker) : 0f;
            }
        }

        /// <summary>Un bliț mic de proiector (0..1), de exemplu când anul sare la un palat.</summary>
        public void Pulse(float strength)
        {
            pulseAt = Time.realtimeSinceStartup;
            pulseStrength = Mathf.Clamp01(strength);
            if (startSource != null && projectorStart != null) startSource.PlayOneShot(projectorStart, startVolume * 0.5f);
        }

        /// <summary>Praf auriu de-a lungul liniei a–b (în lume), cam <paramref name="count"/> fire (se adună între cadre).</summary>
        public void EmitDustAlong(Vector3 a, Vector3 b, float count)
        {
            if (dust == null) return;
            lineBudget += count;
            int n = Mathf.Min(120, Mathf.FloorToInt(lineBudget));
            if (n <= 0) return;
            lineBudget -= n;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                p.position = Vector3.Lerp(a, b, UnityEngine.Random.value) + UnityEngine.Random.insideUnitSphere * 0.4f;
                p.velocity = new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), UnityEngine.Random.Range(0.1f, 0.6f), UnityEngine.Random.Range(-0.15f, 0.15f));
                p.startSize = UnityEngine.Random.Range(0.2f, 0.55f);
                p.startLifetime = UnityEngine.Random.Range(1.2f, 2.6f);
                p.startColor = new Color(1f, UnityEngine.Random.Range(0.72f, 0.9f), UnityEngine.Random.Range(0.35f, 0.6f),
                    UnityEngine.Random.Range(0.5f, 1f));
                dust.Emit(p, 1);
            }
        }

        void Begin()
        {
            startedAt = Time.realtimeSinceStartup;
            dustBudget = 0f;
            int target = past != null && past.Active ? pastYear : PastPlaces.Any ? PastPlaces.Year : pastYear;
            if (mainView != null) mainView.RollYear(DateTime.Now.Year, target, rollSeconds);
            if (startSource != null && projectorStart != null) startSource.PlayOneShot(projectorStart, startVolume);
            if (loopSource != null && projectorLoop != null && !loopSource.isPlaying)
            {
                loopSource.clip = projectorLoop;
                loopSource.volume = 0f;
                loopSource.Play();
            }
        }

        // ---------------------------------------------------------------- praful auriu

        void CreateDust()
        {
            if (dustMaterial == null)
            {
                Debug.LogWarning("[3Times] Praful auriu: lipsește materialul (Tools → 3Times → 8)");
                return;
            }
            var go = new GameObject("Praf auriu");
            go.transform.SetParent(transform, false);
            dust = go.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = dust.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            main.startSpeed = 0f;
            main.gravityModifier = -0.02f;

            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;

            // Fiecare fir de praf se aprinde repede și se stinge încet.
            var color = dust.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);

            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));

            // Se mișcă puțin în aer, ca praful într-o rază de lumină.
            var noise = dust.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.3f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            dust.Play();
        }

        void EmitDust()
        {
            if (dust == null || past.Facade == null) return;
            float progress = past.RiseProgress;
            if (progress <= 0f || progress >= 1f) return;
            // Frontul construcției: arcul la distanța r de colț, pe planul fațadei (vezi shaderul PastLit).
            float r = Mathf.Max(0f, (progress * 1.15f - 0.06f) / 0.88f) * PastManager.BuildSpan;
            dustBudget += dustPerSecond * Time.deltaTime;
            int count = Mathf.Min(200, Mathf.FloorToInt(dustBudget));
            if (count <= 0) return;
            dustBudget -= count;

            var frame = past.Facade;
            var origin = PastManager.BuildOrigin;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 0.5f);
                float rr = r + UnityEngine.Random.Range(-0.6f, 0.4f);
                var local = origin + new Vector3(Mathf.Cos(angle) * rr, Mathf.Sin(angle) * rr, UnityEngine.Random.Range(0f, 1.2f));
                if (local.x > facadeSize.x * 0.5f || local.y > facadeSize.y) continue;
                p.position = frame.TransformPoint(local);
                p.velocity = frame.TransformDirection(new Vector3(
                    UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(0.2f, 0.8f), UnityEngine.Random.Range(0.1f, 0.6f)));
                Spark(ref p, 1f);
                dust.Emit(p, 1);
            }
        }

        /// <summary>
        /// Mărimea, viața și culoarea unui fir de praf. Fațada se vede de la 40–80 m, deci firele trebuie să aibă
        /// zeci de centimetri ca să se vadă pe ecran; unul din opt e un nor moale, mare și slab (o „ceață” aurie).
        /// </summary>
        static void Spark(ref ParticleSystem.EmitParams p, float scale)
        {
            bool haze = UnityEngine.Random.value < 0.125f;
            p.startSize = (haze ? UnityEngine.Random.Range(1.6f, 3.2f) : UnityEngine.Random.Range(0.25f, 0.7f)) * scale;
            p.startLifetime = haze ? UnityEngine.Random.Range(1.6f, 2.8f) : UnityEngine.Random.Range(1.2f, 2.8f);
            p.startColor = new Color(1f, UnityEngine.Random.Range(0.78f, 0.92f), UnityEngine.Random.Range(0.42f, 0.62f),
                haze ? UnityEngine.Random.Range(0.08f, 0.16f) : UnityEngine.Random.Range(0.6f, 1f));
        }

        /// <summary>
        /// Praf pe frontul construcției unei clădiri oarecare (palat, Catedrală): puncte de pe fațadele ei (laturile
        /// a→b, până la înălțimea dată) aflate la distanța <paramref name="radius"/> de colțul de unde începe.
        /// Totul în coordonatele lui <paramref name="frame"/>.
        /// </summary>
        public void EmitDustFront(Transform frame, System.Collections.Generic.IList<Vector3> starts, System.Collections.Generic.IList<Vector3> ends,
                                  float height, Vector3 origin, float radius, float perSecond)
        {
            if (dust == null || frame == null || starts.Count == 0) return;
            frontBudget += perSecond * Time.deltaTime;
            int want = Mathf.Min(150, Mathf.FloorToInt(frontBudget));
            if (want <= 0) return;
            frontBudget -= want;
            var p = new ParticleSystem.EmitParams();
            int emitted = 0;
            for (int tries = 0; tries < want * 8 && emitted < want; tries++)
            {
                int s = UnityEngine.Random.Range(0, starts.Count);
                var point = Vector3.Lerp(starts[s], ends[s], UnityEngine.Random.value) + Vector3.up * UnityEngine.Random.Range(0f, height);
                if (Mathf.Abs(Vector3.Distance(point, origin) - radius) > 0.7f) continue;
                p.position = frame.TransformPoint(point);
                p.velocity = new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(0.2f, 0.8f), UnityEngine.Random.Range(-0.2f, 0.2f));
                Spark(ref p, 0.8f);
                dust.Emit(p, 1);
                emitted++;
            }
        }
    }
}
