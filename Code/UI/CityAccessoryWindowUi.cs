using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 城市窗口“库存”页签中的饰品仓库展示：在 content_inventory 下克隆原版装备分组
    /// （content_rings）的布局结构，创建 content_accessories 分组并渲染仓库内饰品。
    /// </summary>
    internal static class CityAccessoryWindowUi
    {
        internal static void AttachOrRefresh(CityWindow window)
        {
            if (window == null)
            {
                return;
            }

            try
            {
                City city = window.getMetaObject();
                if (city == null)
                {
                    return;
                }

                Transform content = window.transform.Find("Background/Scroll View/Viewport/Content/content_inventory");
                if (content == null)
                {
                    return;
                }

                Transform existing = content.Find("content_accessories");
                CityAccessoryWarehouseSection section;
                if (existing == null)
                {
                    Transform template = FindTemplateSection(content);
                    if (template == null)
                    {
                        return;
                    }

                    UiCityEquipment templateUi = template.GetComponent<UiCityEquipment>();
                    EquipmentButton prefabButton = templateUi != null ? templateUi._prefab_equipment : null;

                    GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, content, false);
                    clone.name = "content_accessories";

                    // 移除克隆出的原版装备分组组件，避免其按原版装备列表重复生成按钮
                    UiCityEquipment clonedUi = clone.GetComponent<UiCityEquipment>();
                    if (clonedUi != null)
                    {
                        UnityEngine.Object.Destroy(clonedUi);
                    }

                    // 仅保留标题节点，其余占位/动态按钮清空，稍后由本模组填充
                    for (int i = clone.transform.childCount - 1; i >= 0; i--)
                    {
                        Transform child = clone.transform.GetChild(i);
                        if (child != null && child.name != "Title")
                        {
                            UnityEngine.Object.Destroy(child.gameObject);
                        }
                    }

                    Transform title = clone.transform.Find("Title");
                    if (title != null)
                    {
                        LocalizedText localized = title.GetComponent<LocalizedText>();
                        if (localized == null)
                        {
                            localized = title.GetComponentInChildren<LocalizedText>(true);
                        }

                        if (localized != null)
                        {
                            localized.setKeyAndUpdate("accessory.city.warehouse");
                        }
                        else
                        {
                            Text text = title.GetComponentInChildren<Text>(true);
                            if (text != null)
                            {
                                text.text = LocalizedTextManager.getText("accessory.city.warehouse", text, false);
                            }
                        }
                    }

                    clone.transform.SetSiblingIndex(template.GetSiblingIndex() + 1);
                    clone.SetActive(true);

                    section = clone.AddComponent<CityAccessoryWarehouseSection>();
                    section.buttonTemplate = prefabButton;
                    section.city = city;
                    section.Refresh();
                }
                else
                {
                    section = existing.GetComponent<CityAccessoryWarehouseSection>();
                    if (section == null)
                    {
                        section = existing.gameObject.AddComponent<CityAccessoryWarehouseSection>();
                        UiCityEquipment leftover = existing.GetComponent<UiCityEquipment>();
                        if (leftover != null)
                        {
                            UnityEngine.Object.Destroy(leftover);
                        }
                    }

                    section.city = city;
                    section.Refresh();
                }
            }
            catch (Exception e)
            {
                ModLog.Error("city accessory UI attach failed: " + e);
            }
        }

        internal static void RefreshForCity(City city)
        {
            if (city == null)
            {
                return;
            }

            try
            {
                List<CityAccessoryWarehouseSection> sections = CityAccessoryWarehouseSection.ActiveSections;
                for (int i = sections.Count - 1; i >= 0; i--)
                {
                    CityAccessoryWarehouseSection section = sections[i];
                    if (section == null)
                    {
                        sections.RemoveAt(i);
                        continue;
                    }

                    if (section.city == city)
                    {
                        section.Refresh();
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Error("city accessory UI refresh failed: " + e);
            }
        }

        private static Transform FindTemplateSection(Transform content)
        {
            string[] candidates = { "content_rings", "content_amulets", "content_weapons", "content_armor" };
            for (int i = 0; i < candidates.Length; i++)
            {
                Transform t = content.Find(candidates[i]);
                if (t != null)
                {
                    return t;
                }
            }

            for (int i = 0; i < content.childCount; i++)
            {
                Transform child = content.GetChild(i);
                if (child != null && child.name.StartsWith("content_") && child.GetComponent<UiCityEquipment>() != null)
                {
                    return child;
                }
            }

            return null;
        }
    }

    /// <summary>城市饰品仓库分组：在库存页签中按原版装备按钮样式显示仓库内存储的饰品。</summary>
    public class CityAccessoryWarehouseSection : MonoBehaviour
    {
        internal static readonly List<CityAccessoryWarehouseSection> ActiveSections = new List<CityAccessoryWarehouseSection>();

        internal City city;
        internal EquipmentButton buttonTemplate;

        private readonly List<GameObject> _buttons = new List<GameObject>();

        private void Awake()
        {
            if (!ActiveSections.Contains(this))
            {
                ActiveSections.Add(this);
            }
        }

        private void OnEnable()
        {
            if (city != null)
            {
                Refresh();
            }
        }

        private void OnDestroy()
        {
            ActiveSections.Remove(this);
        }

        internal void Refresh()
        {
            try
            {
                ClearButtons();
                if (city == null)
                {
                    return;
                }

                List<StoredAccessory> stored = CityAccessoryStorage.GetAccessories(city);
                for (int i = 0; i < stored.Count; i++)
                {
                    StoredAccessory item = stored[i];
                    AccessoryAsset asset = AccessoryAssetLibrary.instance.get(item.asset_id);
                    if (asset == null)
                    {
                        continue;
                    }

                    int sameCount = 0;
                    for (int j = 0; j < stored.Count; j++)
                    {
                        if (stored[j].asset_id == item.asset_id)
                        {
                            sameCount++;
                        }
                    }

                    CreateButton(item, asset, sameCount);
                }
            }
            catch (Exception e)
            {
                ModLog.Error("city accessory section refresh failed: " + e);
            }
        }

        private void ClearButtons()
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i] != null)
                {
                    _buttons[i].SetActive(false);
                    UnityEngine.Object.Destroy(_buttons[i]);
                }
            }

            _buttons.Clear();
        }

        private void CreateButton(StoredAccessory item, AccessoryAsset asset, int storedCount)
        {
            GameObject go;
            Image iconImage = null;
            Sprite fallbackSprite = null;

            if (buttonTemplate != null)
            {
                go = UnityEngine.Object.Instantiate(buttonTemplate.gameObject, transform, false);
                go.name = "AccessoryButton_" + item.uid;
                go.SetActive(true);

                EquipmentButton equipmentButton = go.GetComponent<EquipmentButton>();
                if (equipmentButton != null)
                {
                    iconImage = equipmentButton.image;
                    if (iconImage != null)
                    {
                        fallbackSprite = iconImage.sprite;
                    }

                    if (equipmentButton._favorited_icon != null)
                    {
                        equipmentButton._favorited_icon.gameObject.SetActive(false);
                    }

                    if (equipmentButton.locked_bg != null)
                    {
                        equipmentButton.locked_bg.gameObject.SetActive(false);
                    }

                    if (equipmentButton._outline != null)
                    {
                        equipmentButton._outline.gameObject.SetActive(false);
                    }

                    UnityEngine.Object.Destroy(equipmentButton);
                }
            }
            else
            {
                go = AccessoryUiCore.CreateUIObject("AccessoryButton_" + item.uid, transform);
                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(30f, 30f);
                iconImage = go.AddComponent<Image>();
            }

            if (iconImage == null)
            {
                iconImage = go.GetComponentInChildren<Image>(true);
            }

            Sprite sprite = !string.IsNullOrEmpty(asset.path_icon) ? AccessoryUiCore.GetCustomSprite(asset.path_icon) : null;
            if (sprite == null)
            {
                sprite = fallbackSprite != null ? fallbackSprite : AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_BUTTON);
            }

            if (iconImage != null && sprite != null)
            {
                iconImage.sprite = sprite;
                iconImage.color = Color.white;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = true;
            }

            // 清理原版物品按钮的提示与点击，绑定本模组饰品 tooltip
            TipButton oldTip = go.GetComponent<TipButton>();
            if (oldTip != null)
            {
                oldTip.enabled = false;
                UnityEngine.Object.Destroy(oldTip);
            }

            Button button = go.GetComponent<Button>();
            if (button == null)
            {
                button = go.AddComponent<Button>();
                button.targetGraphic = iconImage;
            }

            button.onClick.RemoveAllListeners();

            int durability = asset.durability <= 0 ? -1 : item.durability;
            AccessoryAsset tipAsset = asset;
            GameObject tipHost = go;
            TipButton tip = go.AddComponent<TipButton>();
            tip.hoverAction = () => AccessoryTooltips.ShowFor(tipHost, tipAsset, durability, storedCount);

            _buttons.Add(go);
        }
    }
}
