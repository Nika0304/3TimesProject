using System.Collections.Generic;
using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Construcția clădirilor din Trecut: pune _Reveal (0..1), colțul de unde începe și distanța pe toate materialele de
    /// sub un obiect, prin blocuri de proprietăți (păstrează culorile puse deja, de exemplu la palate). ThreeTimes/PastLit
    /// ridică clădirea cărămidă cu cărămidă din colț; SkyMask și pavajul apar treptat; celelalte ignoră valorile.
    /// </summary>
    public static class PastReveal
    {
        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        static readonly List<Renderer> Renderers = new List<Renderer>();
        static readonly int RevealId = Shader.PropertyToID("_Reveal");
        static readonly int OriginId = Shader.PropertyToID("_RevealOrigin");
        static readonly int SpanId = Shader.PropertyToID("_RevealSpan");

        /// <summary>Doar valoarea (de exemplu pentru „cerul pictat”).</summary>
        public static void Apply(GameObject root, float reveal) => Apply(root, reveal, Vector3.zero, 0f);

        /// <param name="origin">Colțul de unde începe construcția, în coordonatele obiectului (m).</param>
        /// <param name="span">Cât de departe de colț ajunge (m); 0 = nu le schimba.</param>
        public static void Apply(GameObject root, float reveal, Vector3 origin, float span)
        {
            if (root == null) return;
            root.GetComponentsInChildren(true, Renderers);
            foreach (var r in Renderers)
            {
                int count = r.sharedMaterials.Length;
                for (int i = 0; i < count; i++)
                {
                    r.GetPropertyBlock(Block, i);
                    Block.SetFloat(RevealId, reveal);
                    if (span > 0f)
                    {
                        Block.SetVector(OriginId, origin);
                        Block.SetFloat(SpanId, span);
                    }
                    r.SetPropertyBlock(Block, i);
                }
            }
            Renderers.Clear();
        }

        /// <summary>O valoare oarecare pe toate materialele de sub un obiect (prin blocuri de proprietăți).</summary>
        public static void SetFloat(GameObject root, string property, float value)
        {
            if (root == null) return;
            int id = Shader.PropertyToID(property);
            root.GetComponentsInChildren(true, Renderers);
            foreach (var r in Renderers)
            {
                int count = r.sharedMaterials.Length;
                for (int i = 0; i < count; i++)
                {
                    r.GetPropertyBlock(Block, i);
                    Block.SetFloat(id, value);
                    r.SetPropertyBlock(Block, i);
                }
            }
            Renderers.Clear();
        }

        /// <summary>Curba developării: pornește încet (granulație rară), apoi se umple.</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
