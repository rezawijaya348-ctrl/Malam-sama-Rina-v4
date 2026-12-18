using System.Collections.Generic;
using UnityEngine;

namespace MRezStudio
{
    /// <summary>Raycast dari tengah kamera untuk menemukan objek interaktif; tombol ACTION memanggil Interact().</summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerInteraction : MonoBehaviour
    {
        public float reach = 2.6f;
        PlayerController player;
        IInteractable target;
        static readonly Comparison_ByDistance Cmp = new Comparison_ByDistance();
        class Comparison_ByDistance : IComparer<RaycastHit>
        {
            public int Compare(RaycastHit a, RaycastHit b) { return a.distance.CompareTo(b.distance); }
        }

        void Awake() { player = GetComponent<PlayerController>(); }

        void Update()
        {
            if (Time.timeScale <= 0f || HUDController.I == null) return;
            if (player.InputLocked) { HUDController.I.SetPrompt(null); return; }

            if (player.IsHidden)
            {
                HUDController.I.SetPrompt(player.CurrentHide != null ? player.CurrentHide.GetPrompt(player) : null);
                if (InputHub.ActionDown && player.CurrentHide != null) player.CurrentHide.Interact(player);
                return;
            }

            target = FindTarget();
            string prompt = target != null ? target.GetPrompt(player) : null;
            HUDController.I.SetPrompt(prompt);
            if (InputHub.ActionDown && target != null && prompt != null) target.Interact(player);
        }

        IInteractable FindTarget()
        {
            Transform c = player.cam.transform;
            var hits = Physics.RaycastAll(c.position, c.forward, reach, ~0, QueryTriggerInteraction.Collide);
            if (hits.Length == 0) return null;
            System.Array.Sort(hits, Cmp);
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;   // abaikan diri sendiri
                var it = h.collider.GetComponentInParent<IInteractable>();
                return it;   // objek pertama yang terkena menentukan: tembok menghalangi interaksi
            }
            return null;
        }
    }
}
