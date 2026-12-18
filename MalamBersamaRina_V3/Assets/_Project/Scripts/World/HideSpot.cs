using System.Collections.Generic;
using UnityEngine;

namespace MRezStudio
{
    /// <summary>Lemari tempat bersembunyi (model lemari.glb). Pemain di dalam tidak terlihat Rina.</summary>
    public class HideSpot : MonoBehaviour, IInteractable
    {
        public static readonly List<HideSpot> All = new List<HideSpot>();
        public Transform hidePoint;       // posisi kamera saat bersembunyi
        public Transform exitPoint;       // posisi pemain setelah keluar
        public bool Occupied { get; private set; }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public string GetPrompt(PlayerController p)
        {
            if (Occupied && p.CurrentHide != this) return null;
            return p.IsHidden ? Loc.T("prompt_leave_hide") : Loc.T("prompt_hide");
        }

        public void Interact(PlayerController p)
        {
            if (p.IsHidden && p.CurrentHide == this) { Leave(p); return; }
            if (Occupied) return;
            Occupied = true;
            p.EnterHide(this);
        }

        public void Leave(PlayerController p)
        {
            Occupied = false;
            p.LeaveHide();
        }

        public void ForceRelease() { Occupied = false; }
    }
}
