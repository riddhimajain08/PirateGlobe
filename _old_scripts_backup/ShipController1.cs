using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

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

    static bool Held(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null) return false;
        switch (key)
        {
            case KeyCode.W: return Keyboard.current.wKey.isPressed;
            case KeyCode.S: return Keyboard.current.sKey.isPressed;
            case KeyCode.A: return Keyboard.current.aKey.isPressed;
            case KeyCode.D: return Keyboard.current.dKey.isPressed;
            case KeyCode.UpArrow: return Keyboard.current.upArrowKey.isPressed;
            case KeyCode.DownArrow: return Keyboard.current.downArrowKey.isPressed;
            case KeyCode.LeftArrow: return Keyboard.current.leftArrowKey.isPressed;
            case KeyCode.RightArrow: return Keyboard.current.rightArrowKey.isPressed;
            default: return false;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(key);
#else
        return false;
#endif
    }

    static bool Pressed(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null) return false;
        switch (key)
        {
            case KeyCode.E: return Keyboard.current.eKey.wasPressedThisFrame;
            case KeyCode.Space: return Keyboard.current.spaceKey.wasPressedThisFrame;
            case KeyCode.C: return Keyboard.current.cKey.wasPressedThisFrame;
            case KeyCode.V: return Keyboard.current.vKey.wasPressedThisFrame;
            default: return false;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(key);
#else
        return false;
#endif
    }

    void Update()
    {
        if (World == null || (PirateGlobeGameManager.Instance != null &&
            PirateGlobeGameManager.Instance.Mode != PirateGlobeGameManager.GameMode.Sea))
            return;

        float dt = Time.deltaTime;
        float turn = (Held(KeyCode.A) || Held(KeyCode.LeftArrow) ? 1f : 0f)
                   - (Held(KeyCode.D) || Held(KeyCode.RightArrow) ? 1f : 0f);
        float forward = (Held(KeyCode.W) || Held(KeyCode.UpArrow) ? 1f : 0f)
                      - (Held(KeyCode.S) || Held(KeyCode.DownArrow) ? 1f : 0f);

        if (forward > 0) Speed = Mathf.Min(MaximumSpeed, Speed + ForwardAcceleration * dt);
        else if (forward < 0) Speed = Mathf.Max(-ReverseSpeed, Speed - ReverseAcceleration * dt);
        else Speed = Mathf.MoveTowards(Speed, 0f, Mathf.Abs(Speed) * Drag * dt);

        // Keep the heading tangent to the sphere, then derive the travel axis from it.
        Heading = Vector3.ProjectOnPlane(Heading, SurfaceDirection).normalized;
        if (Heading.sqrMagnitude < 0.001f)
            Heading = Vector3.Cross(Vector3.right, SurfaceDirection).normalized;

        float steeringFactor = 0.25f + 0.75f * Mathf.Clamp01(Mathf.Abs(Speed) / 16f);
        Heading = Quaternion.AngleAxis(turn * TurnRate * steeringFactor * dt * Mathf.Rad2Deg,
            SurfaceDirection) * Heading;
        Heading = Vector3.ProjectOnPlane(Heading, SurfaceDirection).normalized;

        Vector3 axis = Vector3.Cross(SurfaceDirection, Heading).normalized;
        float travelAngle = Speed * dt / Mathf.Max(1f, World.Radius) * Mathf.Rad2Deg;
        Quaternion travel = Quaternion.AngleAxis(travelAngle, axis);
        SurfaceDirection = (travel * SurfaceDirection).normalized;
        Heading = Vector3.ProjectOnPlane(travel * Heading, SurfaceDirection).normalized;

        IslandSite collision = World.FindNearest(SurfaceDirection, 11f);
        if (collision != null)
        {
            Vector3 tangent = Vector3.ProjectOnPlane(SurfaceDirection, collision.SurfaceNormal).normalized;
            SurfaceDirection = (collision.SurfaceNormal + tangent * (11f / World.Radius)).normalized;
            Heading = Vector3.ProjectOnPlane(Heading, SurfaceDirection).normalized;
            Speed *= 0.6f;
        }

        transform.position = SurfaceDirection * (World.Radius + 1.2f);
        transform.rotation = Quaternion.LookRotation(Heading, SurfaceDirection);
        NearbyIsland = World.FindNearest(SurfaceDirection, 18f);

        if (Pressed(KeyCode.E) && NearbyIsland != null && PirateGlobeGameManager.Instance != null)
            PirateGlobeGameManager.Instance.EnterIsland(NearbyIsland);
        if (Pressed(KeyCode.Space)) GetComponent<ShipCombat>()?.Fire();
        if (Pressed(KeyCode.C) || Pressed(KeyCode.V))
            GetComponent<ShipCameraController>()?.NextCamera();
    }

    public void ResetAtStart()
    {
        Speed = 0;
        SurfaceDirection = Vector3.forward;
        Heading = Vector3.up;
        transform.position = SurfaceDirection * ((World != null ? World.Radius : 60f) + 1.2f);
        transform.rotation = Quaternion.LookRotation(Heading, SurfaceDirection);
    }
}
