using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品 tooltip：注册独立 tooltip 类型，复用原版 traits 的 tooltip 预制体与渲染格式
    /// （名称/稀有度着色、图标、星级、描述、底部说明与 BaseStats 数值栏）。
    /// </summary>
    internal static class AccessoryTooltips
    {
        internal const string TOOLTIP_TYPE = "accessory";
        private const string DATA_KEY = "accessory_asset_id";

        internal static void Initialize()
        {
            if (AssetManager.tooltips == null)
            {
                return;
            }

            if (AssetManager.tooltips.get(TOOLTIP_TYPE) != null)
            {
                return;
            }

            TooltipAsset asset = new TooltipAsset
            {
                id = TOOLTIP_TYPE,
                prefab_id = "tooltips/tooltip_trait",
                color = "#FFFFFF",
                callback = new TooltipShowAction(Show)
            };
            AssetManager.tooltips.add(asset);
        }

        internal static void ShowFor(GameObject pHost, AccessoryAsset pAsset)
        {
            if (pHost == null || pAsset == null)
            {
                return;
            }

            TooltipData data = new TooltipData();
            if (data.custom_data_string == null)
            {
                data.custom_data_string = new CustomDataContainer<string>();
            }

            if (data.custom_data_string.dict == null)
            {
                data.custom_data_string.dict = new System.Collections.Generic.Dictionary<string, string>();
            }

            data.custom_data_string.dict[DATA_KEY] = pAsset.id;
            Tooltip.show(pHost, TOOLTIP_TYPE, data);
        }

        private static void Show(Tooltip pTooltip, string pType, TooltipData pData)
        {
            if (pTooltip == null || pData == null || pData.custom_data_string == null || pData.custom_data_string.dict == null)
            {
                return;
            }

            string assetId;
            if (!pData.custom_data_string.dict.TryGetValue(DATA_KEY, out assetId))
            {
                return;
            }

            AccessoryAsset asset = AccessoryAssetLibrary.instance.get(assetId);
            if (asset == null)
            {
                return;
            }

            Rarity rarity = asset.rarity;
            Color rarityColor = RarityExtensions.getRarityColor(rarity);
            Transform root = pTooltip.transform;

            // 名称（按稀有度着色）
            pTooltip.name.text = LocalizedTextManager.getText(asset.name, pTooltip.name, false);
            pTooltip.name.color = rarityColor;

            // 稀有度文字与星级
            Transform rarityTextTransform = root.Find("Icon and Info/Background/Rarity Type/Rarity Text");
            if (rarityTextTransform != null)
            {
                Text rarityText = rarityTextTransform.GetComponent<Text>();
                if (rarityText != null)
                {
                    RarityAsset rarityAsset = RarityExtensions.getAsset(rarity);
                    rarityText.text = LocalizedTextManager.getText(rarityAsset != null ? rarityAsset.getLocaleID() : "", rarityText, false);
                    rarityText.color = rarityColor;
                }
            }

            Transform starsTransform = root.Find("Icon and Info/Background/Rarity Type/Rarity Stars");
            if (starsTransform != null)
            {
                int level = (int)rarity;
                for (int i = 0; i < starsTransform.childCount; i++)
                {
                    Image star = starsTransform.GetChild(i).GetComponent<Image>();
                    if (star == null)
                    {
                        continue;
                    }

                    star.color = i <= level ? rarityColor : new Color(0.19f, 0.19f, 0.19f, 1f);
                }
            }

            // 图标与传说背景
            Transform iconTransform = root.Find("Icon and Info/IconBG/Icon");
            if (iconTransform != null)
            {
                Image iconImage = iconTransform.GetComponent<Image>();
                if (iconImage != null)
                {
                    Sprite sprite = AccessoryUiCore.GetCustomSprite(asset.path_icon);
                    if (sprite != null)
                    {
                        iconImage.sprite = sprite;
                        iconImage.color = Color.white;
                    }
                }
            }

            Transform legendaryTransform = root.Find("Icon and Info/IconBG/LegendaryBG");
            if (legendaryTransform != null)
            {
                legendaryTransform.gameObject.SetActive(rarity == Rarity.R3_Legendary);
            }

            // 图标右侧文字：显示饰品类型名
            Transform iconedTransform = root.Find("Icon and Info/Background/IconedText");
            if (iconedTransform != null)
            {
                Text iconedText = iconedTransform.GetComponent<Text>();
                if (iconedText != null)
                {
                    AccessoryTypeAsset typeAsset = AccessoryTypeAssetLibrary.instance.get(asset.type);
                    iconedText.text = typeAsset != null ? LocalizedTextManager.getText(typeAsset.name, iconedText, false) : "";
                }
            }

            // 描述与底部说明
            string description = LocalizedTextManager.getText(asset.description, pTooltip.description, false);
            pTooltip.setDescription(description, "#FFFFFF");

            string extra = "";
            AccessoryTypeAsset type = AccessoryTypeAssetLibrary.instance.get(asset.type);
            if (type != null)
            {
                extra = LocalizedTextManager.getText(type.name, pTooltip.description, false);
            }

            if (asset.durability > 0)
            {
                extra += (extra.Length > 0 ? " / " : "") + "durability " + asset.durability;
            }

            pTooltip.setBottomDescription(extra, "#B8B8B8");

            // 属性加成：复用原版 BaseStats 数值栏渲染
            if (asset.base_stats != null)
            {
                BaseStatsHelper.showBaseStats(pTooltip.stats_description, pTooltip.stats_values, asset.base_stats, true);
            }
        }
    }
}
