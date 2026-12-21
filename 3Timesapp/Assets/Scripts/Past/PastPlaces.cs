using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Trecutul are și alte locuri decât Piața Victoriei: clădirea Electro a Politehnicii (UptElectro, 1976) și
    /// MECIPT-1 așezat într-o sală (Mecipt1961). Aici stă ce trebuie să știe restul Trecutului despre ele: dacă se văd
    /// (atunci filtrul de epocă, trecerea în timp și ghidul merg și acolo), ce an e și cum arată filmul de atunci.
    /// </summary>
    public static class PastPlaces
    {
        /// <summary>Clădirea Electro din 1976 se vede acum.</summary>
        public static bool UptActive;
        /// <summary>Ești lângă clădirea Electro, în Trecut (nu mai arăta mesajul „Opera se vede în Piața Victoriei”).</summary>
        public static bool NearUpt;
        /// <summary>MECIPT-1 e așezat în sală.</summary>
        public static bool MeciptActive;

        public static bool Any => UptActive || MeciptActive;

        /// <summary>Anul locului: 1961 la MECIPT-1, 1976 la clădirea Electro.</summary>
        public static int Year => MeciptActive ? 1961 : 1976;

        // Aspectul imaginii: 1976 = film color decolorat, cald; 1961 = aproape alb-negru, rece.
        public static Color Filter => MeciptActive ? new Color(0.95f, 0.97f, 1.0f) : new Color(1.0f, 0.93f, 0.81f);
        public static float Saturation => MeciptActive ? -80f : -24f;
        public static float Contrast => MeciptActive ? 14f : 6f;
        public static float Grain => MeciptActive ? 0.42f : 0.28f;
    }
}
