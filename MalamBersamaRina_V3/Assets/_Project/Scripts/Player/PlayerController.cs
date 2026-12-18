using System.Collections;
using UnityEngine;

namespace MRezStudio
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Camera cam;
        public Light flashlight;
        public GameObject flashlightModel;

        public float walkSpeed = 2.3f, runSpeed = 4.3f, crouchSpeed = 1.2f;
        public float jumpHeight = 0.85f, gravity = -19.6f;
        public float standHeight = 1.75f, crouchHeight = 1.05f, eyeStand = 1.6f, eyeCrouch = 0.95f;

        public bool IsCrouching { get; private set; }
        public bool IsRunning { get; private set; }
        public bool IsHidden { get; private set; }
        public bool InSafeZone { get; set; }
        public bool InputLocked { get; set; }
        public bool FlashlightOn { get { return flashlight != null && flashlight.enabled; } }
        public HideSpot CurrentHide { get; private set; }

        CharacterController cc;
        float pitch, yVel, camY, bob, noiseTimer, pickupOffset, roll;
        bool wasGrounded = true;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.radius = 0.3f; cc.height = standHeight; cc.center = new Vector3(0f, standHeight * 0.5f, 0f);
            cc.stepOffset = 0.3f; cc.skinWidth = 0.03f;
            camY = eyeStand;
            if (flashlight != null) flashlight.enabled = false;
        }

        void Update()
        {
            if (Time.timeScale <= 0f) return;

            if (InputHub.FlashlightDown) ToggleFlashlight();
            if (InputLocked) { AudioManager.I.SetFootLoop(0); ApplyCamera(); return; }
            if (IsHidden) { AudioManager.I.SetFootLoop(0); ApplyCamera(); return; }

            if (InputHub.CrouchDown) ToggleCrouch();
            Look();
            Move();
            ApplyCamera();
        }

        public void ToggleFlashlight()
        {
            if (flashlight == null) return;
            flashlight.enabled = !flashlight.enabled;
            if (flashlightModel != null) flashlightModel.SetActive(true);
            AudioManager.I.PlayUI("ui_click");
        }

        void ToggleCrouch()
        {
            if (!IsCrouching) { SetCrouch(true); return; }
            if (HasHeadroom()) SetCrouch(false);
        }

        void SetCrouch(bool c)
        {
            IsCrouching = c;
            float h = c ? crouchHeight : standHeight;
            cc.height = h; cc.center = new Vector3(0f, h * 0.5f, 0f);
        }

        bool HasHeadroom()
        {
            Vector3 p1 = transform.position + Vector3.up * (crouchHeight + 0.1f);
            Vector3 p2 = transform.position + Vector3.up * (standHeight - 0.3f);
            foreach (var h in Physics.OverlapCapsule(p1, p2, 0.28f, ~0, QueryTriggerInteraction.Ignore))
                if (h != cc && !h.transform.IsChildOf(transform)) return false;
            return true;
        }

        void Look()
        {
            float sens = PlayerPrefs.GetFloat("mrez_sens", 0.12f);
            Vector2 l = InputHub.Look * sens;
            transform.Rotate(0f, l.x, 0f);
            pitch = Mathf.Clamp(pitch - l.y, -80f, 80f);
        }

        void Move()
        {
            Vector2 m = InputHub.Move;
            Vector3 dir = transform.right * m.x + transform.forward * m.y;
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            bool grounded = cc.isGrounded;
            bool wantRun = InputHub.RunHeld && m.y > 0.3f && !IsCrouching;
            IsRunning = wantRun && grounded;
            float speed = IsCrouching ? crouchSpeed : (wantRun ? runSpeed : walkSpeed);

            if (grounded && yVel < 0f) yVel = -2f;
            if (InputHub.JumpDown && grounded && !IsCrouching)
            {
                yVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
                NoiseSystem.Emit(transform.position, 6f);
            }
            yVel += gravity * Time.deltaTime;
            cc.Move((dir * speed + Vector3.up * yVel) * Time.deltaTime);

            if (!wasGrounded && cc.isGrounded) NoiseSystem.Emit(transform.position, 7f);
            wasGrounded = cc.isGrounded;

            bool moving = m.sqrMagnitude > 0.04f && cc.isGrounded;
            AudioManager.I.SetFootLoop(!moving ? 0 : (IsCrouching ? 0 : (IsRunning ? 2 : 1)));
            if (moving)
            {
                bob += Time.deltaTime * (IsRunning ? 11f : 7f);
                noiseTimer -= Time.deltaTime;
                if (noiseTimer <= 0f)
                {
                    noiseTimer = 0.5f;
                    if (!InSafeZone)
                        NoiseSystem.Emit(transform.position, IsCrouching ? 1.5f : (IsRunning ? 11f : 5f));
                }
            }
        }

        void ApplyCamera()
        {
            if (cam == null) return;
            float target = IsCrouching ? eyeCrouch : eyeStand;
            if (!IsHidden) camY = Mathf.MoveTowards(camY, target, 5f * Time.unscaledDeltaTime);
            float b = (!IsHidden && !InputLocked && InputHub.Move.sqrMagnitude > 0.04f) ? Mathf.Sin(bob) * 0.025f : 0f;
            if (!IsHidden)
                cam.transform.localPosition = new Vector3(0f, camY + b, pickupOffset);
            cam.transform.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }

        public void Teleport(Vector3 pos, Quaternion rot)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            cc.enabled = true;
            yVel = 0f; pitch = 0f;
        }

        public void ResetAfterDeath()
        {
            roll = 0f; pitch = 0f; yVel = 0f; pickupOffset = 0f;
            SetCrouch(false); camY = eyeStand;
            IsRunning = false;
            InputHub.ResetAll();
        }

        // ---- bersembunyi ----
        public void EnterHide(HideSpot s)
        {
            CurrentHide = s; IsHidden = true;
            cc.enabled = false;
            transform.position = s.hidePoint.position - Vector3.up * eyeStand;
            transform.rotation = Quaternion.Euler(0f, s.hidePoint.eulerAngles.y, 0f);
            cam.transform.localPosition = new Vector3(0f, eyeStand, 0f);
            pitch = 0f;
            AudioManager.I.PlayUI("drawer_close");
        }

        public void LeaveHide()
        {
            if (CurrentHide == null) return;
            var s = CurrentHide;
            transform.position = s.exitPoint.position;
            cc.enabled = true;
            IsHidden = false; CurrentHide = null;
            camY = eyeStand;
        }

        public void ForceLeaveHide()
        {
            if (CurrentHide == null) return;
            var s = CurrentHide; s.ForceRelease(); LeaveHide();
        }

        // ---- animasi ----
        public void PlayPickupAnimation() { StartCoroutine(PickupAnim()); }

        IEnumerator PickupAnim()
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.4f;
                pickupOffset = Mathf.Sin(t * Mathf.PI) * 0.18f;
                yield return null;
            }
            pickupOffset = 0f;
        }

        /// <summary>Animasi kalah: kamera menoleh ke Rina lalu ambruk.</summary>
        public IEnumerator DeathCam(Transform lookAt)
        {
            if (lookAt != null)
            {
                Vector3 to = (lookAt.position + Vector3.up * 1.0f) - cam.transform.position;
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float pit = -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                Quaternion y0 = transform.rotation, y1 = Quaternion.Euler(0f, yaw, 0f);
                float p0 = pitch, t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / 0.25f;
                    transform.rotation = Quaternion.Slerp(y0, y1, t);
                    pitch = Mathf.Lerp(p0, pit, t);
                    ApplyCamera();
                    yield return null;
                }
            }
            float t2 = 0f, startY = camY;
            while (t2 < 1f)
            {
                t2 += Time.deltaTime / 0.9f;
                float e = t2 * t2;
                camY = Mathf.Lerp(startY, 0.25f, e);
                roll = Mathf.Lerp(0f, 70f, e);
                cam.transform.localPosition = new Vector3(0f, camY, 0f);
                cam.transform.localRotation = Quaternion.Euler(Mathf.Lerp(pitch, 25f, e), 0f, roll);
                yield return null;
            }
        }
    }
}
