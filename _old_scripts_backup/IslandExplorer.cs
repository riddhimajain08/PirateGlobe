using UnityEngine;

/// <summary>
/// Simple third-person island movement and local boss encounter.
/// WASD/arrows move, E returns to the ship, F attacks.
/// </summary>
public class IslandExplorer : MonoBehaviour
{
    public Transform Player;
    public Transform CameraTransform;
    public IslandBoss Boss;
    public float MoveSpeed = 7f;
    public float TurnSpeed = 180f;
    public float IslandBoundary = 38f;
    public float DockZ = 40f;
    public float DockDistance = 7f;
    float yaw;
    public IslandSite CurrentIsland { get; private set; }

    public void BeginIsland(IslandSite site)
    {
        CurrentIsland = site;
        if (Boss != null && Player != null) Boss.SetTarget(Player);
        gameObject.SetActive(true);
        if (Player != null) Player.position = new Vector3(0, 0, 34);
        yaw = Mathf.PI;
        if (Boss != null) Boss.Setup(PirateGlobeGameManager.Instance.IsCaptured(site.IslandId));
    }

    public void EndIsland()
    {
        gameObject.SetActive(false);
    }

    void Update()
    {
        if (Player == null || PirateGlobeGameManager.Instance?.Mode != PirateGlobeGameManager.GameMode.Island) return;
        float turn = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0)
                   - (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0);
        float forward = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0)
                      - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
        yaw += turn * TurnSpeed * Mathf.Deg2Rad * Time.deltaTime;
        Vector3 movement = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * (forward * MoveSpeed * Time.deltaTime);
        Player.position += movement;
        Player.position = new Vector3(Player.position.x, 0, Player.position.z);
        Vector2 flat = new Vector2(Player.position.x, Player.position.z);
        if (flat.magnitude > IslandBoundary && Mathf.Abs(Player.position.z - DockZ) > 5f)
        {
            flat = flat.normalized * IslandBoundary;
            Player.position = new Vector3(flat.x, 0, flat.y);
        }
        Player.rotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);

        if (Input.GetKeyDown(KeyCode.F) && Boss != null) Boss.PlayerAttack(Player);
        bool atDock = Vector3.Distance(Player.position, new Vector3(0, 0, DockZ)) < DockDistance;
        if (atDock && Input.GetKeyDown(KeyCode.E)) PirateGlobeGameManager.Instance.LeaveIsland();

        if (CameraTransform != null)
        {
            Vector3 forwardDir = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            CameraTransform.position = Player.position - forwardDir * 10f + Vector3.up * 6f;
            CameraTransform.LookAt(Player.position + Vector3.up * 1.5f);
        }
    }
}
