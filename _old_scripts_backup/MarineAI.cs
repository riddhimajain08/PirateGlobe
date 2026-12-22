using System.Collections.Generic;
using UnityEngine;

public class MarineAI : MonoBehaviour
{
    static readonly List<MarineAI> Active = new List<MarineAI>();
    public Transform PlayerShip;
    public float PatrolSpeed = 8f;
    public float ChaseSpeed = 18f;
    public float ViewRadius = 50f;
    public float FireRange = 50f;
    public float TurnSpeed = 70f;
    public float FireInterval = 2.4f;
    public int CannonDamage = 1;
    public bool IsPursuitFleet;
    float fireTimer;
    bool chasing;

    void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Start()
    {
        if (PlayerShip == null)
        {
            var ship = FindObjectOfType<ShipController>();
            if (ship != null) PlayerShip = ship.transform;
        }
    }

    void Update()
    {
        if (PlayerShip == null || PirateGlobeGameManager.Instance?.Mode != PirateGlobeGameManager.GameMode.Sea) return;
        float distance = Vector3.Distance(transform.position, PlayerShip.position);
        int wanted = PirateGlobeGameManager.Instance.Wanted;
        float detection = ViewRadius + wanted * 25f;
        if (distance < detection && wanted > 0)
        {
            chasing = true;
            PirateGlobeGameManager.Instance.MarineSawCrime();
        }
        if (chasing && distance > detection * 1.7f) chasing = false;

        Vector3 target = chasing ? PlayerShip.position : transform.position + transform.forward * 20f;
        Vector3 direction = target - transform.position;
        if (direction.sqrMagnitude > .1f)
        {
            Quaternion look = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, TurnSpeed * Time.deltaTime);
        }
        transform.position += transform.forward * (chasing ? ChaseSpeed : PatrolSpeed) * Time.deltaTime;

        fireTimer -= Time.deltaTime;
        if (chasing && distance < FireRange && fireTimer <= 0)
        {
            fireTimer = FireInterval;
            var game = PirateGlobeGameManager.Instance;
            if (game != null) game.DamageHull(CannonDamage);
        }
    }

    public void OnAttacked()
    {
        chasing = true;
        if (PirateGlobeGameManager.Instance != null) PirateGlobeGameManager.Instance.AddWanted();
    }

    public static bool AnyMarineNearby(Vector3 position, float radius)
    {
        foreach (var marine in Active)
            if (marine != null && Vector3.Distance(marine.transform.position, position) <= radius) return true;
        return false;
    }

    public static void DisengageAll()
    {
        foreach (var marine in Active) if (marine != null) marine.chasing = false;
    }
}
