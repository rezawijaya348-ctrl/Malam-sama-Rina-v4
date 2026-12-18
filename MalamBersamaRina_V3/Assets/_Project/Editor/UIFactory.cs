using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MRezStudio.EditorTools
{
    /// <summary>Pembuat elemen uGUI via kode (dipakai ProjectBuilder).</summary>
    public static class UIFactory
    {
        public static Font F { get { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } }
        public static Sprite Spr(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogError("[UIFactory] sprite tidak ditemukan: " + path);
            return s;
        }
        public static Sprite Icon(string n) { return Spr("Assets/Art/Icons/" + n + ".png"); }

        public static GameObject MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var cs = go.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; cs.matchWidthOrHeight = 0.5f;
            return go;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        public static RectTransform R(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
        }

        // anchor helpers
        public static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), BL = new Vector2(0, 0), BR = new Vector2(1, 0), TC = new Vector2(0.5f, 1), C = new Vector2(0.5f, 0.5f), BC = new Vector2(0.5f, 0);

        public static Image Img(Transform parent, string name, Sprite s, Color col, bool raycast = false)
        {
            var rt = R(name, parent);
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = s; i.color = col; i.raycastTarget = raycast;
            if (s != null && name.StartsWith("Panel")) i.type = Image.Type.Sliced;
            return i;
        }

        public static Text Txt(Transform parent, string name, string text, int size, TextAnchor anchor, Color col, string locKey = null, bool upper = false, bool outline = true)
        {
            var rt = R(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = F; t.fontSize = size; t.alignment = anchor; t.color = col; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = locKey != null ? (upper ? Loc.T(locKey).ToUpperInvariant() : Loc.T(locKey)) : text;
            if (locKey != null) { var lt = rt.gameObject.AddComponent<LocalizedText>(); lt.key = locKey; lt.upper = upper; }
            if (outline) { var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2); }
            return t;
        }

        /// <summary>Tombol menu bergaya referensi: teks putih rata kiri tanpa kotak.</summary>
        public static Button MenuButton(Transform parent, string name, string locKey, Vector2 pos, Vector2 size)
        {
            var rt = R(name, parent);
            Place(rt, TL, TL, TL, pos, size);
            var bg = rt.gameObject.AddComponent<Image>(); bg.color = new Color(0, 0, 0, 0.001f);
            var b = rt.gameObject.AddComponent<Button>();
            var t = Txt(rt, "Label", "", 40, TextAnchor.MiddleLeft, new Color(0.93f, 0.93f, 0.93f), locKey, true);
            Stretch(t.rectTransform); t.rectTransform.offsetMin = new Vector2(40, 0);
            var arrow = Txt(rt, "Arrow", ">", 40, TextAnchor.MiddleLeft, new Color(1f, 0.25f, 0.2f)); Stretch(arrow.rectTransform);
            arrow.rectTransform.offsetMin = new Vector2(0, 0);
            b.targetGraphic = t;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1f, 0.35f, 0.3f); cb.pressedColor = new Color(1f, 0.15f, 0.1f); cb.selectedColor = Color.white; b.colors = cb;
            return b;
        }

        public static Button PanelButton(Transform parent, string name, string locKey, Vector2 anchor, Vector2 pos, Vector2 size, string rawText = null)
        {
            var rt = R(name, parent);
            Place(rt, anchor, anchor, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = Icon("panel"); img.type = Image.Type.Sliced; img.color = new Color(0.45f, 0.04f, 0.04f, 0.95f);
            var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.highlightedColor = new Color(1.2f, 0.7f, 0.7f); cb.pressedColor = new Color(0.7f, 0.4f, 0.4f); b.colors = cb;
            var t = Txt(rt, "Label", rawText ?? "", 38, TextAnchor.MiddleCenter, Color.white, rawText == null ? locKey : null, rawText == null);
            Stretch(t.rectTransform);
            return b;
        }

        public static Slider MakeSlider(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var root = R(name, parent); Place(root, anchor, anchor, anchor, pos, size);
            var bg = Img(root, "Background", null, new Color(1, 1, 1, 0.18f), true);
            var bgr = bg.rectTransform; bgr.anchorMin = new Vector2(0, 0.4f); bgr.anchorMax = new Vector2(1, 0.6f); bgr.offsetMin = bgr.offsetMax = Vector2.zero;
            var fillArea = R("Fill Area", root); fillArea.anchorMin = new Vector2(0, 0.4f); fillArea.anchorMax = new Vector2(1, 0.6f); fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
            var fill = Img(fillArea, "Fill", null, new Color(0.85f, 0.1f, 0.1f, 1f)); fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var slideArea = R("Handle Slide Area", root); Stretch(slideArea); slideArea.offsetMin = new Vector2(20, 0); slideArea.offsetMax = new Vector2(-20, 0);
            var handle = Img(slideArea, "Handle", Icon("joy_knob"), Color.white, true); handle.rectTransform.sizeDelta = new Vector2(48, 48);
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle; s.direction = Slider.Direction.LeftToRight;
            return s;
        }

        public static Image Circle(Transform parent, string name, Vector2 anchor, Vector2 pos, float size, string icon, string locKey, TouchButton.Kind kind)
        {
            var img = Img(parent, name, Icon("btn_circle"), Color.white, true);
            Place(img.rectTransform, anchor, anchor, anchor, pos, new Vector2(size, size));
            var tb = img.gameObject.AddComponent<TouchButton>(); tb.kind = kind; tb.visual = img;
            var ic = Img(img.transform, "Icon", Icon(icon), Color.white); Place(ic.rectTransform, C, C, C, new Vector2(0, size * 0.07f), new Vector2(size * 0.52f, size * 0.52f));
            var l = Txt(img.transform, "Label", "", Mathf.RoundToInt(size * 0.14f), TextAnchor.LowerCenter, Color.white, locKey, true);
            Place(l.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, size * 0.06f), new Vector2(0, size * 0.25f));
            return img;
        }
    }
}
