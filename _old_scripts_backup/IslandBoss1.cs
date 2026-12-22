using UnityEngine;

public class IslandBoss : MonoBehaviour
{
    public int MaximumHealth = 6;
    public int ContactDamage = 1;
    public float MoveSpeed = 3.2f;
    public float AttackDistance = 3f;
    public float AttackCooldown = 1.3f;
    int health;
    float cooldown;
    bool defeated;
    Transform target;

    public void Setup(bool alreadyCaptured)
    {
        defeated = alreadyCaptured;
        health = MaximumHealth;
        gameObject.SetActive(!alreadyCaptured);
        transform.position = new Vector3(0, 0, -12);
    }

    void Update()
    {
        if (defeated || target == null) return;
        cooldown -= Time.deltaTime;
        Vector3 delta = target.position - transform.position;
        delta.y = 0;
        float distance = delta.magnitude;
        if (distance > 2.2f)
        {
            transform.position += delta.normalized * MoveSpeed * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(delta.normalized);
        }
        if (distance < AttackDistance && cooldown <= 0)
        {
            cooldown = AttackCooldown;
            // Optional player health component can be added here.
        }
    }

    public void PlayerAttack(Transform player)
    {
        if (defeated || !gameObject.activeInHierarchy || player == null) return;
        target = player;
        if (Vector3.Distance(player.position, transform.position) > 5f) return;
        health--;
        Vector3 push = (transform.position - player.position).normalized;
        transform.position += push * 1.5f;
        if (health <= 0)
        {
            defeated = true;
            gameObject.SetActive(false);
            var explorer = FindObjectOfType<IslandExplorer>();
            if (explorer != null && explorer.CurrentIsland != null)
                PirateGlobeGameManager.Instance.CaptureIsland(explorer.CurrentIsland.IslandId);
        }
    }

    public void SetTarget(Transform player) => target = player;
}
