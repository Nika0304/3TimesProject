using ThreeTimes.AR;
using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// „Postamentul” unei clădiri vechi: urmează ancora ARCore, dar o ține pe pământ și dreaptă.
    ///
    /// La testul din 6 dec, Catedrala plutea deasupra pământului și la un moment dat a început să alunece singură:
    /// ancorele ARCore își schimbă poziția când localizarea se corectează, iar înălțimea terenului din Google poate
    /// greși cu câțiva metri. Aici:
    /// - înălțimea vine din telefon (pământul e la ~1,45 m sub cameră; Piața Victoriei e plată), nu din ancoră;
    /// - clădirea se rotește doar în jurul verticalei (nu se înclină);
    /// - corecturile mici se fac lin, în ~1 s, nu dintr-odată;
    /// - cât localizarea e slabă (privești cerul sau pământul, ARCore pierde reperele), clădirea stă pe loc în loc
    ///   să alunece odată cu lumea AR;
    /// - când localizarea devine mult mai bună (te-ai apropiat), PastEra cere o ancoră nouă și o mută aici (Replace).
    /// </summary>
    public class AnchorStand : MonoBehaviour
    {
        public static GeospatialTracker Tracker;
        public static Camera Cam;

        const float EyeHeight = 1.45f;     // cât de sus ții telefonul, în medie
        const double TrustYaw = 12;        // grade
        const double TrustHorizontal = 8;  // metri

        /// <summary>Ancora ARCore pe care o urmează.</summary>
        public Transform Raw { get; private set; }
        /// <summary>Precizia localizării când s-a creat ancora (ca să știm când merită una mai bună).</summary>
        public double HorizontalAccuracy { get; private set; }
        public double YawAccuracy { get; private set; }
        /// <summary>Numele clădirii pentru corectura de aliniere (AlignStore): „Catedrala”, „Palatul Weiss”...</summary>
        public string Id { get; set; }
        /// <summary>Orientarea ancorei (doar în jurul verticalei), fără corectura de aliniere.</summary>
        public Quaternion BaseRotation { get; private set; } = Quaternion.identity;
        /// <summary>Cât timp aliniezi cu degetul, clădirea urmează imediat (fără netezire).</summary>
        public static bool Snappy;

        /// <summary>Ancoră de rezervă (fără teren Google), mai puțin sigură.</summary>
        public bool Fallback { get; private set; }

        static int groundFrame = -1;
        static float groundY;
        static bool hasGround;
        bool placed;

        public static AnchorStand Create(string name, GameObject raw, GeoFix fix, bool fallback, string id = null)
        {
            var go = new GameObject(name);
            var stand = go.AddComponent<AnchorStand>();
            stand.Id = id;
            stand.Replace(raw, fix, fallback);
            stand.Follow(true);
            return stand;
        }

        /// <summary>Trece pe o ancoră nouă (mai precisă); clădirea alunecă lin până acolo.</summary>
        public void Replace(GameObject raw, GeoFix fix, bool fallback)
        {
            if (Raw != null && Raw.gameObject != raw) Destroy(Raw.gameObject);
            Raw = raw != null ? raw.transform : null;
            HorizontalAccuracy = fix.HorizontalAccuracy;
            YawAccuracy = fix.YawAccuracy;
            Fallback = fallback;
        }

        /// <summary>Merită o ancoră nouă: localizarea de acum e mult mai bună decât cea de la creare.</summary>
        public bool WantsBetter(GeoFix now)
        {
            if (now.YawAccuracy > TrustYaw || now.HorizontalAccuracy > TrustHorizontal) return false;
            return Fallback
                || YawAccuracy > now.YawAccuracy * 1.8 + 1.0
                || HorizontalAccuracy > now.HorizontalAccuracy * 1.8 + 0.5;
        }

        void LateUpdate() => Follow(false);

        void Follow(bool force)
        {
            if (Raw == null) return;
            UpdateGround();

            var fix = Tracker != null ? Tracker.Fix : null;
            bool trusted = fix.HasValue && fix.Value.YawAccuracy <= TrustYaw && fix.Value.HorizontalAccuracy <= TrustHorizontal;
            if (placed && !trusted && !force && !Snappy) return;

            var target = Raw.position;
            if (hasGround) target.y = groundY;
            var rotation = Quaternion.Euler(0f, Raw.rotation.eulerAngles.y, 0f);
            BaseRotation = rotation;
            // Corectura făcută de mână, pe loc (PastAlign): mutare în cadrul ancorei și rotire în jurul verticalei.
            var fixUp = AlignStore.Get(Id);
            target += rotation * new Vector3(fixUp.x, fixUp.y, fixUp.z);
            rotation *= Quaternion.Euler(0f, fixUp.w, 0f);

            if (!placed || force || Snappy || (target - transform.position).sqrMagnitude > 400f)
            {
                transform.SetPositionAndRotation(target, rotation);
                placed = true;
                return;
            }
            float k = 1f - Mathf.Exp(-Time.deltaTime * 2.5f);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, target, k),
                Quaternion.Slerp(transform.rotation, rotation, k));
        }

        /// <summary>Înălțimea pământului: sub cameră, mediată lent (aplecările telefonului nu o mișcă).</summary>
        static void UpdateGround()
        {
            if (groundFrame == Time.frameCount) return;
            groundFrame = Time.frameCount;
            if (Cam == null) Cam = Camera.main;
            if (Cam == null) return;
            float target = Cam.transform.position.y - EyeHeight;
            if (!hasGround) { groundY = target; hasGround = true; }
            else groundY = Mathf.Lerp(groundY, target, 1f - Mathf.Exp(-Time.deltaTime * 0.3f));
        }

        /// <summary>Uită pământul (la o sesiune AR nouă, lumea are altă origine).</summary>
        public static void ResetGround() => hasGround = false;

        void OnDestroy()
        {
            if (Raw != null) Destroy(Raw.gameObject);
        }
    }
}
