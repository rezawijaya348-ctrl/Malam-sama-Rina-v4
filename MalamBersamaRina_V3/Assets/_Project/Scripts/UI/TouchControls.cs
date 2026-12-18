using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MRezStudio
{
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform baseRect, knob;
        public float radius = 110f;
        int pid = int.MinValue;

        public void OnPointerDown(PointerEventData e) { pid = e.pointerId; Drag(e); }
        public void OnDrag(PointerEventData e) { if (e.pointerId == pid) Drag(e); }
        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pid) return;
            pid = int.MinValue; knob.anchoredPosition = Vector2.zero; InputHub.TouchMove = Vector2.zero;
        }

        void Drag(PointerEventData e)
        {
            Vector2 p;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(baseRect, e.position, e.pressEventCamera, out p);
            Vector2 v = Vector2.ClampMagnitude(p / radius, 1f);
            knob.anchoredPosition = v * radius;
            InputHub.TouchMove = v;
        }

        void OnDisable() { InputHub.TouchMove = Vector2.zero; }
    }

    /// <summary>Area sentuh kanan untuk menggerakkan kamera.</summary>
    public class LookArea : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        public void OnPointerDown(PointerEventData e) { }
        public void OnDrag(PointerEventData e) { InputHub.Look += e.delta; }
    }

    public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public enum Kind { Action, Jump, Crouch, Flashlight, Inventory, Pause, Run }
        public Kind kind;
        public Graphic visual;
        public void OnPointerDown(PointerEventData e)
        {
            switch (kind)
            {
                case Kind.Action: InputHub.ActionDown = true; break;
                case Kind.Jump: InputHub.JumpDown = true; break;
                case Kind.Crouch: InputHub.CrouchDown = true; break;
                case Kind.Flashlight: InputHub.FlashlightDown = true; break;
                case Kind.Inventory: InputHub.InventoryDown = true; break;
                case Kind.Pause: InputHub.PauseDown = true; break;
                case Kind.Run: InputHub.RunHeld = true; break;
            }
            if (visual != null) visual.color = new Color(1f, 1f, 1f, 0.55f);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if (kind == Kind.Run) InputHub.RunHeld = false;
            if (visual != null) visual.color = Color.white;
        }
        void OnDisable() { if (kind == Kind.Run) InputHub.RunHeld = false; }
    }

    /// <summary>Menyesuaikan panel UI dengan safe area (notch / punch-hole).</summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect last;
        void Update()
        {
            var r = Screen.safeArea;
            if (r == last) return;
            last = r;
            var rt = (RectTransform)transform;
            Vector2 min = r.position, max = r.position + r.size;
            min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
