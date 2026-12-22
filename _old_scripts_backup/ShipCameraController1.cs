using UnityEngine;

public class ShipCameraController : MonoBehaviour
{
    public Transform Target;
    public Camera Camera;
    public float FollowSmooth = 7f;
    public Vector3[] Offsets =
    {
        new Vector3(0, 9, -19), new Vector3(0, 4.5f, -11),
        new Vector3(0, 20, -34), new Vector3(0, 9, 19),
        new Vector3(0, 3.2f, -2.8f)
    };
    int mode;

    void LateUpdate()
    {
        if (Target == null || Camera == null) return;
        Vector3 offset = Target.TransformDirection(Offsets[mode]);
        Vector3 desired = Target.position + offset;
        Camera.transform.position = Vector3.Lerp(Camera.transform.position, desired, 1 - Mathf.Exp(-FollowSmooth * Time.deltaTime));
        Camera.transform.LookAt(Target.position + Target.forward * (mode == 3 ? -5 : 5) + Target.up * 2);
    }

    public void NextCamera() => mode = (mode + 1) % Offsets.Length;
}
