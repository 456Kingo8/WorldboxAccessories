using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>饰品编辑器条目按钮：参照 ActorTraitEditorButton。</summary>
    public class ActorAccessoryEditorButton : MonoBehaviour
    {
        internal ActorAccessoryEditor editor;
        internal AccessoryAsset asset;

        private Image _background;
        private TipButton _tip;

        private static int _lastClickFrame = -1;
        private static string _lastClickAsset;

        internal void Init(ActorAccessoryEditor pEditor, AccessoryAsset pAsset)
        {
            editor = pEditor;
            asset = pAsset;

            _background = GetComponent<Image>();
            if (_background == null)
            {
                _background = gameObject.AddComponent<Image>();
            }

            Sprite sprite = AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_BUTTON);
            if (sprite != null)
            {
                _background.sprite = sprite;
            }

            _background.raycastTarget = true;

            Button button = gameObject.AddComponent<Button>();
            button.targetGraphic = _background;
            button.onClick.AddListener(OnClick);

            if (!string.IsNullOrEmpty(asset.path_icon))
            {
                Sprite iconSprite = AccessoryUiCore.GetCustomSprite(asset.path_icon);
                if (iconSprite != null)
                {
                    GameObject iconGo = AccessoryUiCore.CreateUIObject("Icon", transform);
                    RectTransform rect = iconGo.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = new Vector2(3f, 3f);
                    rect.offsetMax = new Vector2(-3f, -3f);
                    Image icon = iconGo.AddComponent<Image>();
                    icon.sprite = iconSprite;
                    icon.raycastTarget = false;
                    icon.preserveAspect = true;
                }
            }

            _tip = gameObject.AddComponent<TipButton>();
            _tip.textOnClick = asset.name;
            _tip.textOnClickDescription = asset.description;
            _tip.text_description_2 = asset.type;

            RefreshState();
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
                _background.color = equipped
                    ? new Color(1f, 0.86f, 0.45f, 1f)
                    : new Color(0.55f, 0.58f, 0.66f, 1f);
            }
        }

        private void OnClick()
        {
            if (editor == null || editor.actor == null || asset == null)
            {
                return;
            }

            // 防止同一帧内旧按钮与重建后的新按钮同时收到点击，导致重复佩戴/卸下
            if (Time.frameCount == _lastClickFrame && _lastClickAsset == asset.id)
            {
                return;
            }

            _lastClickFrame = Time.frameCount;
            _lastClickAsset = asset.id;

            if (editor.actor.getAccessory(asset.id) != null)
            {
                editor.actor.removeAccessory(asset.id);
            }
            else
            {
                Accessory added = editor.actor.addAccessory(asset.id);
                if (added == null)
                {
                    ModLog.Warning("editor equip failed (asset=" + asset.id + ", actor=" + editor.actor.data.id + ")");
                }
            }

            editor.RefreshSlotsAndStates();
            ActorAccessoryEditor.RefreshAllEditors();
        }
    }
}
