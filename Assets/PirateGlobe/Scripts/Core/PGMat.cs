using System.Collections.Generic;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Creates and caches materials. Base materials live in Assets/Resources/PG so their
    /// shaders are included in builds (menu: Pirate Globe > Setup Everything).
    /// </summary>
    public static class PGMat
    {
        static readonly Dictionary<string, Material> bases = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> colored = new Dictionary<string, Material>();

        public const string FlatLitShader = "PirateGlobe/FlatLit";
        public const string FlatUnlitShader = "PirateGlobe/FlatUnlit";
        public const string OceanShader = "PirateGlobe/GlobeOcean";
        public const string SkyShader = "PirateGlobe/SkyDome";
        public const string BillboardShader = "PirateGlobe/Billboard";
        public const string ParticleShader = "PirateGlobe/SoftParticle";
        public const string TextShader = "PirateGlobe/Text3D";

        /// <summary>Base material names and their shaders (the setup tool creates these).</summary>
        public static readonly (string name, string shader)[] All =
        {
            ("FlatLit", FlatLitShader), ("FlatUnlit", FlatUnlitShader), ("Ocean", OceanShader),
            ("Sky", SkyShader), ("Billboard", BillboardShader), ("SoftParticle", ParticleShader), ("Text3D", TextShader),
            ("IslandGround", IslandGround.Shader)
        };

        static Material Base(string name, string shader)
        {
            if (bases.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("PG/" + name);
            if (m == null)
            {
                var s = Shader.Find(shader);
                if (s == null)
                {
                    Debug.LogError($"[PirateGlobe] Shader '{shader}' not found.");
                    s = Shader.Find("Hidden/InternalErrorShader");
                }
                m = new Material(s) { name = name };
            }
            bases[name] = m;
            return m;
        }

        /// <summary>A fresh material instance built on one of the base materials.</summary>
        public static Material Make(string name, string shader) => new Material(Base(name, shader));

        public static Material Lit(Color c) => Colored("FlatLit", FlatLitShader, c);
        public static Material Unlit(Color c) => Colored("FlatUnlit", FlatUnlitShader, c);

        static Material Colored(string name, string shader, Color c)
        {
            string key = name + ColorUtility.ToHtmlStringRGBA(c);
            if (colored.TryGetValue(key, out var m) && m != null) return m;
            m = Make(name, shader);
            m.SetColor("_BaseColor", c);
            colored[key] = m;
            return m;
        }

        public static Material Billboard(Texture tex, Color c)
        {
            var m = Make("Billboard", BillboardShader);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", c);
            return m;
        }

        public static Material Particle(Texture tex, Color c)
        {
            var m = Make("SoftParticle", ParticleShader);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", c);
            return m;
        }
    }
}
