using UnityEngine;

public class DamageableShip : MonoBehaviour
{
    public int HitPoints = 3;
    public bool IsMerchant;
    public MarineAI Marine;

    public void TakeDamage(int damage)
    {
        HitPoints -= damage;
        if (Marine != null) Marine.OnAttacked();
        if (HitPoints <= 0)
        {
            if (IsMerchant)
            {
                PirateGlobeGameManager.Instance.Gold += Random.Range(60, 140);
                if (MarineAI.AnyMarineNearby(transform.position, 120f))
                    PirateGlobeGameManager.Instance.AddWanted();
            }
            else if (Marine != null) PirateGlobeGameManager.Instance.AddWanted();
            Destroy(gameObject);
        }
    }
}
