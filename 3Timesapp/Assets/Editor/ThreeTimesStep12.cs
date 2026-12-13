#if UNITY_EDITOR
using System.Linq;
using ThreeTimes.Past;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ThreeTimes.EditorTools
{
    /// <summary>
    /// Trecutul, construcția cărămidă cu cărămidă: trece materialele clădirilor din Trecut (fațada Operei, palatele,
    /// Catedrala: Opera1900_*, PalaceAwning, PalaceSign, CathedralTiles, Flag) pe shaderul ThreeTimes/PastLit, care le
    /// ridică din colț, cărămidă cu cărămidă, cu mortar auriu. Culorile, texturile și luciul rămân.
    /// Pune și vechimea zidurilor (pete, dâre) și reflexia cerului în geamuri. Se poate rula din nou oricând.
    /// Meniu: Tools → 3Times → 12. Trecutul: clădirile se construiesc (cărămidă cu cărămidă)
    /// </summary>
    public static class ThreeTimesStep12
    {
        static readonly string[] Materials =
        {
            "Opera1900_Piatra", "Opera1900_Ancadramente", "Opera1900_Bosaje", "Opera1900_Ferestre",
            "Opera1900_Acoperis", "Opera1900_Sculptura", "Opera1900_Umbra",
            "PalaceAwning", "PalaceSign", "CathedralTiles", "Flag",
        };

        [MenuItem("Tools/3Times/12. Trecutul: clădirile se construiesc (cărămidă cu cărămidă)", priority = 12)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("3Times", "Oprește Play înainte.", "OK");
                return;
            }
            var shader = Shader.Find("ThreeTimes/PastLit");
            if (shader == null)
            {
                EditorUtility.DisplayDialog("3Times", "Nu găsesc shaderul ThreeTimes/PastLit (Assets/Shaders).", "OK");
                return;
            }

            int done = 0;
            var missing = new System.Collections.Generic.List<string>();
            foreach (var name in Materials)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Past/{name}.mat");
                if (material == null) { missing.Add(name); continue; }
                // Proprietățile cu același nume (_BaseColor, _BaseMap cu repetarea ei, _Smoothness) rămân.
                var color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
                var map = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
                var scale = material.HasProperty("_BaseMap") ? material.GetTextureScale("_BaseMap") : Vector2.one;
                float smooth = material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") : 0.1f;
                material.shader = shader;
                material.SetColor("_BaseColor", color);
                if (map != null) { material.SetTexture("_BaseMap", map); material.SetTextureScale("_BaseMap", scale); }
                material.SetFloat("_Smoothness", name == "CathedralTiles" ? smooth : Mathf.Min(smooth, 0.25f));
                material.SetFloat("_Reveal", 1f);
                // Vechimea: zidurile o au toată; firmele, copertinele, steagurile și țigla mai puțin.
                material.SetFloat("_Weather", name == "PalaceSign" ? 0.3f : name == "PalaceAwning" ? 0.5f :
                    name == "Flag" ? 0.2f : name == "CathedralTiles" ? 0.4f : name == "Opera1900_Ferestre" ? 0.3f : 1f);
                // Geamurile reflectă cerul.
                material.SetFloat("_Reflect", name == "Opera1900_Ferestre" ? 0.7f : 0f);
                material.SetFloat("_Cull", name == "Flag" || name == "PalaceAwning" ? 0f : 2f);
                // Ordinea din shader (după cerul pictat); materialele URP Lit aveau ordinea 2000 salvată.
                material.renderQueue = -1;
                EditorUtility.SetDirty(material);
                done++;
            }
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Past/SkyMask.mat");
            if (sky != null) { sky.renderQueue = -1; EditorUtility.SetDirty(sky); }
            AssetDatabase.SaveAssets();

            Debug.Log($"[3Times Setup] Trecutul: {done} materiale pe ThreeTimes/PastLit (construcție din colț, vechime).");
            EditorUtility.DisplayDialog("3Times: construcția",
                $"Gata: {done} materiale trecute pe ThreeTimes/PastLit." +
                (missing.Count > 0 ? $"\nLipsesc: {string.Join(", ", missing)} (rulează pașii 5, 9 și 10)." : "") +
                "\n\nPe telefon, Opera din 1900 se construiește cărămidă cu cărămidă din colțul din stânga jos, " +
                "peste Opera de azi; palatele și Catedrala la fel. Zidurile au vechime, geamurile reflectă cerul.", "OK");
        }
    }
}
#endif
