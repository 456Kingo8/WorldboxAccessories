using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>UI 基础工具：全部复用原版资源与本地化组件。</summary>
    internal static class AccessoryUiCore
    {
        internal const string SPRITE_WINDOW_BG = "ui/special/windowInnerSliced";
        internal const string SPRITE_BUTTON = "ui/special/button";

        private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> _pathCache = new Dictionary<string, Sprite>();

        internal static Font GetFont()
        {
            return Font.CreateDynamicFontFromOSFont("Arial", 14);
        }

        internal static Sprite GetVanillaSprite(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (_spriteCache.TryGetValue(path, out Sprite cached))
            {
                return cached;
            }

            Sprite sprite = null;
            try
            {
                sprite = SpriteTextureLoader.getSprite(path);
            }
            catch
            {
                sprite = null;
            }

            _spriteCache[path] = sprite;
            return sprite;
        }

        /// <summary>加载其他模组提供的自定义素材；失败返回 null（调用方回退原版）。</summary>
        internal static Sprite GetCustomSprite(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (_pathCache.TryGetValue(path, out Sprite cached))
            {
                return cached;
            }

            Sprite sprite = null;
            try
            {
                sprite = SpriteTextureLoader.getSprite(path);
            }
            catch
            {
                sprite = null;
            }

            _pathCache[path] = sprite;
            return sprite;
        }

        internal static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI layer
            go.transform.SetParent(parent, false);
            return go;
        }

        internal static Image AddBorder(Transform parent, AccessoryAsset asset)
        {
            Sprite sprite = GetCustomSprite(asset?.path_border);
            if (sprite == null)
            {
                return null;
            }

            Image border = CreateUIObject("Border", parent).AddComponent<Image>();
            RectTransform rect = border.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            border.sprite = sprite;
            border.raycastTarget = false;
            return border;
        }

        internal static Image AddImage(GameObject go, string spritePath, Color color)
        {
            Image image = go.GetComponent<Image>();
            if (image == null)
            {
                image = go.AddComponent<Image>();
            }

            Sprite sprite = GetVanillaSprite(spritePath);
            if (sprite != null)
            {
                image.sprite = sprite;
            }

            image.color = color;
            image.raycastTarget = true;
            return image;
        }

        internal static LocalizedText CreateText(Transform parent, string name, string key, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject go = CreateUIObject(name, parent);
            Text text = go.AddComponent<Text>();
            text.font = GetFont();
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            LocalizedText loc = go.AddComponent<LocalizedText>();
            loc.text = text;
            loc.key = key;
            loc.setKeyAndUpdate(key);
            return loc;
        }

        internal static Button CreateButton(Transform parent, string name, string key, string spritePath, int fontSize, System.Action onClick)
        {
            GameObject go = CreateUIObject(name, parent);
            Image image = AddImage(go, spritePath, Color.white);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            LocalizedText label = CreateText(go.transform, "Label", key, fontSize, TextAnchor.MiddleCenter, Color.white);
            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            return button;
        }

        /// <summary>格式化 base_stats 为 tooltip 文本（每行 "属性 +数值"）。</summary>
        internal static string FormatBaseStats(AccessoryAsset asset)
        {
            if (asset == null || asset.base_stats == null)
            {
                return "";
            }

            List<BaseStatsContainer> list = asset.base_stats.getList();
            if (list == null || list.Count == 0)
            {
                return "";
            }

            string text = "";
            for (int i = 0; i < list.Count; i++)
            {
                BaseStatsContainer stat = list[i];
                if (stat == null || string.IsNullOrEmpty(stat.id))
                {
                    continue;
                }

                if (text.Length > 0)
                {
                    text += "\n";
                }

                text += stat.id + " +" + stat.value;
            }

            return text;
        }

        internal static Color ParseColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex))
            {
                return fallback;
            }

            if (ColorUtility.TryParseHtmlString(hex, out Color color))
            {
                return color;
            }

            return fallback;
        }

        internal static LayoutElement SetLayoutElement(GameObject go, float preferredWidth, float preferredHeight)
        {
            LayoutElement element = go.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = go.AddComponent<LayoutElement>();
            }

            element.preferredWidth = preferredWidth;
            element.preferredHeight = preferredHeight;
            element.minWidth = preferredWidth;
            element.minHeight = preferredHeight;
            return element;
        }

        internal static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Object.Destroy(parent.GetChild(i).gameObject);
            }
        }

        private static Sprite _windowBackgroundSprite;
        private static bool _windowBackgroundResolved;

        /// <summary>从原版人物窗口的 Background 节点提取背景贴图（供编辑器浮窗复用原版背景）。</summary>
        internal static Sprite FindWindowBackgroundSprite(UnitWindow window)
        {
            if (_windowBackgroundResolved)
            {
                return _windowBackgroundSprite;
            }

            if (window == null)
            {
                return null;
            }

            Transform background = window.transform.Find("Background");
            if (background != null)
            {
                Image[] images = background.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < images.Length; i++)
                {
                    Image img = images[i];
                    if (img != null && img.sprite != null && img.rectTransform.rect.width > 60f)
                    {
                        _windowBackgroundSprite = img.sprite;
                        _windowBackgroundResolved = true;
                        return _windowBackgroundSprite;
                    }
                }
            }

            Image[] allImages = window.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < allImages.Length; i++)
            {
                Image img = allImages[i];
                if (img != null && img.sprite != null && img.rectTransform != null && img.rectTransform.rect.width > 120f)
                {
                    _windowBackgroundSprite = img.sprite;
                    _windowBackgroundResolved = true;
                    return _windowBackgroundSprite;
                }
            }

            _windowBackgroundResolved = true;
            _windowBackgroundSprite = GetVanillaSprite(SPRITE_WINDOW_BG);
            return _windowBackgroundSprite;
        }
    }
}
