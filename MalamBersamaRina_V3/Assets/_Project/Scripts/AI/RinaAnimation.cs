using UnityEngine;

namespace MRezStudio
{
    /// <summary>
    /// Menggerakkan Animator Rina. Untuk pose "mencari / menoleh" yang belum punya klip khusus,
    /// kepala diputar secara prosedural di LateUpdate.
    /// </summary>
    public class RinaAnimation : MonoBehaviour
    {
        public Animator animator;
        public bool lookAround;
        Transform head, neck;

        void Start()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            }
            if (head == null) head = FindDeep(transform, "mixamorig:Head");
            if (neck == null) neck = FindDeep(transform, "mixamorig:Neck");
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), n); if (r != null) return r; }
            return null;
        }

        public void SetSpeed(float s) { if (animator != null) animator.SetFloat("Speed", s, 0.12f, Time.deltaTime); }
        public void SetSearch(bool b) { lookAround = b; if (animator != null) animator.SetBool("Search", b); }
        public void Fire(string trigger) { if (animator != null) { animator.ResetTrigger(trigger); animator.SetTrigger(trigger); } }
        public void ToLocomotion()
        {
            if (animator == null) return;
            animator.SetBool("Search", false); lookAround = false;
            animator.CrossFade("Locomotion", 0.15f);
        }

        void LateUpdate()
        {
            if (!lookAround) return;
            float a = Mathf.Sin(Time.time * 1.3f) * 55f;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(a * 0.35f, Vector3.up) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(a * 0.65f, Vector3.up) * head.rotation;
        }
    }
}
