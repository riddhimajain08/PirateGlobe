using UnityEngine;

namespace PirateGlobe
{
    /// <summary>A weapon you can own (from the prototype's WP table).</summary>
    public class WeaponDef
    {
        public string name;
        public int cost;
        public float dmg, speed, reach, knock;
        public bool ranged, hook, locked;
        public int color;
        public string desc;
    }

    /// <summary>The six weapons. Cutlass is owned from the start; the hook comes from Hywel's chest.</summary>
    public static class Weapons
    {
        public const int Cutlass = 0, Rapier = 1, Axe = 2, Ember = 3, Pistol = 4, Hook = 5;

        public static readonly WeaponDef[] All =
        {
            new WeaponDef { name = "Cutlass", cost = 0, dmg = 1f, speed = .42f, reach = 2.7f, knock = .6f, color = 0xdadde2, desc = "balanced" },
            new WeaponDef { name = "Rapier", cost = 90, dmg = 1f, speed = .32f, reach = 3.1f, knock = .5f, color = 0xe8f2ff, desc = "fast, long reach" },
            new WeaponDef { name = "Boarding Axe", cost = 160, dmg = 1.5f, speed = .6f, reach = 2.5f, knock = 1.2f, color = 0x8e949c, desc = "slow, hits hard" },
            new WeaponDef { name = "Ember Saber", cost = 320, dmg = 1.5f, speed = .45f, reach = 2.9f, knock = .8f, color = 0xff7a2a, desc = "heavy hits, glowing blade" },
            new WeaponDef { name = "Flintlock Pistol", cost = 220, dmg = 2f, speed = .8f, reach = 18f, ranged = true, color = 0x444444, desc = "ranged, auto-aims ahead, 6 shots per load" },
            new WeaponDef { name = "Hywel's Hook", cost = 0, dmg = 1.5f, speed = .7f, reach = 2.9f, knock = 7f, hook = true, locked = true, color = 0xb8bcc4, desc = "slow, heavy, huge knockback" },
        };

        public static WeaponDef Current => All[Mathf.Clamp(PirateState.I != null ? PirateState.I.CurWeapon : 0, 0, All.Length - 1)];

        /// <summary>The 3D model for a weapon from the asset set (null = no model).</summary>
        public static GameObject Prefab(int i, PGAssets a)
        {
            if (a == null) return null;
            if (a.weaponPrefabs != null && i < a.weaponPrefabs.Length && a.weaponPrefabs[i] != null) return a.weaponPrefabs[i];
            return a.cutlass;
        }
    }
}
