using UnityEngine;

namespace MRezStudio
{
    /// <summary>
    /// Satu pintu untuk semua input. Kontrol layar sentuh menulis ke sini;
    /// keyboard/mouse (untuk pengujian di Editor) juga ditulis oleh InputHubRunner.
    /// </summary>
    public static class InputHub
    {
        public static Vector2 TouchMove;
        public static Vector2 KeyMove;
        public static Vector2 Look;               // delta piksel pada frame ini
        public static bool RunHeld;
        public static bool ActionDown, JumpDown, CrouchDown, FlashlightDown, InventoryDown, PauseDown;

        public static Vector2 Move { get { return TouchMove.sqrMagnitude > 0.01f ? TouchMove : KeyMove; } }

        public static void EndFrame()
        {
            Look = Vector2.zero;
            ActionDown = JumpDown = CrouchDown = FlashlightDown = InventoryDown = PauseDown = false;
        }

        public static void ResetAll()
        {
            TouchMove = KeyMove = Vector2.zero;
            RunHeld = false;
            EndFrame();
        }
    }

    [DefaultExecutionOrder(-100)]
    public class InputHubRunner : MonoBehaviour
    {
        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            Vector2 k = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            InputHub.KeyMove = k.sqrMagnitude > 0.01f ? k.normalized : Vector2.zero;
            if (Input.GetMouseButton(1))
                InputHub.Look += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 8f;
            if (Input.GetKey(KeyCode.LeftShift)) InputHub.RunHeld = true;
            else if (Input.touchCount == 0 && !Input.GetMouseButton(0)) { /* tombol RUN sentuh mengatur sendiri */ }
            if (Input.GetKeyDown(KeyCode.E)) InputHub.ActionDown = true;
            if (Input.GetKeyDown(KeyCode.Space)) InputHub.JumpDown = true;
            if (Input.GetKeyDown(KeyCode.C)) InputHub.CrouchDown = true;
            if (Input.GetKeyDown(KeyCode.F)) InputHub.FlashlightDown = true;
            if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab)) InputHub.InventoryDown = true;
            if (Input.GetKeyDown(KeyCode.Escape)) InputHub.PauseDown = true;
            if (Input.GetKeyUp(KeyCode.LeftShift)) InputHub.RunHeld = false;
#endif
        }

        void LateUpdate() { InputHub.EndFrame(); }

        void OnDisable() { InputHub.ResetAll(); }
    }
}
