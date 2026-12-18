using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MRezStudio
{
    [System.Serializable]
    public class InvSlotUI
    {
        public Button button; public Image icon; public Text nameText; public Text statusText;
    }

    public class HUDController : MonoBehaviour
    {
        public static HUDController I;

        public Text livesText, objectiveText, keysText, padlockText, promptText, toastText;
        public Image[] hudKeyIcons;
        public GameObject inventoryPanel; public InvSlotUI[] slots; public Text invInfoText; public Button invCloseBtn;
        public GameObject pausePanel; public Button resumeBtn, pauseMenuBtn, pauseLangBtn;
        public CanvasGroup fader;
        public GameObject caughtPanel; public Text caughtTitle, caughtSub;
        public GameObject endingPanel; public Text endingTitle, endingSub, endingGameOver; public Image endingBg;
        public Button retryBtn, menuBtn;

        Coroutine toastCo;
        int selectedSlot = -1;

        void Awake() { I = this; }

        void Start()
        {
            var gm = GameManager.I;
            gm.Inventory.Changed += RefreshAll;
            gm.LivesChanged += RefreshAll;
            Loc.Changed += RefreshAll;
            if (invCloseBtn) invCloseBtn.onClick.AddListener(() => SetInventory(false));
            if (resumeBtn) resumeBtn.onClick.AddListener(() => GameManager.I.SetPaused(false));
            if (pauseMenuBtn) pauseMenuBtn.onClick.AddListener(() => GameManager.I.ToMainMenu());
            if (pauseLangBtn) pauseLangBtn.onClick.AddListener(() => Loc.Toggle());
            if (retryBtn) retryBtn.onClick.AddListener(() => GameManager.I.Retry());
            if (menuBtn) menuBtn.onClick.AddListener(() => GameManager.I.ToMainMenu());
            for (int i = 0; i < slots.Length; i++) { int k = i; slots[i].button.onClick.AddListener(() => SelectSlot(k)); }
            inventoryPanel.SetActive(false); pausePanel.SetActive(false); caughtPanel.SetActive(false); endingPanel.SetActive(false);
            promptText.text = ""; toastText.text = "";
            fader.alpha = 1f;
            RefreshAll();
        }

        void OnDestroy()
        {
            Loc.Changed -= RefreshAll;
            if (GameManager.I != null) { GameManager.I.Inventory.Changed -= RefreshAll; GameManager.I.LivesChanged -= RefreshAll; }
        }

        void Update()
        {
            if (InputHub.InventoryDown && GameManager.I.State == GameState.Playing) SetInventory(!inventoryPanel.activeSelf);
            else if (InputHub.InventoryDown && inventoryPanel.activeSelf) SetInventory(false);
        }

        // ---------------------------------------------------------------- HUD
        public void RefreshAll()
        {
            var gm = GameManager.I; if (gm == null) return;
            livesText.text = Loc.T("hud_lives") + ": " + gm.Lives;
            keysText.text = Loc.T("hud_keys") + ": " + gm.Inventory.HeldCount + "/4";
            int unlocked = gm.door != null ? gm.door.UnlockedCount : 0;
            padlockText.text = Loc.T("hud_padlocks") + ": " + unlocked + "/4";
            for (int i = 0; i < hudKeyIcons.Length; i++)
            {
                var st = gm.Inventory.GetStatus((KeyColor)i);
                Color c = ((KeyColor)i).ToColor();
                c.a = st == KeyStatus.Held ? 1f : 0.22f;
                hudKeyIcons[i].color = c;
            }
            if (gm.door != null && gm.door.AllUnlocked) objectiveText.text = Loc.T("obj_open_door");
            else if (gm.Inventory.HeldCount + gm.Inventory.UsedCount < 4) objectiveText.text = Loc.T("obj_find_keys");
            else objectiveText.text = Loc.T("obj_unlock");
            RefreshInventory();
        }

        public void SetPrompt(string s)
        {
            if (promptText == null) return;
            promptText.text = string.IsNullOrEmpty(s) ? "" : s;
        }

        public void Toast(string msg)
        {
            if (toastCo != null) StopCoroutine(toastCo);
            toastCo = StartCoroutine(ToastRoutine(msg));
        }

        IEnumerator ToastRoutine(string msg)
        {
            toastText.text = msg;
            toastText.color = Color.white;
            yield return new WaitForSecondsRealtime(2.2f);
            float t = 0f;
            while (t < 1f) { t += Time.unscaledDeltaTime / 0.5f; toastText.color = new Color(1, 1, 1, 1f - t); yield return null; }
            toastText.text = "";
        }

        // ---------------------------------------------------------------- inventory
        public void SetInventory(bool open)
        {
            inventoryPanel.SetActive(open);
            if (open) { Time.timeScale = 0f; selectedSlot = -1; invInfoText.text = Loc.T("inv_hint"); RefreshInventory(); }
            else if (GameManager.I.State == GameState.Playing) Time.timeScale = 1f;
        }

        void SelectSlot(int i)
        {
            selectedSlot = i;
            var c = (KeyColor)i;
            invInfoText.text = Loc.T("inv_info_key", c.DisplayName(), c.DisplayName().ToLowerInvariant());
            RefreshInventory();
        }

        void RefreshInventory()
        {
            var gm = GameManager.I; if (gm == null || slots == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                var c = (KeyColor)i; var st = gm.Inventory.GetStatus(c);
                Color col = c.ToColor();
                col.a = st == KeyStatus.Hidden ? 0.25f : (st == KeyStatus.Used ? 0.4f : 1f);
                slots[i].icon.color = col;
                slots[i].nameText.text = (Loc.Current == Lang.Indonesia ? "Kunci " : "") + c.DisplayName() + (Loc.Current == Lang.Indonesia ? "" : " Key");
                slots[i].nameText.color = c.ToColor();
                string key = st == KeyStatus.Held ? "inv_status_held" : st == KeyStatus.Dropped ? "inv_status_dropped" : st == KeyStatus.Used ? "inv_status_used" : "inv_status_hidden";
                slots[i].statusText.text = Loc.T(key);
            }
            if (selectedSlot >= 0 && inventoryPanel.activeSelf) { var c = (KeyColor)selectedSlot; invInfoText.text = Loc.T("inv_info_key", c.DisplayName(), c.DisplayName().ToLowerInvariant()); }
        }

        // ---------------------------------------------------------------- pause / death / ending
        public void ShowPause(bool on) { pausePanel.SetActive(on); }

        public void ShowCaught(string title, string sub)
        {
            caughtPanel.SetActive(true); caughtTitle.text = title; caughtSub.text = sub;
        }
        public void HideCaught() { caughtPanel.SetActive(false); }

        public void ShowEnding(bool happy)
        {
            endingPanel.SetActive(true);
            endingBg.color = happy ? new Color(0f, 0f, 0f, 0.35f) : new Color(0f, 0f, 0f, 1f);
            fader.alpha = 0f;
            if (happy)
            {
                endingTitle.text = Loc.T("happy_ending"); endingTitle.color = new Color(0.4f, 1f, 0.55f);
                endingSub.text = Loc.T("escaped"); endingGameOver.text = "";
                // Pada HAPPY ENDING tombol ulang/menu tetap tersedia
            }
            else
            {
                endingTitle.text = Loc.T("black_ending"); endingTitle.color = new Color(0.9f, 0.1f, 0.1f);
                endingSub.text = Loc.T("gameover").ToUpperInvariant(); endingGameOver.text = Loc.T("caught_title");
            }
            Time.timeScale = 1f;
        }

        public IEnumerator Fade(float to, float dur)
        {
            float from = fader.alpha, t = 0f;
            while (t < 1f) { t += Time.unscaledDeltaTime / Mathf.Max(0.01f, dur); fader.alpha = Mathf.Lerp(from, to, t); yield return null; }
            fader.alpha = to;
        }
    }
}
