using UnityEngine;

namespace PirateGlobe
{
    /// <summary>Shared constants and small math helpers for the globe world.</summary>
    public static class PG
    {
        /// <summary>Planet radius. Bigger = flatter horizon.</summary>
        public const float R = 600f;
        /// <summary>Number of islands.</summary>
        public const int N = 30;
        /// <summary>Scales sailing speed.</summary>
        public const float SPD = 1.6f;

        /// <summary>Distance along the planet surface between two unit vectors.</summary>
        public static float SurfaceDist(Vector3 a, Vector3 b) =>
            Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f)) * R;

        /// <summary>Removes the part of v that points along n, then normalizes.</summary>
        public static Vector3 Tangent(Vector3 v, Vector3 n) => (v - n * Vector3.Dot(v, n)).normalized;

        public static Vector3 Rotate(Vector3 v, Vector3 axis, float radians) =>
            Quaternion.AngleAxis(radians * Mathf.Rad2Deg, axis) * v;

        /// <summary>Converts a 0xRRGGBB value (as used in the prototype) to a Color.</summary>
        public static Color Hex(int hex) =>
            new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);
    }

    /// <summary>
    /// Same generator as the prototype (Park-Miller, seed 11), so islands, climates
    /// and icebergs land in the same places.
    /// </summary>
    public class SeededRandom
    {
        long seed;
        public SeededRandom(long seed) { this.seed = seed; }

        public double Next()
        {
            seed = (seed * 16807L) % 2147483647L;
            return (seed - 1) / 2147483646.0;
        }

        public float NextF() => (float)Next();
    }
}
