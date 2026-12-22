using UnityEngine;

public class ShipCombat : MonoBehaviour
{
    public Camera AimCamera;
    public Transform CannonMuzzle;
    public GameObject CannonballPrefab;
    public float CannonballSpeed = 55f;
    public float FireCooldown = .5f;
    public int MaximumAmmo = 6;
    public float ReloadSeconds = 1.8f;
    int ammo = 6;
    float cooldown, reloadTimer;

    void Update()
    {
        cooldown -= Time.deltaTime;
        if (ammo < MaximumAmmo)
        {
            reloadTimer += Time.deltaTime;
            if (reloadTimer >= ReloadSeconds) { ammo++; reloadTimer = 0; }
        }
        else reloadTimer = 0;
    }

    public void Fire()
    {
        if (cooldown > 0 || ammo <= 0 || PirateGlobeGameManager.Instance?.Mode != PirateGlobeGameManager.GameMode.Sea)
            return;
        cooldown = FireCooldown;
        ammo--;
        if (AimCamera == null) AimCamera = Camera.main;
        if (CannonMuzzle == null) CannonMuzzle = transform;
        Ray ray = AimCamera != null ? AimCamera.ScreenPointToRay(Input.mousePosition)
                                    : new Ray(CannonMuzzle.position, transform.forward);
        Vector3 direction = ray.direction;
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f))
        {
            direction = (hit.point - CannonMuzzle.position).normalized;
            var target = hit.collider.GetComponentInParent<DamageableShip>();
            if (target != null) target.TakeDamage(1);
        }
        GameObject ball;
        if (CannonballPrefab != null) ball = Instantiate(CannonballPrefab, CannonMuzzle.position, Quaternion.LookRotation(direction));
        else ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.transform.position = CannonMuzzle.position;
        ball.transform.localScale = Vector3.one * .45f;
        var rb = ball.GetComponent<Rigidbody>();
        if (rb == null) rb = ball.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = direction * CannonballSpeed;
        Destroy(ball, 5f);
    }

    public int Ammo => ammo;
}
