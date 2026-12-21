using System;
using ThreeTimes.Data;
using ThreeTimes.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Ora reală în Trecut: după apus (calculat pentru Timișoara, după ceasul telefonului) sau când camera vede
    /// întuneric, piața veche intră în seară: ferestre aprinse pe alocuri, lumina caldă a felinarelor jos pe ziduri
    /// (PastLit, prin _PastNight) și mai puțini oameni pe trotuar (Promenade1900).
    /// Pentru teste: Meniu → „Seara în Trecut” trece prin Automat / Mereu seara / Mereu ziua.
    /// Se pornește singur la încărcarea scenei.
    /// </summary>
    public class PastNight : MonoBehaviour
    {
        const double Lat = 45.7537, Lon = 21.2257;
        const string PrefKey = "3times.pastNight";   // 0 automat, 1 mereu seara, 2 mereu ziua
        static readonly int NightId = Shader.PropertyToID("_PastNight");
        static readonly string[] Labels = { "Seara în Trecut: după ceas", "Seara în Trecut: mereu seara", "Seara în Trecut: mereu ziua" };

        /// <summary>Cât de seară e acum în Trecut: 0 (zi) … 1 (noapte), lin.</summary>
        public static float Night { get; private set; }

        PastLook look;
        UIRouter router;
        Label menuLabel;
        int mode;
        float nextSun;
        float sunNight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<PastNight>() != null) return;
            new GameObject("Seara în Trecut").AddComponent<PastNight>();
        }

        void Start()
        {
            look = FindFirstObjectByType<PastLook>();
            router = FindFirstObjectByType<UIRouter>();
            mode = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 2);
            var doc = FindFirstObjectByType<UIDocument>();
            var root = doc != null ? doc.rootVisualElement : null;
            var button = root?.Q<Button>("menu-night");
            menuLabel = root?.Q<Label>("menu-night-text");
            if (button != null) button.clicked += Cycle;
            ShowMode();
            Shader.SetGlobalFloat(NightId, 0f);
        }

        void Cycle()
        {
            mode = (mode + 1) % 3;
            PlayerPrefs.SetInt(PrefKey, mode);
            PlayerPrefs.Save();
            ShowMode();
            if (router != null) router.Toast(Labels[mode], 2f);
            TestLog.Add(Labels[mode]);
        }

        void ShowMode()
        {
            if (menuLabel != null) menuLabel.text = Labels[mode];
        }

        void Update()
        {
            if (Time.realtimeSinceStartup >= nextSun)
            {
                nextSun = Time.realtimeSinceStartup + 30f;
                float elevation = SunElevation(DateTime.UtcNow);
                // Seara începe puțin înainte de apus și e deplină la sfârșitul amurgului civil (−6°).
                sunNight = Mathf.InverseLerp(3f, -6f, elevation);
            }
            float target;
            if (mode == 1) target = 1f;
            else if (mode == 2) target = 0f;
            else
            {
                // Și camera: o zi foarte înnorată de iarnă e aproape seară.
                float dark = look != null ? Mathf.InverseLerp(0.4f, 0.12f, look.Brightness) : 0f;
                target = Mathf.Max(sunNight, dark * 0.7f);
            }
            Night = Mathf.MoveTowards(Night, target, Time.deltaTime / 3f);
            Shader.SetGlobalFloat(NightId, Night);
        }

        /// <summary>Înălțimea Soarelui deasupra orizontului (grade) în Piața Victoriei, la momentul dat.</summary>
        public static float SunElevation(DateTime utc)
        {
            double d = (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
            double rad = Math.PI / 180.0;
            double g = (357.529 + 0.98560028 * d) * rad;
            double q = 280.459 + 0.98564736 * d;
            double l = (q + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * rad;
            double e = (23.439 - 0.00000036 * d) * rad;
            double ra = Math.Atan2(Math.Cos(e) * Math.Sin(l), Math.Cos(l));
            double dec = Math.Asin(Math.Sin(e) * Math.Sin(l));
            double gmst = (18.697374558 + 24.06570982441908 * d) % 24.0;
            double lst = (gmst * 15.0 + Lon) * rad;
            double ha = lst - ra;
            double lat = Lat * rad;
            double alt = Math.Asin(Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(ha));
            return (float)(alt / rad);
        }
    }
}
