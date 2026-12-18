using System.Collections;
using UnityEngine;

namespace MRezStudio
{
    /// <summary>
    /// Laci ASLI dari house.glb (5 bagian mesh digabung oleh ProjectBuilder).
    /// ACTION membuka laci; jika ada kunci, model kunci terlihat dan bisa diambil dengan ACTION;
    /// jika kosong tampil pesan "Laci kosong".
    /// </summary>
    public class DrawerInteractable : MonoBehaviour, IInteractable
    {
        public int unitId;                       // lemari tempat laci ini berada
        public Vector3 openDirWorld = Vector3.forward;
        public float openDistance = 0.42f;
        public Vector3 keyLocalPos;
        public float keyScale = 1f;
        public Vector3 accessWorldPoint;         // titik berdiri pemain untuk memeriksa keterjangkauan

        public KeyItem key;
        public bool IsOpen { get; private set; }
        bool animating;
        Vector3 closedPos;

        void Awake() { closedPos = transform.position; }

        public void AssignKey(KeyItem k)
        {
            key = k;
            k.ownerDrawer = this;
            k.dropped = false;
            k.transform.SetParent(transform, false);
            k.transform.localPosition = keyLocalPos;
            k.transform.localRotation = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f);
            k.transform.localScale = Vector3.one * keyScale;
            k.gameObject.SetActive(false);   // baru terlihat saat laci dibuka
        }

        public void OnKeyTaken(KeyItem k) { if (key == k) key = null; }

        public string GetPrompt(PlayerController p)
        {
            if (animating) return null;
            if (!IsOpen) return Loc.T("prompt_open_drawer");
            if (key != null) return Loc.T("prompt_take_key", key.color.DisplayName());
            return Loc.T("prompt_close_drawer");
        }

        public void Interact(PlayerController p)
        {
            if (animating) return;
            if (!IsOpen) StartCoroutine(Slide(true));
            else if (key != null) key.Interact(p);
            else StartCoroutine(Slide(false));
        }

        IEnumerator Slide(bool opening)
        {
            animating = true;
            AudioManager.I.Play3D(opening ? "drawer_open" : "drawer_close", transform.position);
            NoiseSystem.Emit(transform.position, 5f);
            Vector3 a = transform.position;
            Vector3 b = opening ? closedPos + openDirWorld.normalized * openDistance : closedPos;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.35f;
                transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.position = b;
            IsOpen = opening;
            animating = false;
            if (opening)
            {
                if (key != null) key.gameObject.SetActive(true);             // tampilkan model kunci
                else if (HUDController.I != null) HUDController.I.Toast(Loc.T("toast_drawer_empty"));   // laci kosong
            }
            else if (key != null) key.gameObject.SetActive(false);
        }
    }
}
