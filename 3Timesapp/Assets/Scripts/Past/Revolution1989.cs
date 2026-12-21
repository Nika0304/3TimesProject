using System.Collections.Generic;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace ThreeTimes.Past
{
    /// <summary>
    /// 20 decembrie 1989 în Piața Operei: mulțimea (siluete întunecate, fără fețe, cu fața spre Operă), steagurile cu
    /// gaură, oamenii din balconul Operei și, pe treptele Catedralei, lumânările aprinse în memoria celor uciși pe 17 și
    /// 18 decembrie. Fără scene violente: doar mulțimea și comemorarea.
    ///
    /// Apare când anul din Trecut e 1989 (PastEra), pe aceeași ancoră ca Opera (x spre dreapta privind Opera, z spre
    /// piață) și pe ancora Catedralei (x est, z nord). Mulțimea „se strânge” treptat, de la Operă spre Catedrală;
    /// lumânările se aprind una câte una. Sunet: murmurul mulțimii (încet) și sirena de la intrare (azi, în fiecare
    /// 20 decembrie la ora 12, sirenele sună în tot orașul).
    ///
    /// Se pornește singur la încărcarea scenei. Materialele și sunetele sunt în Resources/Revolution1989.
    /// </summary>
    public class Revolution1989 : MonoBehaviour
    {
        public const int Year = 1989;

        /// <summary>Cât de mult e 1989 pe ecran (0..1): PastLook trece de la sepia la culorile reci de iarnă.</summary>
        public static float Weight { get; private set; }

        [Header("Balconul Operei de azi (față de mijlocul fațadei)")]
        [SerializeField] float balconyHeight = 7.6f;
        [SerializeField] float balconyDepth = 2.2f;
        [SerializeField] float balconyHalfWidth = 6f;
        [SerializeField] bool showBalcony = true;

        [Header("Mulțimea")]
        [SerializeField] float squareHalfWidth = 23f;
        [SerializeField] float crowdStart = 7f;
        [SerializeField] float crowdEnd = 230f;
        [SerializeField] float gatherSeconds = 8f;

        [Header("Sunet")]
        [Range(0f, 1f)] [SerializeField] float murmurLevel = 0.16f;
        [Range(0f, 1f)] [SerializeField] float sirenLevel = 0.3f;

        PastManager past;
        PastEra era;
        Camera cam;
        Material crowdMat, flagMat, flameMat;
        GameObject operaScene, cathedralScene;
        Transform operaParent, cathedralParent;
        AudioSource murmur, once;
        AudioClip murmurClip, sirenClip;
        float shownAt = -1f;
        bool sirenPlayed, cathedralNoted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<Revolution1989>() != null) return;
            new GameObject("Decembrie 1989").AddComponent<Revolution1989>();
        }

        void Start()
        {
            past = FindFirstObjectByType<PastManager>();
            era = FindFirstObjectByType<PastEra>();
            cam = Camera.main;
            crowdMat = Load("Revolution1989/Crowd1989");
            flagMat = Load("Revolution1989/Flag1989");
            flameMat = Load("Revolution1989/Flame1989");
            murmurClip = Resources.Load<AudioClip>("Revolution1989/Murmur1989");
            sirenClip = Resources.Load<AudioClip>("Revolution1989/Siren1989");

            murmur = gameObject.AddComponent<AudioSource>();
            murmur.loop = true;
            murmur.playOnAwake = false;
            murmur.spatialBlend = 0f;
            murmur.volume = 0f;
            murmur.clip = murmurClip;
            var soft = gameObject.AddComponent<AudioLowPassFilter>();
            soft.cutoffFrequency = 3200f;
            once = gameObject.AddComponent<AudioSource>();
            once.playOnAwake = false;
            once.spatialBlend = 0f;
        }

        static Material Load(string path)
        {
            var m = Resources.Load<Material>(path);
            if (m == null) { Debug.LogWarning("[3Times] 1989: lipsește materialul " + path); return null; }
            return new Material(m);
        }

        void Update()
        {
            bool on = past != null && past.Active && era != null && era.Year == Year;
            Weight = Mathf.MoveTowards(Weight, on ? 1f : 0f, Time.deltaTime / 1.4f);
            if (cam == null) cam = Camera.main;

            if (on)
            {
                if (shownAt < 0f)
                {
                    shownAt = Time.realtimeSinceStartup;
                    sirenPlayed = false;
                    cathedralNoted = false;
                    TestLog.Add("1989: piața din 20 decembrie");
                }
                if (operaScene == null && past.AlignRoot != null && crowdMat != null) BuildOpera(past.AlignRoot);
                if (cathedralScene == null && era.CathedralAnchor != null && flameMat != null) BuildCathedral(era.CathedralAnchor.transform);

                float t = Time.realtimeSinceStartup - shownAt;
                float gather = PastReveal.Ease(Mathf.Clamp01((t - 1.2f) / Mathf.Max(0.5f, gatherSeconds)));
                float candles = PastReveal.Ease(Mathf.Clamp01((t - 0.5f) / 6f));
                if (crowdMat != null) crowdMat.SetFloat("_Reveal", gather);
                if (flagMat != null) flagMat.SetFloat("_Reveal", gather);
                if (flameMat != null) flameMat.SetFloat("_Reveal", candles);

                if (!sirenPlayed && t > 1.6f && sirenClip != null)
                {
                    sirenPlayed = true;
                    once.PlayOneShot(sirenClip, sirenLevel);
                }
                LookAtCathedral();
            }
            else
            {
                shownAt = -1f;
                if (once != null && once.isPlaying) once.Stop();
            }
            if (operaScene != null && operaScene.activeSelf != on) operaScene.SetActive(on);
            if (cathedralScene != null && cathedralScene.activeSelf != on) cathedralScene.SetActive(on);
            // Ancorele se refac la o sesiune nouă: scena merge cu ele.
            if (operaScene != null && operaScene.transform.parent != (past != null ? past.AlignRoot : null)) { Destroy(operaScene); operaScene = null; }
            if (cathedralScene != null && (era == null || era.CathedralAnchor == null || cathedralScene.transform.parent != era.CathedralAnchor.transform))
            {
                Destroy(cathedralScene);
                cathedralScene = null;
            }

            if (murmur != null && murmur.clip != null)
            {
                float target = on ? murmurLevel : 0f;
                if (GuideVoice.Instance != null && GuideVoice.Instance.Speaking) target *= 0.3f;
                murmur.volume = Mathf.MoveTowards(murmur.volume, target, Time.deltaTime / 2f);
                if (murmur.volume > 0f && !murmur.isPlaying) murmur.Play();
                else if (murmur.volume <= 0f && murmur.isPlaying) murmur.Stop();
            }
        }

        /// <summary>Privind spre Catedrală (în 1989), apare notița despre trepte (și ghidul o povestește).</summary>
        void LookAtCathedral()
        {
            if (cathedralNoted || cam == null || era == null || era.CathedralAnchor == null) return;
            var target = era.CathedralAnchor.transform.position;
            var to = target - cam.transform.position;
            float distance = new Vector2(to.x, to.z).magnitude;
            if (distance > 420f || distance < 3f) return;
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) return;
            if (Vector3.Angle(forward, Vector3.ProjectOnPlane(to, Vector3.up)) > 20f) return;
            cathedralNoted = true;
            era.ShowNote(CathedralTitle, CathedralNote, 9f);
        }

        public const string OperaTitle = "Balconul Operei";
        public const string OperaNote =
            "20 decembrie 1989. Peste o sută de mii de oameni umplu piața. Din balconul Operei se rostesc primele " +
            "revendicări, se formează Frontul Democratic Român, iar Timișoara e proclamată primul oraș liber de comunism.";
        public const string CathedralTitle = "Treptele Catedralei";
        public const string CathedralNote =
            "Aici, pe 17 decembrie, oamenii au cântat „Deșteaptă-te, române” și s-a tras în ei. A doua zi au revenit " +
            "cu lumânări. Lumânările sunt în amintirea celor care au murit pentru libertate.";

        // ---------------------------------------------------------------- piața din fața Operei

        void BuildOpera(Transform anchor)
        {
            operaScene = new GameObject("1989: piața Operei");
            operaScene.transform.SetParent(anchor, false);
            var rnd = new System.Random(1989);

            var crowd = new MeshData();
            var flags = new MeshData();

            // Densitatea scade spre Catedrală: lângă Operă oamenii stau umăr lângă umăr.
            AddArea(crowd, flags, rnd, crowdStart, 60f, 1.45f);
            AddArea(crowd, flags, rnd, 60f, 140f, 1.9f);
            AddArea(crowd, flags, rnd, 140f, crowdEnd, 2.7f);

            if (showBalcony)
            {
                // Oamenii din balconul Operei, cu fața spre piață, și steaguri atârnate de balustradă.
                for (float x = -balconyHalfWidth; x <= balconyHalfWidth; x += 0.85f)
                {
                    float jx = x + (float)(rnd.NextDouble() - 0.5) * 0.3f;
                    bool arm = rnd.NextDouble() < 0.35;
                    Figure(crowd, rnd, new Vector3(jx, balconyHeight, balconyDepth), 180f + (float)(rnd.NextDouble() - 0.5) * 30f,
                        0.05f, arm);
                }
                foreach (float x in new[] { -balconyHalfWidth * 0.55f, balconyHalfWidth * 0.55f })
                    HangingFlag(flags, new Vector3(x, balconyHeight + 0.95f, balconyDepth + 0.35f), 1.1f, 2.4f, 0.04f, (float)rnd.NextDouble());
            }

            AddMesh(operaScene, "Multimea", crowd, crowdMat);
            AddMesh(operaScene, "Steagurile", flags, flagMat);
            TestLog.Add($"1989: {crowd.Figures} siluete, {flags.Figures} steaguri");
        }

        void AddArea(MeshData crowd, MeshData flags, System.Random rnd, float z0, float z1, float spacing)
        {
            for (float z = z0; z < z1; z += spacing)
                for (float x = -squareHalfWidth; x < squareHalfWidth; x += spacing)
                {
                    if (rnd.NextDouble() < 0.18) continue;   // goluri firești în mulțime
                    float px = x + (float)(rnd.NextDouble() - 0.5) * spacing * 0.9f;
                    float pz = z + (float)(rnd.NextDouble() - 0.5) * spacing * 0.9f;
                    // Sosesc întâi lângă Operă, apoi tot mai departe.
                    float appear = Mathf.Clamp01((pz - crowdStart) / (crowdEnd - crowdStart) * 0.65f + (float)rnd.NextDouble() * 0.33f);
                    float yaw = 180f + (float)(rnd.NextDouble() - 0.5) * 50f;   // cu fața spre Operă
                    bool flag = rnd.NextDouble() < 0.028;
                    bool arm = flag || rnd.NextDouble() < 0.07;
                    var hand = Figure(crowd, rnd, new Vector3(px, 0f, pz), yaw, appear, arm);
                    if (flag) HeldFlag(crowd, flags, rnd, hand, yaw, appear);
                }
        }

        static readonly Color[] Coats =
        {
            new Color(0.12f, 0.11f, 0.10f), new Color(0.18f, 0.16f, 0.14f), new Color(0.14f, 0.15f, 0.18f),
            new Color(0.23f, 0.19f, 0.14f), new Color(0.28f, 0.26f, 0.24f), new Color(0.10f, 0.11f, 0.14f),
            new Color(0.20f, 0.20f, 0.20f), new Color(0.30f, 0.12f, 0.10f), new Color(0.16f, 0.20f, 0.16f),
        };

        /// <summary>O siluetă: picioare și palton (trunchi de con), umeri, cap, uneori o căciulă și un braț ridicat.
        /// Întoarce poziția mâinii ridicate (pentru steag).</summary>
        static Vector3 Figure(MeshData m, System.Random rnd, Vector3 basePos, float yawDeg, float appear, bool armUp)
        {
            float h = 1.58f + (float)rnd.NextDouble() * 0.3f;
            float w = 0.9f + (float)rnd.NextDouble() * 0.25f;
            var coat = Coats[rnd.Next(Coats.Length)] * (0.85f + (float)rnd.NextDouble() * 0.3f);
            coat.a = 1f;
            bool hat = rnd.NextDouble() < 0.45;
            var head = hat ? Coats[rnd.Next(Coats.Length)] * 0.8f : new Color(0.5f, 0.4f, 0.34f) * (0.8f + (float)rnd.NextDouble() * 0.25f);
            head.a = 1f;
            float phase = (float)rnd.NextDouble();
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            m.Figures++;

            // Corpul: inele (înălțime, rază pe x, rază pe z).
            var rings = new[]
            {
                new Vector3(0f, 0.11f * w, 0.09f),
                new Vector3(0.47f * h, 0.2f * w, 0.14f),
                new Vector3(0.8f * h, 0.23f * w, 0.14f),
                new Vector3(0.85f * h, 0.08f, 0.07f),
            };
            m.Rings(basePos, rot, rings, 6, coat, phase, h, appear, true);

            // Capul (sau căciula, puțin mai mare).
            float r = hat ? 0.125f : 0.105f;
            var headRings = new[]
            {
                new Vector3(0.85f * h, 0.06f, 0.06f),
                new Vector3(0.89f * h, r * 0.95f, r * 0.95f),
                new Vector3(0.94f * h, r, r),
                new Vector3(0.99f * h + (hat ? 0.03f : 0f), r * 0.7f, r * 0.7f),
                new Vector3(1.0f * h + (hat ? 0.05f : 0.01f), 0.02f, 0.02f),
            };
            m.Rings(basePos, rot, headRings, 6, head, phase, h, appear, false);

            var hand = basePos + rot * new Vector3(0.2f * w, h * 1.12f, 0.02f);
            if (armUp)
            {
                var shoulder = basePos + rot * new Vector3(0.19f * w, 0.79f * h, 0f);
                m.Limb(shoulder, hand, 0.045f, coat, phase, h, appear);
            }
            return hand;
        }

        void HeldFlag(MeshData crowd, MeshData flags, System.Random rnd, Vector3 hand, float yaw, float appear)
        {
            float pole = 1.3f + (float)rnd.NextDouble() * 0.6f;
            var top = hand + Vector3.up * pole;
            crowd.Limb(hand - Vector3.up * 0.15f, top + Vector3.up * 0.05f, 0.018f, new Color(0.35f, 0.27f, 0.18f), 0f, 1000f, appear);
            // Steagul pornește de la băț spre o parte, aproximativ de-a curmezișul pieței.
            var side = Quaternion.Euler(0f, yaw + 90f + (float)(rnd.NextDouble() - 0.5) * 50f, 0f) * Vector3.forward;
            flags.Flag(top, side, 1.15f, 0.76f, appear, (float)rnd.NextDouble(), 1f);
            flags.Figures++;
        }

        static void HangingFlag(MeshData flags, Vector3 top, float width, float height, float appear, float phase)
        {
            // Atârnat de balustradă: dungile sunt orizontale, iar steagul flutură puțin.
            flags.Hanging(top, width, height, appear, phase, 0.35f);
            flags.Figures++;
        }

        // ---------------------------------------------------------------- treptele Catedralei

        void BuildCathedral(Transform anchor)
        {
            cathedralScene = new GameObject("1989: lumânări pe treptele Catedralei");
            cathedralScene.transform.SetParent(anchor, false);
            var rnd = new System.Random(17121989);

            // Intrarea e spre piață (nord): latura de nord a conturului Catedralei.
            float maxZ = float.MinValue;
            var ground = new List<Vector3>();
            for (int i = 0; i + 1 < CathedralData.Ground.Length; i += 2)
            {
                var p = PalaceCatalog.ToLocal(CathedralData.Ground[i], CathedralData.Ground[i + 1], CathedralData.Lat, CathedralData.Lon);
                ground.Add(p);
                maxZ = Mathf.Max(maxZ, p.z);
            }
            float sx = 0f; int n = 0;
            foreach (var p in ground) if (p.z > maxZ - 4f) { sx += p.x; n++; }
            float cx = n > 0 ? sx / n : 0f;

            var bodies = new MeshData();
            var flames = new MeshData();
            const float depth = 8f, rise = 1.0f, half = 12f;
            int count = 0;
            for (int k = 0; k < 900 && count < 640; k++)
            {
                // Grupuri de lumânări, mai dese spre intrare și spre mijloc.
                float u = (float)rnd.NextDouble();
                float z = maxZ + 0.7f + u * u * depth;
                float spread = half * (0.55f + 0.45f * (float)rnd.NextDouble());
                float x = cx + Gauss(rnd) * spread * 0.45f;
                if (Mathf.Abs(x - cx) > half) continue;
                float y = rise * Mathf.Clamp01(1f - (z - maxZ) / depth);
                float appear = Mathf.Clamp01((z - maxZ) / depth * 0.5f + (float)rnd.NextDouble() * 0.5f);
                bool red = rnd.NextDouble() < 0.6;   // candelele roșii de plastic, și lumânări albe
                float hgt = red ? 0.11f : 0.16f + (float)rnd.NextDouble() * 0.12f;
                float rad = red ? 0.035f : 0.018f;
                var col = red ? new Color(0.55f, 0.06f, 0.05f) : new Color(0.85f, 0.82f, 0.74f);
                var b = new Vector3(x, y, z);
                bodies.Rings(b, Quaternion.identity, new[] { new Vector3(0f, rad, rad), new Vector3(hgt, rad, rad), new Vector3(hgt + 0.001f, 0.002f, 0.002f) },
                    6, col, 0f, 0f, appear * 0.01f, false);
                float phase = (float)rnd.NextDouble();
                flames.Billboard(b + Vector3.up * (hgt + 0.03f), 0.022f, phase, appear, false);
                if (rnd.NextDouble() < 0.35) flames.Billboard(b + Vector3.up * (hgt + 0.03f), 0.5f, phase, appear, true);
                count++;
            }

            AddMesh(cathedralScene, "Candele", bodies, crowdMat);
            AddMesh(cathedralScene, "Flacari", flames, flameMat);
            TestLog.Add($"1989: {count} lumânări pe treptele Catedralei");
        }

        static float Gauss(System.Random rnd)
        {
            double u1 = 1.0 - rnd.NextDouble(), u2 = rnd.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }

        static void AddMesh(GameObject parent, string name, MeshData data, Material material)
        {
            if (data.Vertices.Count == 0 || material == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = data.ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ---------------------------------------------------------------- construcția plaselor

        class MeshData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector2> Uv0 = new List<Vector2>();
            public readonly List<Vector2> Uv1 = new List<Vector2>();
            public readonly List<Vector2> Uv2 = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
            public int Figures;

            void Add(Vector3 p, Vector3 n, Color c, Vector2 a, Vector2 b, Vector2 d)
            {
                Vertices.Add(p); Normals.Add(n); Colors.Add(c); Uv0.Add(a); Uv1.Add(b); Uv2.Add(d);
            }

            /// <summary>Un corp din inele eliptice (y, rază x, rază z), închis sus. Legănatul crește cu înălțimea.</summary>
            public void Rings(Vector3 basePos, Quaternion rot, Vector3[] rings, int seg, Color color, float phase, float height,
                              float appear, bool bottomOpen)
            {
                int start = Vertices.Count;
                for (int i = 0; i < rings.Length; i++)
                {
                    var ring = rings[i];
                    float hn = height > 0f ? ring.x / (height * 1.0f) : 0f;
                    for (int s = 0; s < seg; s++)
                    {
                        float a = s * Mathf.PI * 2f / seg;
                        var local = new Vector3(Mathf.Cos(a) * ring.y, ring.x, Mathf.Sin(a) * ring.z);
                        // Normala: spre exterior, cu o înclinare după cum se îngustează corpul.
                        float slope = 0f;
                        if (i + 1 < rings.Length) slope = (ring.y - rings[i + 1].y) / Mathf.Max(0.01f, rings[i + 1].x - ring.x);
                        else if (i > 0) slope = (rings[i - 1].y - ring.y) / Mathf.Max(0.01f, ring.x - rings[i - 1].x);
                        var normal = new Vector3(Mathf.Cos(a), Mathf.Clamp(slope, -2f, 2f), Mathf.Sin(a)).normalized;
                        Add(basePos + rot * local, rot * normal, color, new Vector2(phase, Mathf.Clamp01(hn)), new Vector2(appear, 0f), Vector2.zero);
                    }
                }
                for (int i = 0; i + 1 < rings.Length; i++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a = start + i * seg + s, b = start + i * seg + (s + 1) % seg;
                        int c = a + seg, d = b + seg;
                        Triangles.Add(a); Triangles.Add(c); Triangles.Add(b);
                        Triangles.Add(b); Triangles.Add(c); Triangles.Add(d);
                    }
            }

            /// <summary>Un braț sau un băț: o prismă subțire între două puncte.</summary>
            public void Limb(Vector3 from, Vector3 to, float radius, Color color, float phase, float height, float appear)
            {
                var axis = (to - from).normalized;
                var side = Vector3.Cross(axis, Vector3.forward);
                if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(axis, Vector3.right);
                side.Normalize();
                var other = Vector3.Cross(axis, side);
                int start = Vertices.Count;
                for (int end = 0; end < 2; end++)
                {
                    var c = end == 0 ? from : to;
                    float hn = Mathf.Clamp01(c.y / Mathf.Max(0.5f, height * 1.0f));
                    for (int s = 0; s < 4; s++)
                    {
                        float a = s * Mathf.PI * 0.5f;
                        var n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                        Add(c + n * radius, n, color, new Vector2(phase, hn), new Vector2(appear, 0f), Vector2.zero);
                    }
                }
                for (int s = 0; s < 4; s++)
                {
                    int a = start + s, b = start + (s + 1) % 4, c = a + 4, d = b + 4;
                    // Ambele fețe (brațele și bețele sunt subțiri; așa nu contează ordinea colțurilor).
                    Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
                    Triangles.Add(b); Triangles.Add(d); Triangles.Add(c);
                    Triangles.Add(a); Triangles.Add(c); Triangles.Add(b);
                    Triangles.Add(b); Triangles.Add(c); Triangles.Add(d);
                }
            }

            /// <summary>Un steag ținut pe băț: uv.x de la băț (0) la capătul liber (1); flutură în jurul normalei.</summary>
            public void Flag(Vector3 top, Vector3 along, float width, float height, float appear, float phase, float amp)
            {
                var normal = Vector3.Cross(along, Vector3.up).normalized;
                Grid(top, along * width, Vector3.down * height, normal, appear, phase, amp, false);
            }

            /// <summary>Un steag atârnat (de balustradă): dungile orizontale, cade în jos.</summary>
            public void Hanging(Vector3 top, float width, float height, float appear, float phase, float amp)
            {
                // uv.x merge în jos (dungile albastru/galben/roșu se văd orizontale), uv.y de-a latul.
                Grid(top + Vector3.left * width * 0.5f, Vector3.down * height, Vector3.right * width, Vector3.forward, appear, phase, amp, true);
            }

            void Grid(Vector3 origin, Vector3 uAxis, Vector3 vAxis, Vector3 normal, float appear, float phase, float amp, bool hanging)
            {
                const int nu = 8, nv = 4;
                int start = Vertices.Count;
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        float u = (float)i / nu, v = (float)j / nv;
                        var p = origin + uAxis * u + vAxis * v;
                        Add(p, normal, Color.white, new Vector2(u, hanging ? v : 1f - v), new Vector2(appear, phase), new Vector2(amp, 0f));
                    }
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a = start + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                        Triangles.Add(a); Triangles.Add(c); Triangles.Add(b);
                        Triangles.Add(b); Triangles.Add(c); Triangles.Add(d);
                    }
            }

            /// <summary>O flacără (sau haloul ei): patru colțuri în același punct; shaderul le întoarce spre cameră.</summary>
            public void Billboard(Vector3 center, float size, float phase, float appear, bool halo)
            {
                int start = Vertices.Count;
                var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
                foreach (var c in corners)
                    Add(center, Vector3.up, Color.white, c, new Vector2(size, phase), new Vector2(appear, halo ? 1f : 0f));
                Triangles.Add(start); Triangles.Add(start + 2); Triangles.Add(start + 1);
                Triangles.Add(start + 1); Triangles.Add(start + 2); Triangles.Add(start + 3);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetColors(Colors);
                mesh.SetUVs(0, Uv0);
                mesh.SetUVs(1, Uv1);
                mesh.SetUVs(2, Uv2);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateBounds();
                // Flăcările și steagurile se mișcă în shader: limitele puțin mai mari, ca să nu dispară la margini.
                var b = mesh.bounds;
                b.Expand(2f);
                mesh.bounds = b;
                return mesh;
            }
        }
    }
}
