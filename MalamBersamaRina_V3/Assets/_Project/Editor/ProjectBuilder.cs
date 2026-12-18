using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MRezStudio.EditorTools
{
    /// <summary>
    /// Membangun seluruh isi proyek dari aset asli: material, prefab kunci, Animator Rina,
    /// scene Intro / MainMenu / Game (termasuk NavMesh), pengaturan Android.
    /// Menu: MR.REZ STUDIO > Build Everything.  CI memanggil BuildScript.CiBuild.
    /// </summary>
    public static class ProjectBuilder
    {
        public const string ScenesDir = "Assets/Scenes/";

        [MenuItem("MR.REZ STUDIO/Build Everything (scenes, prefabs, NavMesh)")]
        public static void BuildEverything()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Directory.CreateDirectory(ScenesDir);
            ConfigureNavMeshAgent();
            CreateKeyMaterialsAndPrefabs();
            BuildRinaController();
            BuildIntroScene();
            BuildMenuScene();
            GameSceneBuilder.Build();
            ConfigurePlayerSettings();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenesDir + "Intro.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "MainMenu.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "Game.unity", true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectBuilder] Selesai membangun proyek.");
        }

        // ------------------------------------------------------------------ NavMesh agent
        static void ConfigureNavMeshAgent()
        {
            // Agent bawaan (radius 0.5) tidak muat di pintu 0.9 m; kecilkan agar Rina bisa berpindah antarruangan.
            try
            {
                var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
                if (assets == null || assets.Length == 0) { Debug.LogWarning("[ProjectBuilder] NavMeshAreas.asset belum ada; memakai pengaturan agent bawaan."); return; }
                var so = new SerializedObject(assets[0]);
                var settings = so.FindProperty("m_Settings");
                var a0 = settings.GetArrayElementAtIndex(0);
                a0.FindPropertyRelative("agentRadius").floatValue = 0.28f;
                a0.FindPropertyRelative("agentHeight").floatValue = 1.5f;
                a0.FindPropertyRelative("agentClimb").floatValue = 0.3f;
                a0.FindPropertyRelative("agentSlope").floatValue = 45f;
                a0.FindPropertyRelative("manualCellSize").boolValue = true;
                a0.FindPropertyRelative("cellSize").floatValue = 0.08f;
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                var s = UnityEngine.AI.NavMesh.GetSettingsByIndex(0);
                Debug.Log("[ProjectBuilder] NavMesh agent: radius=" + s.agentRadius + " height=" + s.agentHeight);
            }
            catch (Exception e) { Debug.LogWarning("[ProjectBuilder] Gagal mengatur NavMesh agent: " + e.Message); }
        }

        // ------------------------------------------------------------------ kunci
        static void CreateKeyMaterialsAndPrefabs()
        {
            Directory.CreateDirectory("Assets/Materials"); Directory.CreateDirectory("Assets/Resources/Prefabs");
            var keyAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/kunci.glb");
            if (keyAsset == null) throw new Exception("kunci.glb gagal diimpor (cek paket glTFast).");

            foreach (KeyColor c in Enum.GetValues(typeof(KeyColor)))
            {
                string matPath = "Assets/Materials/Key_" + c + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) { mat = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(mat, matPath); }
                mat.color = c.ToColor(); mat.SetFloat("_Metallic", 0.85f); mat.SetFloat("_Glossiness", 0.65f);
                mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", c.ToColor() * 0.35f);
                EditorUtility.SetDirty(mat);

                var root = new GameObject("KeyItem_" + c);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(keyAsset);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.transform.SetParent(root.transform, false);
                var rends = model.GetComponentsInChildren<Renderer>();
                Bounds b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                float s = 0.22f / Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                model.transform.localScale = Vector3.one * s;
                b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                model.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z) + root.transform.position;
                foreach (var r in rends)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.Off;
                }
                var col = root.AddComponent<SphereCollider>(); col.radius = 0.2f; col.center = new Vector3(0, 0.05f, 0); col.isTrigger = true;
                var ki = root.AddComponent<KeyItem>(); ki.color = c;
                PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Prefabs/KeyItem_" + c + ".prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ Animator Rina
        public const string ControllerPath = "Assets/Animations/Rina/RinaAnimator.controller";

        static AnimationClip Clip(string fbxName)
        {
            string path = "Assets/Animations/Rina/" + fbxName + ".fbx";
            if (!File.Exists(path)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        static AnimationClip First(params string[] names)
        {
            foreach (var n in names) { var c = Clip(n); if (c != null) return c; }
            return null;
        }

        /// <summary>
        /// Animator: Idle/Walk/Run (blend tree), Search, Catch, Angry, Eat.
        /// Klip yang BELUM diberikan pengguna memakai fallback (lihat docs/ASSET_AUDIT.md).
        /// Menambahkan Idle.fbx, Running.fbx, Searching.fbx, Looking Around.fbx, Catching.fbx, Eating.fbx
        /// ke Assets/Animations/Rina lalu menjalankan Build Everything otomatis memakainya.
        /// </summary>
        static void BuildRinaController()
        {
            var walk = Clip("Strut Walking"); var angry = Clip("Angry"); var defeated = Clip("Defeated");
            if (walk == null || angry == null) throw new Exception("Klip animasi Rina (Strut Walking / Angry) tidak ditemukan. Impor FBX gagal?");
            var idle = First("Idle", "Standing Idle");
            var run = First("Running", "Run");
            var search = First("Searching", "Looking Around", "Look Around");
            var catching = First("Catching", "Catch", "Grab");
            var eating = First("Eating", "Eat");

            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Search", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Catch", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Angry", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Eat", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;

            BlendTree tree;
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out tree);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(idle != null ? idle : walk, 0f);
            tree.AddChild(walk, 1.3f);
            tree.AddChild(run != null ? run : walk, 3.8f);
            var ch = tree.children;
            if (idle == null) ch[0].timeScale = 0f;      // fallback: pose diam dari klip jalan
            if (run == null) ch[2].timeScale = 2.4f;     // fallback: klip jalan dipercepat
            tree.children = ch;
            sm.defaultState = loco;

            var sSearch = sm.AddState("Search"); sSearch.motion = search != null ? search : (idle != null ? idle : walk);
            if (search == null && idle == null) sSearch.speed = 0f;
            var tTo = loco.AddTransition(sSearch); tTo.hasExitTime = false; tTo.duration = 0.25f; tTo.AddCondition(AnimatorConditionMode.If, 0, "Search");
            var tBack = sSearch.AddTransition(loco); tBack.hasExitTime = false; tBack.duration = 0.25f; tBack.AddCondition(AnimatorConditionMode.IfNot, 0, "Search");

            AddAnyState(sm, "Catch", catching != null ? catching : angry, "Catch");
            AddAnyState(sm, "Angry", angry, "Angry");
            AddAnyState(sm, "Eat", eating != null ? eating : (defeated != null ? defeated : angry), "Eat");
            EditorUtility.SetDirty(ctrl);
            Debug.Log("[ProjectBuilder] Animator Rina dibuat. Klip fallback -> idle:" + (idle == null) + " run:" + (run == null) + " search:" + (search == null) + " catch:" + (catching == null) + " eat:" + (eating == null));
        }

        static void AddAnyState(AnimatorStateMachine sm, string name, AnimationClip clip, string trigger)
        {
            var st = sm.AddState(name); st.motion = clip;
            var t = sm.AddAnyStateTransition(st); t.hasExitTime = false; t.duration = 0.15f; t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0, trigger);
        }

        // ------------------------------------------------------------------ Intro & Menu
        static void BuildIntroScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeUICamera();
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.MakeCanvas("Canvas", 0);
            var bg = UIFactory.Img(canvas.transform, "Black", null, Color.black); UIFactory.Stretch(bg.rectTransform);
            var holder = UIFactory.R("Holder", canvas.transform); UIFactory.Stretch(holder);
            var cg = holder.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f;
            var img = UIFactory.Img(holder, "DeveloperIntro", UIFactory.Spr("Assets/Art/UI/developer_intro.jpg"), Color.white);
            UIFactory.Stretch(img.rectTransform);
            var arf = img.gameObject.AddComponent<AspectRatioFitter>(); arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent; arf.aspectRatio = 1536f / 864f;
            var ic = canvas.AddComponent<IntroController>(); ic.group = cg;
            EditorSceneManager.SaveScene(scene, ScenesDir + "Intro.unity");
        }

        static void MakeUICamera()
        {
            var cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.cullingMask = 0; cam.tag = "MainCamera";
        }

        static void BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeUICamera();
            UIFactory.EnsureEventSystem();
            var canvasGO = UIFactory.MakeCanvas("Canvas", 0);
            var root = canvasGO.transform;

            var bg = UIFactory.Img(root, "Background", UIFactory.Spr("Assets/Art/UI/menu_background.jpg"), Color.white);
            UIFactory.Stretch(bg.rectTransform);
            var arf = bg.gameObject.AddComponent<AspectRatioFitter>(); arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; arf.aspectRatio = 1536f / 864f;

            var safe = UIFactory.R("SafeArea", root); UIFactory.Stretch(safe); safe.gameObject.AddComponent<SafeAreaFitter>();

            var main = UIFactory.R("MainPanel", safe); UIFactory.Stretch(main);
            var logo = UIFactory.Img(main, "Logo", UIFactory.Spr("Assets/Art/UI/logo_malam_bersama_rina.png"), Color.white);
            UIFactory.Place(logo.rectTransform, UIFactory.TL, UIFactory.TL, UIFactory.TL, new Vector2(70, -50), new Vector2(780, 385));
            logo.preserveAspect = true;

            var play = UIFactory.MenuButton(main, "BtnPlay", "menu_play", new Vector2(110, -480), new Vector2(620, 74));
            var how = UIFactory.MenuButton(main, "BtnHowTo", "menu_howto", new Vector2(110, -560), new Vector2(620, 74));
            var set = UIFactory.MenuButton(main, "BtnSettings", "menu_settings", new Vector2(110, -640), new Vector2(620, 74));
            var lang = UIFactory.MenuButton(main, "BtnLanguage", "menu_language", new Vector2(110, -720), new Vector2(620, 74));
            var cred = UIFactory.MenuButton(main, "BtnCredits", "menu_credits", new Vector2(110, -800), new Vector2(620, 74));
            var quit = UIFactory.MenuButton(main, "BtnQuit", "menu_quit", new Vector2(110, -880), new Vector2(620, 74));
            var langLabel = lang.transform.Find("Label").GetComponent<Text>();
            UnityEngine.Object.DestroyImmediate(langLabel.GetComponent<LocalizedText>());   // diisi kode (BAHASA: INDONESIA)

            var ver = UIFactory.Txt(main, "Version", "", 24, TextAnchor.LowerRight, new Color(1, 1, 1, 0.8f), "version");
            UIFactory.Place(ver.rectTransform, UIFactory.BR, UIFactory.BR, UIFactory.BR, new Vector2(-30, 20), new Vector2(900, 50));

            Transform sc, hc, cc; Button b1, b2, b3;
            var settingsPanel = MakeDialog(safe, "Settings", "menu_settings", out sc, out b1);
            var howPanel = MakeDialog(safe, "HowTo", "howto_title", out hc, out b2);
            var credPanel = MakeDialog(safe, "Credits", "credits_title", out cc, out b3);

            var howText = UIFactory.Txt(hc, "Text", "", 32, TextAnchor.UpperLeft, Color.white, "howto_text", false, false);
            UIFactory.Place(howText.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(0, -10), new Vector2(1160, 540));
            var credText = UIFactory.Txt(cc, "Text", "", 44, TextAnchor.MiddleCenter, Color.white, "credits_text", false, false);
            UIFactory.Place(credText.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, Vector2.zero, new Vector2(1100, 400));

            var settingsLang = UIFactory.PanelButton(sc, "BtnLang", "", UIFactory.C, new Vector2(0, 170), new Vector2(760, 90), "...");
            var settingsLangLabel = settingsLang.transform.Find("Label").GetComponent<Text>();
            UnityEngine.Object.DestroyImmediate(settingsLangLabel.GetComponent<LocalizedText>());
            var sensT = UIFactory.Txt(sc, "SensLabel", "", 36, TextAnchor.MiddleLeft, Color.white, "settings_sens");
            UIFactory.Place(sensT.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(-250, 40), new Vector2(560, 60));
            var sens = UIFactory.MakeSlider(sc, "SensSlider", UIFactory.C, new Vector2(250, 40), new Vector2(520, 60));
            var volT = UIFactory.Txt(sc, "VolLabel", "", 36, TextAnchor.MiddleLeft, Color.white, "settings_volume");
            UIFactory.Place(volT.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, new Vector2(-250, -80), new Vector2(560, 60));
            var vol = UIFactory.MakeSlider(sc, "VolSlider", UIFactory.C, new Vector2(250, -80), new Vector2(520, 60));

            var mc = canvasGO.AddComponent<MainMenuController>();
            mc.mainPanel = main.gameObject; mc.settingsPanel = settingsPanel; mc.howtoPanel = howPanel; mc.creditsPanel = credPanel;
            mc.playBtn = play; mc.howtoBtn = how; mc.settingsBtn = set; mc.languageBtn = lang; mc.creditsBtn = cred; mc.quitBtn = quit;
            mc.backBtns = new[] { b1, b2, b3 };
            mc.sensSlider = sens; mc.volSlider = vol; mc.languageLabel = langLabel;
            mc.settingsLangBtn = settingsLang; mc.settingsLangLabel = settingsLangLabel;
            settingsPanel.SetActive(false); howPanel.SetActive(false); credPanel.SetActive(false);
            EditorSceneManager.SaveScene(scene, ScenesDir + "MainMenu.unity");
        }

        static GameObject MakeDialog(Transform safe, string name, string titleKey, out Transform content, out Button back)
        {
            var p = UIFactory.Img(safe, "Panel_" + name, UIFactory.Icon("panel"), new Color(0.04f, 0.03f, 0.05f, 0.94f), true);
            UIFactory.Place(p.rectTransform, UIFactory.C, UIFactory.C, UIFactory.C, Vector2.zero, new Vector2(1300, 800));
            var title = UIFactory.Txt(p.transform, "Title", "", 56, TextAnchor.MiddleCenter, new Color(0.95f, 0.2f, 0.15f), titleKey, true);
            UIFactory.Place(title.rectTransform, UIFactory.TC, UIFactory.TC, UIFactory.TC, new Vector2(0, -30), new Vector2(1100, 80));
            back = UIFactory.PanelButton(p.transform, "BtnBack", "back", UIFactory.BC, new Vector2(0, 40), new Vector2(380, 80));
            content = p.transform;
            return p.gameObject;
        }

        // ------------------------------------------------------------------ Player Settings
        public static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "MR. REZ STUDIO";
            PlayerSettings.productName = "Malam Bersama Rina V3";
            PlayerSettings.bundleVersion = "3.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.mrezstudio.malambersamarina");
            PlayerSettings.Android.bundleVersionCode = 300;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.SplashScreen.show = false;

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Icon/AppIcon.png");
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Application);
            else Debug.LogWarning("[ProjectBuilder] AppIcon.png tidak ditemukan");

            // kualitas: tanpa bayangan realtime berat, anti-aliasing ringan, vsync mati (dibatasi targetFrameRate=60)
            int old = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.shadows = ShadowQuality.Disable;
                QualitySettings.pixelLightCount = 4;
                QualitySettings.antiAliasing = 0;
                QualitySettings.vSyncCount = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                QualitySettings.skinWeights = SkinWeights.FourBones;
            }
            QualitySettings.SetQualityLevel(old, false);
        }
    }
}
