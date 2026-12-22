using System.Collections.Generic;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>What the player is doing right now.</summary>
    public enum GameMode { Sea, Board, Land }

    /// <summary>
    /// The player's progress and standing: gold, infamy, wanted stars, captured islands,
    /// ammo, weapons and items. One per game (PirateState.I). Mirrors the prototype's globals.
    /// </summary>
    public class PirateState : MonoBehaviour
    {
        public static PirateState I { get; private set; }

        public GameMode Mode = GameMode.Sea;
        /// <summary>True while a fade/transition is running (input is ignored).</summary>
        public bool Busy;

        public int Money = 120;
        /// <summary>0..10. Rises when you capture islands, fades slowly. Makes marines ask for bribes.</summary>
        public float Infamy;
        /// <summary>0..5 stars. Pursuit fleets get bigger with each star.</summary>
        public int Wanted;
        /// <summary>Seconds without any marine seeing you (wanted clears at 30).</summary>
        public float CalmTime;
        public int MapsOwned;
        public readonly HashSet<int> Captured = new HashSet<int>();
        public readonly HashSet<int> Looted = new HashSet<int>();

        public const int MaxAmmo = 6;
        public int Ammo = MaxAmmo;

        // --- on foot
        public const int MaxHp = 10;
        public float Hp = MaxHp;
        public readonly HashSet<int> Owned = new HashSet<int> { 0 };
        public int CurWeapon;
        public int PistolAmmo;
        public int Bandages, Rums, LordKeys, MapFrags, Crew;

        void Awake() => I = this;

        public void AddWanted(int stars = 1)
        {
            Wanted = Mathf.Min(5, Wanted + stars);
            CalmTime = 0;
        }

        /// <summary>Back to a fresh voyage (new game).</summary>
        public void ResetAll()
        {
            Mode = GameMode.Sea;
            Busy = false;
            Money = 120;
            Infamy = 0;
            Wanted = 0;
            CalmTime = 0;
            MapsOwned = 0;
            Captured.Clear();
            Looted.Clear();
            Ammo = MaxAmmo;
            Hp = MaxHp;
            Owned.Clear();
            Owned.Add(0);
            CurWeapon = 0;
            PistolAmmo = 0;
            Bandages = Rums = LordKeys = MapFrags = Crew = 0;
        }
    }
}
