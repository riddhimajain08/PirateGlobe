using UnityEngine;

/// <summary>
/// Spherical-surface sailing controller. W/S accelerate, A/D steer.
/// The ship's local forward axis is its sailing direction.
/// </summary>
public class ShipController : MonoBehaviour
{
    public GlobeWorld World;
    public Transform ShipVisual;
    public Transform CameraTarget;
    public float ForwardAcceleration = 14f;
    public float ReverseAcceleration = 18f;
    public float MaximumSpeed = 44.8f;
    public float ReverseSpeed = 9.6f;
    public float TurnRate = 0.9f;
    public float Drag = .8f;

    public Vector3 SurfaceDirection { get; private set; } = Vector3.forward;
    public Vector3 Heading { get; private set; } = Vector3.up;
    public float Speed { get; private set; }
    public IslandSite NearbyIsland { get; private set; }

    void Start()
    {
        if (World == null) World = FindObjectOfType<GlobeWorld>();
        if (World != null)
        {
            SurfaceDirection = new Vector3(0, 0, 1);
            transform.position = SurfaceDirection * (World.Radius + .2f);
            Heading = Vector3.up;
        }
    }

    void Update()
    {
        if (World == null || PirateGlobeGameManager.Instance?.Mode != PirateGlobeGameManager.GameMode.Sea)
            return;

        float dt = Time.deltaTime;
        float turn = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0)
                   - (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0);
        float forward = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0)
                      - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);

        if (forward > 0) Speed = Mathf.Min(MaximumSpeed, Speed + ForwardAcceleration * dt);
        else if (forward < 0) Speed = Mathf.Max(-ReverseSpeed, Speed - ReverseAcceleration * dt);
        else Speed = Mathf.MoveTowards(Speed, 0, Mathf.Abs(Speed) * Drag * dt);

        Vector3 axis = Vector3.Cross(SurfaceDirection, Heading).normalized;
        float steeringFactor = .25f + .75f * Mathf.Clamp01(Mathf.Abs(Speed) / 16f);
        Heading = Quaternion.AngleAxis(turn * TurnRate * steeringFactor * dt * Mathf.Rad2Deg, SurfaceDirection) * Heading;

        float travelAngle = Speed * dt / World.Radius * Mathf.Rad2Deg;
        Quaternion travel = Quaternion.AngleAxis(travelAngle, axis);
        SurfaceDirection = (travel * SurfaceDirection).normalized;
        Heading = Vector3.ProjectOnPlane(travel * Heading, SurfaceDirection).normalized;

        IslandSite collision = World.FindNearest(SurfaceDirection, 11f);
        if (collision != null)
        {
            Vector3 tangent = Vector3.ProjectOnPlane(SurfaceDirection, collision.SurfaceNormal).normalized;
            SurfaceDirection = (collision.SurfaceNormal + tangent * (11f / World.Radius)).normalized;
            Speed *= .6f;
        }

        transform.position = SurfaceDirection * (World.Radius + .2f);
        transform.rotation = Quaternion.LookRotation(Heading, SurfaceDirection);
        NearbyIsland = World.FindNearest(SurfaceDirection, 18f);

        if (Input.GetKeyDown(KeyCode.E) && NearbyIsland != null)
            PirateGlobeGameManager.Instance.EnterIsland(NearbyIsland);
        if (Input.GetKeyDown(KeyCode.Space)) GetComponent<ShipCombat>()?.Fire();
        if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.V))
            GetComponent<ShipCameraController>()?.NextCamera();
    }

    public void ResetAtStart()
    {
        Speed = 0;
        SurfaceDirection = Vector3.forward;
        Heading = Vector3.up;
        transform.position = SurfaceDirection * ((World != null ? World.Radius : 60f) + .2f);
        transform.rotation = Quaternion.LookRotation(Heading, SurfaceDirection);
    }
}
