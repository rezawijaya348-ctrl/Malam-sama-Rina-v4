using System.Collections;
using UnityEngine;

namespace MRezStudio
{
    /// <summary>
    /// Pintu utama. Terkunci sampai keempat gembok terbuka. Setelah dibuka, collision pintu dan
    /// pembatas area dinonaktifkan sehingga pemain bisa keluar (memicu HAPPY ENDING).
    /// </summary>
    public class MainDoor : MonoBehaviour, IInteractable
    {
        public PadlockInteractable[] padlocks;
        public Collider[] blockers;               // collider pintu + pembatas area
        public Vector3 outwardDir = Vector3.forward;
        public Vector3 doorCenter;
        public float openAngle = 100f;

        public int UnlockedCount { get; private set; }
        public bool AllUnlocked { get { return UnlockedCount >= 4; } }
        public bool IsOpen { get; private set; }
        bool opening;

        public void NotifyUnlocked(PadlockInteractable p)
        {
            UnlockedCount = 0;
            foreach (var pl in padlocks) if (pl != null && pl.Unlocked) UnlockedCount++;
            HUDController.I.Toast(Loc.T("toast_unlocked", p.color.DisplayName(), UnlockedCount));
            HUDController.I.RefreshAll();
        }

        public string GetPrompt(PlayerController p)
        {
            if (IsOpen || opening) return null;
            return AllUnlocked ? Loc.T("prompt_open_door") : Loc.T("prompt_door_locked") + " (" + UnlockedCount + "/4)";
        }

        public void Interact(PlayerController p)
        {
            if (IsOpen || opening) return;
            if (!AllUnlocked) { AudioManager.I.PlayUI("padlock_fail"); return; }
            StartCoroutine(Open());
        }

        IEnumerator Open()
        {
            opening = true;
            AudioManager.I.Play3D("door", transform.position);
            // pilih arah ayun yang membuat pintu bergerak ke LUAR rumah
            Vector3 r = doorCenter - transform.position; r.y = 0f;
            float dotPlus = Vector3.Dot(Quaternion.Euler(0, 90, 0) * r, outwardDir);
            float dir = dotPlus > Vector3.Dot(Quaternion.Euler(0, -90, 0) * r, outwardDir) ? 1f : -1f;
            Quaternion q0 = transform.rotation; Quaternion q1 = q0 * Quaternion.Euler(0f, dir * openAngle, 0f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 1.3f;
                transform.rotation = Quaternion.Slerp(q0, q1, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            // collision pintu & pembatas area diperbarui/dinonaktifkan
            foreach (var c in blockers) if (c != null) c.enabled = false;
            IsOpen = true; opening = false;
            HUDController.I.RefreshAll();
        }
    }
}
