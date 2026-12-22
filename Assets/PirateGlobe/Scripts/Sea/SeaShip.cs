using UnityEngine;

namespace PirateGlobe
{
    public enum ShipKind { Marine, Merchant, Pirate, Fleet }
    public enum ShipMode { Patrol, Chase, Parley, Hunt }

    /// <summary>
    /// An AI ship on the globe (marine, merchant, pirate, or one of your captured ships).
    /// q = position (unit vector), g = heading, aq = home point it patrols around.
    /// </summary>
    public class SeaShip
    {
        public ShipKind kind;
        public ShipMode mode = ShipMode.Patrol;
        public Vector3 q, g, aq;
        public int hp, mhp;
        /// <summary>Damage each cannonball does to your hull.</summary>
        public int fp = 1;
        /// <summary>Size class scale (sloop 1 ... man-o'-war 1.8).</summary>
        public float sc = 1;
        public float cd = 2, d = 99, ph, tw, tt, lost, ign;
        /// <summary>Patrol radius around aq.</summary>
        public float pr = 55;
        /// <summary>Merchant cruising speed (speeds up when shot at).</summary>
        public float sp = 8;
        /// <summary>Part of a pursuit fleet sent after you for your wanted level.</summary>
        public bool pursuit;
        public Transform m;

        /// <summary>Steer by turn (rad/s), move forward at sp, keep off land, update the model (like sail()).</summary>
        public void Sail(GlobeWorld world, float turn, float speed, float dt, float t)
        {
            g = PG.Rotate(g, q, turn * dt);
            var ax = Vector3.Cross(q, g).normalized;
            float a = speed * dt / PG.R;
            q = PG.Rotate(q, ax, a);
            g = PG.Rotate(g, ax, a);
            world.PushOut(ref q);
            q.Normalize();
            g = PG.Tangent(g, q);
            if (m != null)
            {
                m.rotation = Quaternion.LookRotation(g, q);
                m.position = q * (PG.R + .2f + Mathf.Sin(t * 2 + ph) * .1f);
            }
        }

        /// <summary>Signed angle (radians) from this ship's heading to the point u.</summary>
        public float AngleTo(Vector3 u)
        {
            var to = PG.Tangent(u, q);
            return Mathf.Atan2(Vector3.Dot(q, Vector3.Cross(g, to)), Vector3.Dot(g, to));
        }

        /// <summary>Random gentle turning, re-picked every 2-5 seconds.</summary>
        public float Wander(float dt)
        {
            tw -= dt;
            if (tw <= 0)
            {
                tw = 2 + Random.value * 3;
                tt = (Random.value - .5f) * .7f;
            }
            return tt;
        }

        /// <summary>Point above the ship for health bars and hit flashes.</summary>
        public Vector3 Top(float height) => m.position + q * height;
    }
}
