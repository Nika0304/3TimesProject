using System.Collections.Generic;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Piața nu mai e goală: trecători de pe la 1900–1914 se plimbă încet pe trotuare (domni cu joben, melon sau pălărie
    /// de pai, unii cu baston; doamne cu rochii lungi, pălării cu boruri largi, unele cu umbrelă), iar prin fața
    /// Teatrului trec două trăsuri. Puțini și rari, ca piața să pară vie fără să fie aglomerată (cerut de Nicoleta).
    ///  - în fața Operei: de cum se vede Opera din 1900;
    ///  - pe trotuarul fiecărui palat: după ce palatul s-a construit (pe ancora lui, deci și cu alinierea lui).
    /// Seara (PastNight) rămân mai puțini. În 1989 nu apar (acolo e mulțimea din decembrie).
    /// Mișcarea e în shader (ThreeTimes/Promenade1900); aici se face doar plasa, o dată.
    /// Se pornește singur la încărcarea scenei. Materialul și sunetul copitelor sunt în Resources/Past1900.
    /// </summary>
    public class Promenade1900 : MonoBehaviour
    {
        [Tooltip("Câți metri de trotuar la un trecător, pe fiecare sens (mai mare = mai puțini oameni)")]
        [SerializeField] float metersPerWalker = 17f;
        [Range(0f, 1f)] [SerializeField] float pairShare = 0.3f;
        [Range(0f, 1f)] [SerializeField] float hoovesLevel = 0.5f;

        PastManager past;
        PastEra era;
        Material material;
        AudioClip hoovesClip;
        AudioSource hooves;
        static readonly int RevealId = Shader.PropertyToID("_Reveal");

        class Group
        {
            public GameObject Root;
            public Transform Parent;
            public Renderer Renderer;
            public MaterialPropertyBlock Block;
            public float Reveal = -1f;
            public readonly List<Carriage> Carriages = new List<Carriage>();
        }

        struct Carriage { public Vector3 Mid; public Vector3 Path; public float Rate, Key; }

        Group opera;
        Group[] palaces = new Group[0];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<Promenade1900>() != null) return;
            new GameObject("Trecătorii din 1900").AddComponent<Promenade1900>();
        }

        void Start()
        {
            past = FindFirstObjectByType<PastManager>();
            era = FindFirstObjectByType<PastEra>();
            var m = Resources.Load<Material>("Past1900/Promenade1900");
            if (m != null) material = new Material(m);
            else Debug.LogWarning("[3Times] Trecătorii: lipsește materialul Past1900/Promenade1900");
            hoovesClip = Resources.Load<AudioClip>("Past1900/Hooves1900");
            var go = new GameObject("Copitele");
            go.transform.SetParent(transform, false);
            hooves = go.AddComponent<AudioSource>();
            hooves.clip = hoovesClip;
            hooves.loop = true;
            hooves.playOnAwake = false;
            hooves.spatialBlend = 1f;
            hooves.rolloffMode = AudioRolloffMode.Linear;
            hooves.minDistance = 4f;
            hooves.maxDistance = 45f;
            hooves.volume = 0f;
        }

        void Update()
        {
            if (material == null || past == null || era == null) return;
            bool pastOn = past.Active && era.Year != Revolution1989.Year && Revolution1989.Weight < 0.5f;

            // În fața Operei.
            bool operaOn = pastOn && past.FacadeVisible && !past.OperaHidden && past.AlignRoot != null;
            if (opera != null && (opera.Root == null || opera.Parent != past.AlignRoot)) { Drop(opera); opera = null; }
            if (operaOn && opera == null) opera = BuildOpera(past.AlignRoot);
            Show(opera, operaOn, past.RiseProgress);

            // Pe trotuarele palatelor.
            if (palaces.Length != era.PalaceCount) palaces = new Group[era.PalaceCount];
            for (int i = 0; i < palaces.Length; i++)
            {
                float reveal = 0f;
                var anchor = pastOn ? era.PalaceShown(i, out reveal) : null;
                if (palaces[i] != null && (palaces[i].Root == null || (anchor != null && palaces[i].Parent != anchor)))
                {
                    Drop(palaces[i]);
                    palaces[i] = null;
                }
                if (anchor != null && palaces[i] == null) palaces[i] = BuildPalace(i, anchor);
                Show(palaces[i], anchor != null, anchor != null ? reveal : 0f);
            }

            Hooves(operaOn);
        }

        void Show(Group g, bool on, float built)
        {
            if (g == null || g.Root == null) return;
            if (g.Root.activeSelf != on) g.Root.SetActive(on);
            if (!on) { g.Reveal = -1f; return; }
            // Apar după ce clădirea e aproape gata, nu peste schele.
            float target = Mathf.InverseLerp(0.85f, 1f, built);
            float r = g.Reveal < 0f ? 0f : Mathf.MoveTowards(g.Reveal, target, Time.deltaTime / 4f);
            if (r != g.Reveal && g.Renderer != null)
            {
                g.Reveal = r;
                g.Block.SetFloat(RevealId, r);
                g.Renderer.SetPropertyBlock(g.Block);
            }
        }

        static void Drop(Group g)
        {
            if (g != null && g.Root != null) Destroy(g.Root);
        }

        /// <summary>Copitele se aud de la trăsura cea mai apropiată (aceeași mișcare ca în shader).</summary>
        void Hooves(bool on)
        {
            if (hooves == null || hoovesClip == null) return;
            float target = 0f;
            var cam = Camera.main;
            if (on && opera != null && opera.Carriages.Count > 0 && cam != null && opera.Reveal > 0.5f)
            {
                float best = float.MaxValue;
                Vector3 where = Vector3.zero;
                float t = Time.timeSinceLevelLoad;
                foreach (var c in opera.Carriages)
                {
                    float f = Mathf.Repeat(t * c.Rate + c.Key, 1f);
                    if (f < 0.07f || f > 0.93f) continue;
                    var world = opera.Root.transform.TransformPoint(c.Mid + c.Path * (f - 0.5f));
                    float d = (world - cam.transform.position).sqrMagnitude;
                    if (d < best) { best = d; where = world; }
                }
                if (best < float.MaxValue)
                {
                    hooves.transform.position = where;
                    target = hoovesLevel;
                }
            }
            if (GuideVoice.Instance != null && GuideVoice.Instance.Speaking) target *= 0.3f;
            hooves.volume = Mathf.MoveTowards(hooves.volume, target, Time.deltaTime / 1.5f);
            if (hooves.volume > 0f && !hooves.isPlaying) hooves.Play();
            else if (hooves.volume <= 0f && hooves.isPlaying) hooves.Stop();
        }

        // ---------------------------------------------------------------- unde se plimbă

        Group BuildOpera(Transform anchor)
        {
            var rnd = new System.Random(1900);
            var mesh = new People();
            var g = new Group();
            // Trotuarul din fața Teatrului (x de-a lungul fațadei, z spre piață), câte un sens pe fiecare parte.
            Lane(mesh, rnd, new Vector3(-27f, 0f, 3.4f), new Vector3(27f, 0f, 3.4f), false);
            Lane(mesh, rnd, new Vector3(27f, 0f, 4.3f), new Vector3(-27f, 0f, 4.3f), false);
            // Câțiva care vin din piață spre Teatru sau pleacă.
            Lane(mesh, rnd, new Vector3(-11f, 0f, 60f), new Vector3(-11f, 0f, 7f), true);
            Lane(mesh, rnd, new Vector3(12f, 0f, 7f), new Vector3(12f, 0f, 60f), true);
            // O pereche care stă de vorbă lângă intrare.
            Standing(mesh, rnd, new Vector3(-3.2f, 0f, 5.6f), 40f);
            Standing(mesh, rnd, new Vector3(-2.6f, 0f, 6.1f), 220f);
            // Două trăsuri pe drumul din fața Teatrului, în sensuri opuse, pe benzi diferite.
            AddCarriage(mesh, g, rnd, new Vector3(-70f, 0f, 10.5f), new Vector3(70f, 0f, 10.5f), 2.6f);
            AddCarriage(mesh, g, rnd, new Vector3(70f, 0f, 16f), new Vector3(-70f, 0f, 16f), 2.3f);
            return Finish(g, anchor, "Trecători: fața Operei", mesh);
        }

        Group BuildPalace(int index, Transform anchor)
        {
            var spec = PalaceCatalog.Palaces[index];
            var rnd = new System.Random(1912 + index * 31);
            var mesh = new People();
            PalaceCatalog.Origin(spec, out double lat0, out double lon0);
            var pts = new List<Vector3>();
            for (int i = 0; i + 1 < spec.Facade.Length; i += 2)
                pts.Add(PalaceCatalog.ToLocal(spec.Facade[i], spec.Facade[i + 1], lat0, lon0));
            var inside = PalaceCatalog.ToLocal(spec.InsideLat, spec.InsideLon, lat0, lon0);
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[i + 1];
                var along = b - a;
                float length = along.magnitude;
                if (length < 9f) continue;
                along /= length;
                var normal = new Vector3(along.z, 0f, -along.x);
                if (Vector3.Dot(normal, inside - (a + b) * 0.5f) > 0f) normal = -normal;
                // Trotuarul: un sens mai aproape de vitrine, celălalt mai spre margine (felinarele sunt la 3,6 m).
                var a1 = a + along * 1.2f;
                var b1 = b - along * 1.2f;
                Lane(mesh, rnd, a1 + normal * 2.0f, b1 + normal * 2.0f, false);
                Lane(mesh, rnd, b1 + normal * 2.8f, a1 + normal * 2.8f, false);
            }
            return Finish(new Group(), anchor, "Trecători: " + spec.Name, mesh);
        }

        void Lane(People mesh, System.Random rnd, Vector3 from, Vector3 to, bool sparse)
        {
            var path = to - from;
            float length = path.magnitude;
            if (length < 6f) return;
            var dir = path / length;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            var side = new Vector3(dir.z, 0f, -dir.x);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / (metersPerWalker * (sparse ? 2.2f : 1f))));
            var mid = (from + to) * 0.5f;
            for (int k = 0; k < count; k++)
            {
                float speed = 1.0f + (float)rnd.NextDouble() * 0.35f;   // plimbare, nu grabă
                float rate = speed / length;
                // Faze împrăștiate egal (cu puțin joc): nu vin în grupuri.
                float key = (k + (float)rnd.NextDouble() * 0.6f) / count;
                float appear = (float)rnd.NextDouble() * 0.8f;
                bool pair = rnd.NextDouble() < pairShare;
                var offset = side * (pair ? -0.3f : (float)(rnd.NextDouble() - 0.5) * 0.4f);
                Person(mesh, rnd, mid + offset, yaw, path, rate, key, appear, pair ? 1 : -1);
                if (pair) Person(mesh, rnd, mid + side * 0.35f, yaw, path, rate, key, appear, 0);
            }
        }

        void Standing(People mesh, System.Random rnd, Vector3 at, float yaw)
        {
            Person(mesh, rnd, at, yaw, Vector3.zero, 0f, (float)rnd.NextDouble(), (float)rnd.NextDouble() * 0.5f, -1);
        }

        Group Finish(Group g, Transform anchor, string name, People mesh)
        {
            g.Parent = anchor;
            g.Root = new GameObject(name);
            g.Root.transform.SetParent(anchor, false);
            g.Block = new MaterialPropertyBlock();
            if (mesh.Vertices.Count > 0)
            {
                var go = new GameObject("Siluete");
                go.transform.SetParent(g.Root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh(name);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                g.Renderer = r;
                g.Block.SetFloat(RevealId, 0f);
                r.SetPropertyBlock(g.Block);
            }
            g.Root.SetActive(false);
            TestLog.Add($"{name}: {mesh.Figures} siluete");
            return g;
        }

        // ---------------------------------------------------------------- oamenii

        static readonly Color[] MenCoats =
        {
            new Color(0.11f, 0.10f, 0.10f), new Color(0.19f, 0.17f, 0.15f), new Color(0.14f, 0.15f, 0.20f),
            new Color(0.27f, 0.23f, 0.19f), new Color(0.32f, 0.31f, 0.30f),
        };
        static readonly Color[] Dresses =
        {
            new Color(0.86f, 0.82f, 0.72f), new Color(0.60f, 0.44f, 0.43f), new Color(0.21f, 0.23f, 0.31f),
            new Color(0.46f, 0.50f, 0.42f), new Color(0.52f, 0.51f, 0.53f), new Color(0.40f, 0.30f, 0.22f),
            new Color(0.12f, 0.11f, 0.12f),
        };
        static readonly Color Skin = new Color(0.74f, 0.60f, 0.50f);
        static readonly Color Straw = new Color(0.80f, 0.71f, 0.50f);

        /// <summary>Un trecător: gender = 1 domn, 0 doamnă, −1 la întâmplare.</summary>
        static void Person(People m, System.Random rnd, Vector3 at, float yaw, Vector3 path, float rate, float key, float appear, int gender)
        {
            bool man = gender == 1 || (gender == -1 && rnd.NextDouble() < 0.5);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var p = new Motion { Path = path, Rate = rate, Key = key, Appear = appear, Phase = (float)rnd.NextDouble() };
            m.Figures++;
            if (man) Gentleman(m, rnd, at, rot, p);
            else Lady(m, rnd, at, rot, p);
        }

        static void Gentleman(People m, System.Random rnd, Vector3 at, Quaternion rot, Motion p)
        {
            float h = 1.68f + (float)rnd.NextDouble() * 0.14f;
            p.Height = h;
            var coat = Pick(rnd, MenCoats);
            var trousers = coat * 0.8f; trousers.a = 1f;
            // Picioarele (în contratimp) și redingota până la genunchi.
            for (int s = -1; s <= 1; s += 2)
                m.Prism(at + rot * new Vector3(s * 0.09f, 0.02f, 0f), at + rot * new Vector3(s * 0.09f, 0.5f * h, 0f), 0.065f, 5, trousers, p, s);
            m.Rings(at, rot, new[]
            {
                new Vector3(0.30f * h, 0.20f, 0.15f), new Vector3(0.52f * h, 0.18f, 0.12f),
                new Vector3(0.78f * h, 0.22f, 0.13f), new Vector3(0.83f * h, 0.075f, 0.07f),
            }, 7, coat, p);
            // Brațele, lăsate pe lângă corp.
            for (int s = -1; s <= 1; s += 2)
                m.Prism(at + rot * new Vector3(s * 0.22f, 0.78f * h, 0f), at + rot * new Vector3(s * 0.25f, 0.47f * h, 0.03f), 0.045f, 4, coat, p, 0);
            Head(m, at, rot, h, p);
            // Pălăria: joben, melon sau pălărie de pai (vara).
            double kind = rnd.NextDouble();
            float top = 0.985f * h;
            if (kind < 0.4)
            {
                var c = new Color(0.07f, 0.07f, 0.08f);
                m.Rings(at, rot, new[] { new Vector3(top, 0.17f, 0.17f), new Vector3(top + 0.012f, 0.17f, 0.17f), new Vector3(top + 0.014f, 0.095f, 0.095f),
                    new Vector3(top + 0.19f, 0.1f, 0.1f), new Vector3(top + 0.192f, 0.01f, 0.01f) }, 8, c, p);
            }
            else if (kind < 0.8)
            {
                var c = new Color(0.10f, 0.09f, 0.08f);
                m.Rings(at, rot, new[] { new Vector3(top, 0.15f, 0.15f), new Vector3(top + 0.01f, 0.15f, 0.15f), new Vector3(top + 0.012f, 0.1f, 0.1f),
                    new Vector3(top + 0.08f, 0.095f, 0.095f), new Vector3(top + 0.12f, 0.05f, 0.05f), new Vector3(top + 0.125f, 0.01f, 0.01f) }, 8, c, p);
            }
            else
            {
                m.Rings(at, rot, new[] { new Vector3(top, 0.19f, 0.19f), new Vector3(top + 0.01f, 0.19f, 0.19f), new Vector3(top + 0.012f, 0.1f, 0.1f),
                    new Vector3(top + 0.07f, 0.1f, 0.1f), new Vector3(top + 0.072f, 0.01f, 0.01f) }, 8, Straw, p);
            }
            // Unii au baston.
            if (rnd.NextDouble() < 0.3)
                m.Prism(at + rot * new Vector3(0.27f, 0.47f * h, 0.12f), at + rot * new Vector3(0.3f, 0.01f, 0.32f), 0.012f, 4, new Color(0.2f, 0.14f, 0.09f), p, 0);
        }

        static void Lady(People m, System.Random rnd, Vector3 at, Quaternion rot, Motion p)
        {
            float h = 1.58f + (float)rnd.NextDouble() * 0.12f;
            p.Height = h;
            var dress = Pick(rnd, Dresses);
            // Fusta lungă, în clopot, talia subțire, bluza.
            m.Rings(at, rot, new[]
            {
                new Vector3(0.01f, 0.33f, 0.29f), new Vector3(0.22f * h, 0.29f, 0.25f), new Vector3(0.5f * h, 0.19f, 0.15f),
                new Vector3(0.6f * h, 0.12f, 0.095f), new Vector3(0.74f * h, 0.17f, 0.115f), new Vector3(0.8f * h, 0.18f, 0.1f),
                new Vector3(0.84f * h, 0.06f, 0.06f),
            }, 9, dress, p);
            for (int s = -1; s <= 1; s += 2)
                m.Prism(at + rot * new Vector3(s * 0.18f, 0.78f * h, 0f), at + rot * new Vector3(s * 0.2f, 0.5f * h, 0.06f), 0.04f, 4, dress, p, 0);
            Head(m, at, rot, h, p);
            // Pălăria cu boruri largi (borul ușor lăsat).
            var hat = rnd.NextDouble() < 0.5 ? Straw : Pick(rnd, Dresses) * 0.85f;
            hat.a = 1f;
            float top = 0.97f * h;
            m.Rings(at, rot, new[] { new Vector3(top - 0.015f, 0.27f, 0.25f), new Vector3(top + 0.005f, 0.27f, 0.25f), new Vector3(top + 0.012f, 0.11f, 0.11f),
                new Vector3(top + 0.09f, 0.1f, 0.1f), new Vector3(top + 0.095f, 0.01f, 0.01f) }, 10, hat, p);
            // Unele au umbrelă de soare.
            if (rnd.NextDouble() < 0.25)
            {
                var hand = at + rot * new Vector3(0.2f, 0.52f * h, 0.12f);
                var tip = at + rot * new Vector3(0.12f, 1.2f * h, 0.02f);
                m.Prism(hand, tip, 0.01f, 4, new Color(0.25f, 0.2f, 0.15f), p, 0);
                var cover = rnd.NextDouble() < 0.6 ? new Color(0.92f, 0.9f, 0.85f) : Pick(rnd, Dresses);
                cover.a = 1f;
                m.Rings(new Vector3(tip.x, 0f, tip.z), Quaternion.identity, new[] { new Vector3(tip.y - 0.17f, 0.45f, 0.45f),
                    new Vector3(tip.y - 0.04f, 0.25f, 0.25f), new Vector3(tip.y, 0.02f, 0.02f) }, 10, cover, p);
            }
        }

        static void Head(People m, Vector3 at, Quaternion rot, float h, Motion p)
        {
            m.Rings(at, rot, new[]
            {
                new Vector3(0.84f * h, 0.055f, 0.055f), new Vector3(0.88f * h, 0.095f, 0.1f), new Vector3(0.93f * h, 0.1f, 0.11f),
                new Vector3(0.975f * h, 0.085f, 0.09f), new Vector3(0.99f * h, 0.02f, 0.02f),
            }, 7, Skin, p);
        }

        static Color Pick(System.Random rnd, Color[] colors)
        {
            var c = colors[rnd.Next(colors.Length)] * (0.88f + (float)rnd.NextDouble() * 0.24f);
            c.a = 1f;
            return c;
        }

        // ---------------------------------------------------------------- trăsurile

        static void AddCarriage(People m, Group g, System.Random rnd, Vector3 from, Vector3 to, float speed)
        {
            var path = to - from;
            float length = path.magnitude;
            var dir = path / length;
            var rot = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            var at = (from + to) * 0.5f;
            var p = new Motion { Path = path, Rate = speed / length, Key = (float)rnd.NextDouble(), Appear = 0.2f, Phase = 0.3f, Height = 2.1f };
            g.Carriages.Add(new Carriage { Mid = at, Path = path, Rate = p.Rate, Key = p.Key });
            m.Figures++;

            var horse = rnd.NextDouble() < 0.5 ? new Color(0.30f, 0.19f, 0.11f) : new Color(0.13f, 0.10f, 0.08f);
            var body = new Color(0.08f, 0.08f, 0.09f);
            var wood = new Color(0.28f, 0.19f, 0.12f);
            System.Func<float, float, float, Vector3> L = (x, y, z) => at + rot * new Vector3(x, y, z);

            // Calul: trunchi, gât, cap, coadă și patru picioare (în diagonală, la trap).
            m.Box(L(0f, 1.27f, 2.45f), new Vector3(0.5f, 0.6f, 1.45f), rot, horse, p);
            m.Prism(L(0f, 1.45f, 3.05f), L(0f, 1.95f, 3.4f), 0.15f, 6, horse, p, 0);
            m.Prism(L(0f, 2.0f, 3.35f), L(0f, 1.78f, 3.85f), 0.11f, 6, horse, p, 0);
            m.Prism(L(0f, 1.45f, 1.75f), L(0f, 0.95f, 1.6f), 0.05f, 4, horse * 0.7f, p, 0);
            m.Prism(L(-0.17f, 0.98f, 3.0f), L(-0.17f, 0.02f, 3.0f), 0.055f, 5, horse, p, 1);
            m.Prism(L(0.17f, 0.98f, 1.9f), L(0.17f, 0.02f, 1.9f), 0.06f, 5, horse, p, 1);
            m.Prism(L(0.17f, 0.98f, 3.0f), L(0.17f, 0.02f, 3.0f), 0.055f, 5, horse, p, -1);
            m.Prism(L(-0.17f, 0.98f, 1.9f), L(-0.17f, 0.02f, 1.9f), 0.06f, 5, horse, p, -1);
            // Hulubele, de la trăsură la cal.
            m.Prism(L(-0.45f, 1.15f, 0.85f), L(-0.32f, 1.3f, 2.9f), 0.025f, 4, wood, p, 0);
            m.Prism(L(0.45f, 1.15f, 0.85f), L(0.32f, 1.3f, 2.9f), 0.025f, 4, wood, p, 0);
            // Trăsura: cutia, capota lăsată, capra vizitiului, roțile.
            m.Box(L(0f, 1.3f, -0.1f), new Vector3(1.25f, 0.75f, 1.6f), rot, body, p);
            m.Box(L(0f, 1.95f, -0.55f), new Vector3(1.28f, 0.55f, 0.7f), rot, body * 1.4f, p);
            m.Box(L(0f, 1.62f, 0.95f), new Vector3(0.95f, 0.18f, 0.45f), rot, body, p);
            foreach (var w in new[] { new Vector4(-0.7f, 0.47f, -0.55f, 0f), new Vector4(0.7f, 0.47f, -0.55f, 0f), new Vector4(-0.68f, 0.38f, 0.72f, 0f), new Vector4(0.68f, 0.38f, 0.72f, 0f) })
                m.Prism(L(w.x - 0.03f, w.y, w.z), L(w.x + 0.03f, w.y, w.z), w.y, 12, wood, p, 0);
            // Vizitiul, pe capră, cu joben.
            var coach = new Color(0.1f, 0.1f, 0.11f);
            m.Rings(L(0f, 0f, 1.0f), rot, new[] { new Vector3(1.7f, 0.2f, 0.16f), new Vector3(2.1f, 0.2f, 0.13f), new Vector3(2.25f, 0.07f, 0.07f) }, 6, coach, p);
            m.Rings(L(0f, 0f, 1.0f), rot, new[] { new Vector3(2.25f, 0.06f, 0.06f), new Vector3(2.32f, 0.1f, 0.1f), new Vector3(2.4f, 0.085f, 0.085f),
                new Vector3(2.42f, 0.15f, 0.15f), new Vector3(2.43f, 0.09f, 0.09f), new Vector3(2.6f, 0.09f, 0.09f), new Vector3(2.61f, 0.01f, 0.01f) }, 7, coach, p);
        }

        // ---------------------------------------------------------------- plasa

        class Motion
        {
            public Vector3 Path;
            public float Rate, Key, Appear, Phase, Height = 1.7f;
        }

        class People
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector2> Uv0 = new List<Vector2>(), Uv1 = new List<Vector2>(), Uv2 = new List<Vector2>(), Uv3 = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
            public int Figures;
            float reach;

            void Add(Vector3 v, Vector3 n, Color c, Motion p, float leg)
            {
                Vertices.Add(v); Normals.Add(n); Colors.Add(c);
                Uv0.Add(new Vector2(p.Phase, Mathf.Clamp01(v.y / Mathf.Max(0.5f, p.Height))));
                Uv1.Add(new Vector2(p.Appear, leg));
                Uv2.Add(new Vector2(p.Path.x, p.Path.z));
                Uv3.Add(new Vector2(p.Rate, p.Key));
                reach = Mathf.Max(reach, p.Path.magnitude * 0.5f);
            }

            /// <summary>Un corp din inele eliptice (înălțime, rază x, rază z), rotit în jurul verticalei.</summary>
            public void Rings(Vector3 at, Quaternion rot, Vector3[] rings, int seg, Color color, Motion p)
            {
                int start = Vertices.Count;
                for (int i = 0; i < rings.Length; i++)
                {
                    var ring = rings[i];
                    float slope = 0f;
                    if (i + 1 < rings.Length) slope = (ring.y - rings[i + 1].y) / Mathf.Max(0.01f, rings[i + 1].x - ring.x);
                    else if (i > 0) slope = (rings[i - 1].y - ring.y) / Mathf.Max(0.01f, ring.x - rings[i - 1].x);
                    for (int s = 0; s < seg; s++)
                    {
                        float a = s * Mathf.PI * 2f / seg;
                        var local = new Vector3(Mathf.Cos(a) * ring.y, ring.x, Mathf.Sin(a) * ring.z);
                        var normal = new Vector3(Mathf.Cos(a), Mathf.Clamp(slope, -2f, 2f), Mathf.Sin(a)).normalized;
                        Add(at + rot * local, rot * normal, color, p, 0f);
                    }
                }
                for (int i = 0; i + 1 < rings.Length; i++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a = start + i * seg + s, b = start + i * seg + (s + 1) % seg, c = a + seg, d = b + seg;
                        Triangles.Add(a); Triangles.Add(c); Triangles.Add(b);
                        Triangles.Add(b); Triangles.Add(c); Triangles.Add(d);
                    }
            }

            /// <summary>O prismă între două puncte (picior, braț, baston, roată); leg = −1/+1 pentru pași.</summary>
            public void Prism(Vector3 from, Vector3 to, float radius, int sides, Color color, Motion p, float leg)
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
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        var n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                        Add(c + n * radius, n, color, p, leg);
                    }
                }
                for (int s = 0; s < sides; s++)
                {
                    int a = start + s, b = start + (s + 1) % sides, c = a + sides, d = b + sides;
                    Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
                    Triangles.Add(b); Triangles.Add(d); Triangles.Add(c);
                    Triangles.Add(a); Triangles.Add(c); Triangles.Add(b);
                    Triangles.Add(b); Triangles.Add(c); Triangles.Add(d);
                }
                // Capetele (la roți se văd).
                if (sides >= 8)
                    for (int end = 0; end < 2; end++)
                    {
                        int o = start + end * sides;
                        for (int s = 1; s + 1 < sides; s++)
                        {
                            Triangles.Add(o); Triangles.Add(o + s); Triangles.Add(o + s + 1);
                            Triangles.Add(o); Triangles.Add(o + s + 1); Triangles.Add(o + s);
                        }
                    }
            }

            /// <summary>O cutie (trunchiul calului, caroseria trăsurii).</summary>
            public void Box(Vector3 center, Vector3 size, Quaternion rot, Color color, Motion p)
            {
                var h = size * 0.5f;
                var faces = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var f in faces)
                {
                    var u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                    var v = Vector3.Cross(f, u);
                    int start = Vertices.Count;
                    var c0 = Vector3.Scale(f, h);
                    var du = Vector3.Scale(u, h);
                    var dv = Vector3.Scale(v, h);
                    var n = rot * f;
                    Add(center + rot * (c0 - du - dv), n, color, p, 0f);
                    Add(center + rot * (c0 + du - dv), n, color, p, 0f);
                    Add(center + rot * (c0 + du + dv), n, color, p, 0f);
                    Add(center + rot * (c0 - du + dv), n, color, p, 0f);
                    Triangles.Add(start); Triangles.Add(start + 1); Triangles.Add(start + 2);
                    Triangles.Add(start); Triangles.Add(start + 2); Triangles.Add(start + 3);
                    Triangles.Add(start); Triangles.Add(start + 2); Triangles.Add(start + 1);
                    Triangles.Add(start); Triangles.Add(start + 3); Triangles.Add(start + 2);
                }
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
                mesh.SetUVs(3, Uv3);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateBounds();
                // Se mișcă în shader de-a lungul drumului: limitele cuprind tot drumul.
                var b = mesh.bounds;
                b.Expand(reach * 2f + 2f);
                mesh.bounds = b;
                return mesh;
            }
        }
    }
}
