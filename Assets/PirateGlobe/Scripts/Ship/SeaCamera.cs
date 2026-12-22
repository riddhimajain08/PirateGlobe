using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    /// <summary>
    /// The five sea cameras from the prototype: chase, close, far, rear and first person
    /// at the wheel. V (or C) cycles them.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class SeaCamera : MonoBehaviour
    {
        public ShipSailing ship;
        public int Mode;

        static readonly string[] Names = { "Chase camera", "Close camera", "Far camera", "Rear camera", "First person at the wheel" };

        void LateUpdate()
        {
            if (ship == null) return;
            if (PirateState.I != null && PirateState.I.Mode != GameMode.Sea) return; // boarding has its own camera
            var kb = Keyboard.current;
            if (kb != null && (kb.vKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame))
            {
                Mode = (Mode + 1) % 5;
                SeaHUD.Toast(Names[Mode]);
            }

            Vector3 b = ship.transform.position, p = ship.P, h = ship.H;
            Vector3 want, look;
            switch (Mode)
            {
                case 1: want = b + p * 4.5f - h * 11; look = b + h * 6 + p * 1.8f; break;  // close / low angle
                case 2: want = b + p * 20 - h * 34; look = b + h * 4 + p * 2; break;       // far cinematic
                case 3: want = b + p * 9 + h * 19; look = b - h * 5 + p * 2.2f; break;     // rear view
                case 4: want = b + p * 3.2f - h * 2.8f; look = b + p * 2.8f + h * 25; break; // captain at the wheel
                default: want = b + p * 9 - h * 19; look = b + h * 5 + p * 2.2f; break;    // standard chase
            }
            ship.SetCaptainVisible(Mode != 4);

            if (ship.Snap) { transform.position = want; ship.Snap = false; }
            else transform.position = Vector3.Lerp(transform.position, want, 1 - Mathf.Pow(.001f, Time.deltaTime));
            transform.rotation = Quaternion.LookRotation(look - transform.position, p);
        }
    }
}
