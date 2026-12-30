using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>饰品编辑器条目按钮：参照 ActorTraitEditorButton。</summary>
    public class ActorAccessoryEditorButton : MonoBehaviour, IPointerClickHandler
    {
        internal ActorAccessoryEditor editor;
        internal AccessoryAsset asset;

        private Image _background;
        private Image _iconImage;
        private Image _selectedIcon;
        private Image[] _selectedBorderLines;
        private IconOutline _outline;
        private TipButton _tip;

        private static bool _processing;

        internal void Init(ActorAccessoryEditor pEditor, AccessoryAsset pAsset)
        {
            editor = pEditor;
            asset = pAsset;

            _background = GetComponent<Image>();
            if (_background == null)
            {
                _background = gameObject.AddComponent<Image>();
            }

            // 不再使用槽位背景，直接显示饰品贴图
            _background.sprite = null;
            _background.color = new Color(0f, 0f, 0f, 0f);
            _background.raycastTarget = true;

            Button button = gameObject.AddComponent<Button>();
            button.targetGraphic = _background;
            button.onClick.AddListener(OnLeftClick);

            // 选中边框线：仅绘制外圈 1px 边线（不再使用绿色填充背景）
            GameObject selectedGo = AccessoryUiCore.CreateUIObject("SelectedIcon", transform);
            RectTransform selectedRect = selectedGo.GetComponent<RectTransform>();
            selectedRect.anchorMin = Vector2.zero;
            selectedRect.anchorMax = Vector2.one;
            selectedRect.offsetMin = Vector2.zero;
            selectedRect.offsetMax = Vector2.zero;
            _selectedIcon = selectedGo.AddComponent<Image>();
            _selectedIcon.color = new Color(0f, 0f, 0f, 0f);
            _selectedIcon.raycastTarget = false;
            _selectedBorderLines = new Image[4];
            _selectedBorderLines[0] = CreateBorderLine(selectedGo.transform, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), new Vector2(0f, 0f));
            _selectedBorderLines[1] = CreateBorderLine(selectedGo.transform, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f));
            _selectedBorderLines[2] = CreateBorderLine(selectedGo.transform, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f));
            _selectedBorderLines[3] = CreateBorderLine(selectedGo.transform, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 0f), new Vector2(0f, 0f));
            selectedGo.SetActive(false);

            Image iconImage = null;
            if (!string.IsNullOrEmpty(asset.path_icon))
            {
                Sprite iconSprite = AccessoryUiCore.GetCustomSprite(asset.path_icon);
                if (iconSprite != null)
                {
                    GameObject iconGo = AccessoryUiCore.CreateUIObject("Icon", transform);
                    RectTransform rect = iconGo.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = new Vector2(2f, 2f);
                    rect.offsetMax = new Vector2(-2f, -2f);
                    iconImage = iconGo.AddComponent<Image>();
                    iconImage.sprite = iconSprite;
                    iconImage.raycastTarget = false;
                    iconImage.preserveAspect = true;
                }
            }

            _iconImage = iconImage;

            // 第二层边框：原版 IconOutline 生成的图标轮廓（置于图标与 SelectedIcon 之间，18×18）
            if (iconImage != null)
            {
                GameObject outlineGo = AccessoryUiCore.CreateUIObject("Outline", transform);
                RectTransform outlineRect = outlineGo.GetComponent<RectTransform>();
                outlineRect.anchorMin = Vector2.zero;
                outlineRect.anchorMax = Vector2.one;
                outlineRect.offsetMin = new Vector2(1f, 1f);
                outlineRect.offsetMax = new Vector2(-1f, -1f);
                Image outlineImage = outlineGo.AddComponent<Image>();
                outlineImage.raycastTarget = false;
                _outline = outlineGo.AddComponent<IconOutline>();
                _outline.parent_image = iconImage;
                FadeInOutAnimation fade = outlineGo.GetComponent<FadeInOutAnimation>();
                if (fade != null)
                {
                    UnityEngine.Object.Destroy(fade);
                }

                outlineGo.transform.SetSiblingIndex(iconImage.transform.GetSiblingIndex());
                outlineGo.SetActive(false);
            }

            if (GetComponent<CanvasGroup>() == null)
            {
                gameObject.AddComponent<CanvasGroup>();
            }

            _tip = gameObject.AddComponent<TipButton>();
            AccessoryAsset tipAsset = asset;
            GameObject tipHost = gameObject;
            _tip.hoverAction = () =>
            {
                int current = -1;
                if (editor != null && editor.actor != null)
                {
                    Accessory worn = editor.actor.getAccessory(tipAsset.id);
                    if (worn != null && !worn.is_infinite_durability)
                    {
                        current = worn.durability;
                    }
                }

                int wornCount = 0;
                if (editor != null && editor.actor != null)
                {
                    IReadOnlyList<Accessory> wornList = editor.actor.getAccessories(tipAsset.type);
                    for (int wi = 0; wi < wornList.Count; wi++)
                    {
                        if (wornList[wi].asset != null && wornList[wi].asset.id == tipAsset.id)
                        {
                            wornCount++;
                        }
                    }
                }

                AccessoryTooltips.ShowFor(tipHost, tipAsset, current, wornCount);
            };

            RefreshState();
        }

        private static Image CreateBorderLine(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = AccessoryUiCore.CreateUIObject(name, parent);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            Image img = go.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        internal void RefreshState()
        {
            if (editor == null || editor.actor == null || asset == null)
            {
                return;
            }

            bool equipped = editor.actor.getAccessory(asset.id) != null;
            if (_background != null)
            {
                _background.color = new Color(0f, 0f, 0f, 0f);
            }

            // 与原版 trait_editor 一致：未选中图标 0.7 灰，选中/已佩戴白色
            if (_iconImage != null)
            {
                _iconImage.color = equipped ? Color.white : new Color(0.7f, 0.7f, 0.7f, 1f);
            }

            // 第二层边框：IconOutline 轮廓（稀有度颜色）
            if (_outline != null)
            {
                if (equipped)
                {
                    RarityAsset rarityAsset = RarityExtensions.getAsset(asset.rarity);
                    if (rarityAsset != null && rarityAsset.color_container != null)
                    {
                        _outline.show(rarityAsset.color_container);
                    }
                    else
                    {
                        _outline.gameObject.SetActive(true);
                    }

                    // 原版特质图标带透明边，IconOutline 只有部分像素叠加；不透明图标会使轮廓 alpha 过高，
                    // 这里统一降低透明度以接近原版 trait 的 IconOutline 观感
                    if (_outline._image != null)
                    {
                        Color oc = _outline._image.color;
                        oc.a = 0.45f;
                        _outline._image.color = oc;
                    }

                    FadeInOutAnimation fade = _outline.GetComponent<FadeInOutAnimation>();
                    if (fade != null && fade.enabled)
                    {
                        fade.enabled = false;
                    }
                }
                else
                {
                    _outline.gameObject.SetActive(false);
                }
            }

            // 外层边框线：选中/已佩戴时显示 1px 边线
            if (_selectedIcon != null)
            {
                _selectedIcon.gameObject.SetActive(equipped);
                if (equipped && _selectedBorderLines != null)
                {
                    Color selectorColor = ColorStyleLibrary.m != null
                        ? ColorStyleLibrary.m.getSelectorColor()
                        : new Color(1f, 0.9f, 0.5f, 1f);
                    selectorColor.a = 1f;
                    for (int i = 0; i < _selectedBorderLines.Length; i++)
                    {
                        if (_selectedBorderLines[i] != null)
                        {
                            _selectedBorderLines[i].color = selectorColor;
                        }
                    }
                }
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                RightClick();
            }
        }

        private void OnLeftClick()
        {
            if (editor == null || editor.actor == null || asset == null)
            {
                return;
            }

            if (_processing)
            {
                return;
            }

            _processing = true;
            try
            {
                // 左键：尝试佩戴一个该饰品（受槽位与最大重复佩戴数量限制）
                Accessory added = editor.actor.addAccessory(asset.id);
                if (added == null)
                {
                    ModLog.Warning("editor equip failed (asset=" + asset.id + ", actor=" + editor.actor.data.id + ")");
                }

            }
            finally
            {
                _processing = false;
            }
        }

        private static Accessory FindRightmostWorn(Actor actor, AccessoryAsset asset)
        {
            if (actor == null || asset == null)
            {
                return null;
            }

            IReadOnlyList<Accessory> worn = actor.getAccessories(asset.type);
            Accessory result = null;
            for (int i = 0; i < worn.Count; i++)
            {
                Accessory acc = worn[i];
                if (acc.asset == null || acc.asset.id != asset.id)
                {
                    continue;
                }

                if (result == null || acc.slot > result.slot || (acc.slot == result.slot && acc.uid > result.uid))
                {
                    result = acc;
                }
            }

            return result;
        }

        private void RightClick()
        {
            if (editor == null || editor.actor == null || asset == null)
            {
                return;
            }

            if (_processing)
            {
                return;
            }

            _processing = true;
            try
            {
                // 右键：尝试取消佩戴一个该饰品（从右向左：优先移除槽位最靠右的实例）
                Accessory target = FindRightmostWorn(editor.actor, asset);
                if (target != null)
                {
                    editor.actor.removeAccessory(target);
                }

            }
            finally
            {
                _processing = false;
            }
        }
    }
}
