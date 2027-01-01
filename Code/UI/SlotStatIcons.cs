using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    // 原版 showBaseStats 只写文字。仅在默认饰品提示里给栏位属性预留图标位置。
    internal sealed class SlotStatIcons : MonoBehaviour
    {
        private const string Indent = "    ";
        private readonly List<Image> _images = new List<Image>();
        private readonly List<int> _starts = new List<int>();
        private Text _field;
        private string _expectedText;

        internal static void Show(Text field, SlotStatIcons icons)
        {
            var positive = BaseStatsHelper._stats_container_positive;
            var negative = BaseStatsHelper._stats_container_negative;
            string text = field.text;
            int start = 0;
            for (int i = 0; i < positive.Count + negative.Count && start < text.Length; i++)
            {
                var row = i < positive.Count ? positive[i] : negative[i - positive.Count];
                if (row.asset is AccessorySlotStat stat && !stat.hidden)
                {
                    Sprite sprite = AccessoryUiCore.GetCustomSprite(stat.icon) ?? AccessoryUiCore.GetVanillaSprite(AccessorySlotStat.DefaultIcon);
                    if (sprite != null)
                    {
                        if (icons == null) icons = field.gameObject.AddComponent<SlotStatIcons>();
                        icons.Add(start, sprite);
                        text = text.Insert(start, Indent);
                    }
                }
                int end = text.IndexOf('\n', start);
                if (end < 0) break;
                start = end + 1;
            }

            if (icons == null || icons._starts.Count == 0) return;
            icons._field = field;
            icons._expectedText = field.text = text;
            icons.enabled = true;
        }

        private void Add(int start, Sprite sprite)
        {
            if (_images.Count == _starts.Count)
            {
                var go = AccessoryUiCore.CreateUIObject("AccessorySlotStatIcon", transform);
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                Image image = go.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.enabled = false;
                _images.Add(image);
            }
            _images[_starts.Count].sprite = sprite;
            _starts.Add(start);
        }

        private void OnEnable() => Canvas.willRenderCanvases += Align;

        private void OnDisable()
        {
            Canvas.willRenderCanvases -= Align;
            Clear();
        }

        internal void Clear()
        {
            for (int i = 0; i < _starts.Count; i++) _images[i].enabled = false;
            _starts.Clear();
            _expectedText = null;
        }

        private void Align()
        {
            // 共用预制体切换到其他提示时，不能留下上一件饰品的图标。
            if (_field == null || _field.text != _expectedText)
            {
                enabled = false;
                return;
            }

            // 布局完成后按实际字符位置定位，前面的属性换行也不改变对应关系。
            var generator = _field.cachedTextGenerator;
            var chars = generator.characters;
            var lines = generator.lines;
            float scale = _field.pixelsPerUnit;
            int line = 0;
            for (int i = 0; i < _starts.Count; i++)
            {
                int start = _starts[i];
                Image image = _images[i];
                image.enabled = lines.Count > 0 && start + Indent.Length < chars.Count;
                if (!image.enabled) continue;
                while (line + 1 < lines.Count && lines[line + 1].startCharIdx <= start) line++;
                float x = chars[start].cursorPos.x;
                float width = chars[start + Indent.Length].cursorPos.x - x;
                float size = Mathf.Max(0f, Mathf.Min(width, lines[line].height) / scale - 1f);
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = _field.rectTransform.pivot;
                rect.sizeDelta = Vector2.one * size;
                rect.anchoredPosition = new Vector2(x + width * 0.5f, lines[line].topY - lines[line].height * 0.5f) / scale;
            }
        }
    }
}
