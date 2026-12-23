using UnityEngine;

namespace ThreeTimes.Platform
{
    /// <summary>
    /// Înălțimea reală a tastaturii, întrebată direct la Android (CredentialsBridge.keyboardFraction): Unity nu o
    /// spune când scriem direct în câmp (TouchScreenKeyboard.area = 0 pe Samsung).
    /// Fraction: 0 = închisă, 0,42 = 42% din ecran; -1 = nu se știe (Editor, sau Android n-a răspuns).
    /// Legătura cu Android se face o dată și se refolosește (fără „gunoi” la fiecare întrebare). Se întreabă de 10 ori
    /// pe secundă în primele 2 s după ce atingi un câmp (Burst), apoi de 4 ori pe secundă.
    /// </summary>
    public static class AndroidKeyboard
    {
        static float cached = -1f;
        static float cachedAt = -10f;
        static float fastUntil;
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject activity;
        static AndroidJavaClass bridge;
#endif

        /// <summary>Atingi un câmp: tastatura apare și se așază, deci câteva clipe întrebăm mai des.</summary>
        public static void Burst() => fastUntil = Time.unscaledTime + 2f;

        public static float Fraction
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                float now = Time.unscaledTime;
                float interval = now < fastUntil ? 0.1f : 0.25f;
                if (now - cachedAt < interval) return cached;
                cachedAt = now;
                try
                {
                    if (activity == null)
                    {
                        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                        activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    }
                    if (bridge == null) bridge = new AndroidJavaClass("com.threetimes.credentials.CredentialsBridge");
                    cached = bridge.CallStatic<float>("keyboardFraction", activity);
                }
                catch (System.Exception)
                {
                    // Legătura s-a stricat (de ex. activitatea a fost refăcută): o refacem la următoarea întrebare.
                    activity?.Dispose();
                    activity = null;
                    bridge?.Dispose();
                    bridge = null;
                    cached = -1f;
                }
                return cached;
#else
                return -1f;
#endif
            }
        }
    }
}
