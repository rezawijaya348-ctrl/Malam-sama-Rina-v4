using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace MRezStudio
{
    public enum GameState { Playing, Dying, Paused, Ending }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        public PlayerController player;
        public RinaAI rina;
        public Transform spawnPoint;
        public MainDoor door;
        public Bounds houseBounds;

        public readonly Inventory Inventory = new Inventory();
        public const int MaxLives = 3;
        public int Lives { get; private set; }
        public GameState State { get; private set; }
        public event Action LivesChanged;
        public string KeyPlacementReport { get; private set; }

        float invulnUntil;
        bool deathLock;
        GameState stateBeforePause;
        public bool PlayerInvulnerable { get { return Time.time < invulnUntil; } }

        void Awake()
        {
            I = this;
            Loc.Init();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (FindObjectOfType<InputHubRunner>() == null) new GameObject("InputHub").AddComponent<InputHubRunner>();
            Lives = MaxLives;
            State = GameState.Playing;
        }

        IEnumerator Start()
        {
            AudioManager.ApplyVolume();
            yield return null;   // beri waktu NavMesh/AddData selesai
            player.Teleport(spawnPoint.position, spawnPoint.rotation);

            var drawers = new List<DrawerInteractable>(FindObjectsOfType<DrawerInteractable>());
            string rep;
            if (!KeyRandomizer.Run(drawers, spawnPoint.position, out rep)) Debug.LogError("[Game] Pengacakan kunci gagal: " + rep);
            KeyPlacementReport = rep;
            Debug.Log("[Game] Penempatan kunci: " + rep);

            rina.Init(houseBounds, spawnPoint.position);
            AudioManager.I.PlayMusic("music_game");
            HUDController.I.RefreshAll();
            yield return HUDController.I.Fade(0f, 1.2f);
        }

        void Update()
        {
            if (InputHub.PauseDown && (State == GameState.Playing || State == GameState.Paused)) TogglePause();

            if (State != GameState.Playing) return;

            // pembatas area: selama pintu belum dibuka pemain tidak boleh keluar dari rumah
            if (door != null && !door.IsOpen)
            {
                Vector3 p = player.transform.position;
                var b = houseBounds; b.Expand(new Vector3(0.4f, 100f, 0.4f));
                if (!b.Contains(new Vector3(p.x, b.center.y, p.z)))
                {
                    player.Teleport(spawnPoint.position, spawnPoint.rotation);
                    HUDController.I.Toast(Loc.T("toast_out_of_bounds"));
                }
            }

            // HAPPY ENDING: pintu terbuka dan pemain sudah berada di luar
            if (door != null && door.IsOpen)
            {
                float outside = Vector3.Dot(player.transform.position - door.doorCenter, door.outwardDir);
                if (outside > 1.3f) StartCoroutine(HappyEnding());
            }
        }

        public bool CanCatch()
        {
            return State == GameState.Playing && !deathLock && !PlayerInvulnerable && !player.InSafeZone;
        }

        // ------------------------------------------------------------ pause
        public void TogglePause()
        {
            if (State == GameState.Paused) SetPaused(false); else SetPaused(true);
        }

        public void SetPaused(bool p)
        {
            if (p && State != GameState.Playing) return;
            if (p) { stateBeforePause = State; State = GameState.Paused; Time.timeScale = 0f; AudioListener.pause = true; }
            else { State = stateBeforePause; Time.timeScale = 1f; AudioListener.pause = false; }
            HUDController.I.ShowPause(p);
        }

        // ------------------------------------------------------------ kematian & nyawa
        /// <summary>Satu-satunya pintu masuk pengurangan nyawa. Dijaga oleh deathLock agar tidak terpanggil dua kali.</summary>
        public bool TryCatchPlayer(Vector3 deathPos)
        {
            if (!CanCatch()) return false;
            deathLock = true;
            StartCoroutine(DeathRoutine(deathPos));
            return true;
        }

        IEnumerator DeathRoutine(Vector3 deathPos)
        {
            State = GameState.Dying;
            Lives = Mathf.Max(0, Lives - 1);                 // nyawa berkurang tepat satu
            if (LivesChanged != null) LivesChanged();
            HUDController.I.RefreshAll();

            player.InputLocked = true;
            if (player.IsHidden) player.ForceLeaveHide();

            // semua kunci yang dibawa jatuh di lokasi kematian
            List<KeyColor> dropped = Inventory.TakeAllForDrop();
            if (dropped.Count > 0)
            {
                KeyItem.DropKeys(dropped, deathPos);
                HUDController.I.Toast(Loc.T("toast_keys_dropped"));
            }

            AudioManager.I.SetFootLoop(0);
            AudioManager.I.PlayUI("jumpscare");
            AudioManager.I.PlayUI("rina_scream");
            yield return player.DeathCam(rina.transform);
            yield return HUDController.I.Fade(1f, 0.7f);

            if (Lives <= 0) { yield return BlackEnding(); yield break; }

            HUDController.I.ShowCaught(Loc.T("caught_title"), Loc.T("caught_lives_left", Lives));
            yield return new WaitForSecondsRealtime(2.0f);
            HUDController.I.HideCaught();

            // respawn di Safe Zone dekat pintu utama
            player.Teleport(spawnPoint.position, spawnPoint.rotation);
            player.ResetAfterDeath();
            rina.ResetToPatrol();
            invulnUntil = Time.time + 3f;
            State = GameState.Playing;
            player.InputLocked = false;
            deathLock = false;
            yield return HUDController.I.Fade(0f, 0.9f);
        }

        // ------------------------------------------------------------ ending
        IEnumerator BlackEnding()
        {
            State = GameState.Ending;
            AudioManager.I.StopMusic(0.3f);
            AudioManager.I.PlayUI("heartbeat");
            AudioManager.I.PlayUI("jumpscare");
            yield return new WaitForSecondsRealtime(0.8f);
            AudioManager.I.PlayMusic("music_chase", 2f);
            HUDController.I.ShowEnding(false);
        }

        IEnumerator HappyEnding()
        {
            if (State == GameState.Ending) yield break;
            State = GameState.Ending;
            player.InputLocked = true;
            AudioManager.I.SetFootLoop(0);
            AudioManager.I.StopMusic(1f);

            // kamera adegan kemenangan: di luar pintu, menghadap pintu
            var camGO = new GameObject("EndingCamera");
            var cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.fieldOfView = 55f;
            Vector3 camStart = door.doorCenter + door.outwardDir * 4.2f + Vector3.up * 1.5f;
            Vector3 camEnd = door.doorCenter + door.outwardDir * 3.0f + Vector3.up * 1.45f;
            Vector3 lookAt = door.doorCenter + Vector3.up * 1.1f;
            camGO.transform.position = camStart; camGO.transform.LookAt(lookAt);
            player.cam.enabled = false;
            player.cam.GetComponent<AudioListener>().enabled = false;
            camGO.AddComponent<AudioListener>();

            // Rina muncul di dalam rumah dekat pintu, menghadap keluar
            Vector3 inside = door.doorCenter - door.outwardDir * 2.4f;
            NavMeshHit h; if (NavMesh.SamplePosition(inside, out h, 2.5f, NavMesh.AllAreas)) inside = h.position;
            rina.transform.position = inside;
            rina.transform.rotation = Quaternion.LookRotation(door.outwardDir);
            rina.PlayAngry();                                    // animasi ANGRY asli dari pengguna
            AudioManager.I.PlayUI("rina_scream");

            yield return HUDController.I.Fade(0f, 0.6f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 6f;
                camGO.transform.position = Vector3.Lerp(camStart, camEnd, t);
                camGO.transform.LookAt(lookAt);
                yield return null;
            }
            HUDController.I.ShowEnding(true);
        }

        // ------------------------------------------------------------ tombol UI
        public void Retry() { Time.timeScale = 1f; AudioListener.pause = false; SceneManager.LoadScene("Game"); }
        public void ToMainMenu() { Time.timeScale = 1f; AudioListener.pause = false; SceneManager.LoadScene("MainMenu"); }
    }
}
