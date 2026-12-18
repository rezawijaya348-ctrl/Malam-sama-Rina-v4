using System.Collections;
using UnityEngine;

namespace MRezStudio
{
    /// <summary>Satu gembok berwarna pada pintu utama. Hanya bisa dibuka satu kali dengan kunci yang warnanya sama.</summary>
    public class PadlockInteractable : MonoBehaviour, IInteractable
    {
        public KeyColor color;
        public MainDoor door;
        public bool Unlocked { get; private set; }
        bool busy;

        public string GetPrompt(PlayerController p)
        {
            if (Unlocked || busy) return null;
            var inv = GameManager.I.Inventory;
            if (inv.Has(color)) return Loc.T("unlock_padlock");                 // BUKA GEMBOK / UNLOCK PADLOCK
            return Loc.T("prompt_padlock_locked", color.DisplayName());
        }

        public void Interact(PlayerController p)
        {
            if (Unlocked || busy) return;
            var inv = GameManager.I.Inventory;

            if (!inv.Has(color))
            {
                // kunci tidak sesuai: gembok tidak terbuka dan kunci TIDAK dipakai
                AudioManager.I.PlayUI("padlock_fail");
                if (inv.HeldCount > 0) HUDController.I.Toast(Loc.T("toast_key_mismatch"));
                else HUDController.I.Toast(Loc.T("toast_need_key", color.DisplayName()));
                return;
            }

            if (!inv.UseKey(color)) return;       // kunci dihapus dari inventory, tidak bisa dipakai lagi
            StartCoroutine(UnlockRoutine());
        }

        IEnumerator UnlockRoutine()
        {
            busy = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            AudioManager.I.Play3D("padlock", transform.position);
            AudioManager.I.PlayUI("pickup");
            NoiseSystem.Emit(transform.position, 7f);

            Vector3 p0 = transform.position; Vector3 s0 = transform.localScale; Quaternion r0 = transform.rotation;
            float t = 0f;
            while (t < 1f)   // getar lalu jatuh
            {
                t += Time.deltaTime / 0.7f;
                float shake = t < 0.4f ? Mathf.Sin(t * 70f) * 0.012f : 0f;
                float fall = t < 0.4f ? 0f : (t - 0.4f) / 0.6f;
                transform.position = p0 + Vector3.right * shake + Vector3.down * (fall * fall * 0.6f);
                transform.rotation = r0 * Quaternion.Euler(0f, 0f, fall * 50f);
                transform.localScale = Vector3.Lerp(s0, Vector3.zero, fall);
                yield return null;
            }

            Unlocked = true;
            busy = false;
            gameObject.SetActive(false);          // model gembok HILANG
            if (door != null) door.NotifyUnlocked(this);
        }
    }
}
