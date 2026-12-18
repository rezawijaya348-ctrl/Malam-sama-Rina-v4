using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MRezStudio
{
    public class IntroController : MonoBehaviour
    {
        public CanvasGroup group;
        IEnumerator Start()
        {
            Loc.Init();
            float t = 0f;
            while (t < 1f) { t += Time.deltaTime / 0.8f; group.alpha = t; yield return null; }
            float wait = 0f;
            while (wait < 2.2f && !Input.GetMouseButtonDown(0) && Input.touchCount == 0) { wait += Time.deltaTime; yield return null; }
            t = 1f;
            while (t > 0f) { t -= Time.deltaTime / 0.6f; group.alpha = t; yield return null; }
            SceneManager.LoadScene("MainMenu");
        }
    }

    public class MainMenuController : MonoBehaviour
    {
        public GameObject mainPanel, settingsPanel, howtoPanel, creditsPanel;
        public Button playBtn, howtoBtn, settingsBtn, languageBtn, creditsBtn, quitBtn;
        public Button[] backBtns;
        public Slider sensSlider, volSlider;
        public Text languageLabel;
        public Button settingsLangBtn; public Text settingsLangLabel;

        void Start()
        {
            Loc.Init();
            Time.timeScale = 1f;
            AudioManager.ApplyVolume();
            AudioManager.I.PlayMusic("music_game", 1.5f);

            playBtn.onClick.AddListener(() => { AudioManager.I.PlayUI("ui_click"); SceneManager.LoadScene("Game"); });
            howtoBtn.onClick.AddListener(() => Show(howtoPanel));
            settingsBtn.onClick.AddListener(() => Show(settingsPanel));
            creditsBtn.onClick.AddListener(() => Show(creditsPanel));
            languageBtn.onClick.AddListener(() => { AudioManager.I.PlayUI("ui_click"); Loc.Toggle(); });
            if (settingsLangBtn) settingsLangBtn.onClick.AddListener(() => { AudioManager.I.PlayUI("ui_click"); Loc.Toggle(); });
            quitBtn.onClick.AddListener(Application.Quit);
            foreach (var b in backBtns) b.onClick.AddListener(() => Show(mainPanel));

            sensSlider.minValue = 0.04f; sensSlider.maxValue = 0.35f;
            sensSlider.value = PlayerPrefs.GetFloat("mrez_sens", 0.12f);
            sensSlider.onValueChanged.AddListener(v => PlayerPrefs.SetFloat("mrez_sens", v));
            volSlider.minValue = 0f; volSlider.maxValue = 1f;
            volSlider.value = PlayerPrefs.GetFloat("mrez_vol", 0.9f);
            volSlider.onValueChanged.AddListener(v => { PlayerPrefs.SetFloat("mrez_vol", v); AudioManager.ApplyVolume(); });

            Loc.Changed += UpdateLangLabels;
            UpdateLangLabels();
            Show(mainPanel);
        }

        void OnDestroy() { Loc.Changed -= UpdateLangLabels; PlayerPrefs.Save(); }

        void UpdateLangLabels()
        {
            string s = Loc.T("menu_language").ToUpperInvariant() + ": " + Loc.T("lang_name").ToUpperInvariant();
            if (languageLabel) languageLabel.text = s;
            if (settingsLangLabel) settingsLangLabel.text = s;
        }

        void Show(GameObject p)
        {
            AudioManager.I.PlayUI("ui_click");
            mainPanel.SetActive(p == mainPanel); settingsPanel.SetActive(p == settingsPanel);
            howtoPanel.SetActive(p == howtoPanel); creditsPanel.SetActive(p == creditsPanel);
        }
    }
}
