using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品 tooltip：注册独立 tooltip 类型，复用原版 traits 的 tooltip 预制体与渲染格式
    /// （名称/稀有度着色、图标、星级、描述、底部说明、BaseStats 数值栏与耐久度行）。
    /// </summary>
    internal static class AccessoryTooltips
    {
        internal const string TOOLTIP_TYPE = "accessory";
        private const string DATA_KEY = "accessory_asset_id";
        private const string DURABILITY_KEY = "accessory_durability";
        private const string WORN_KEY = "accessory_worn_count";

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

        internal static void ShowFor(GameObject pHost, AccessoryAsset pAsset, int pCurrentDurability = -1, int pCurrentWorn = -1)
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
            if (pCurrentDurability >= 0)
            {
                data.custom_data_string.dict[DURABILITY_KEY] = pCurrentDurability.ToString();
            }

            if (pCurrentWorn >= 0)
            {
                data.custom_data_string.dict[WORN_KEY] = pCurrentWorn.ToString();
            }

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

            // 稀有度文字与星级（使用“饰品”本地化文案，不再显示“特质”）
            Transform rarityTextTransform = root.Find("Icon and Info/Background/Rarity Type/Rarity Text");
            if (rarityTextTransform != null)
            {
                Text rarityText = rarityTextTransform.GetComponent<Text>();
                if (rarityText != null)
                {
                    rarityText.text = LocalizedTextManager.getText(GetRarityLabelKey(rarity), rarityText, false);
                    rarityText.color = rarityColor;
                }
            }

            Transform starsTransform = root.Find("Icon and Info/Background/Rarity Type/Rarity Stars");
            if (starsTransform != null)
            {
                // 与原版 trait tooltip 一致：已点亮为 #313131，未点亮为黑色
                int level = (int)rarity;
                for (int i = 0; i < starsTransform.childCount; i++)
                {
                    Image star = starsTransform.GetChild(i).GetComponent<Image>();
                    if (star == null)
                    {
                        continue;
                    }

                    star.color = i <= level ? new Color(0.19f, 0.19f, 0.19f, 1f) : Color.black;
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

            // 描述与底部说明（颜色参数与原版 trait tooltip 一致传 null）
            string description = LocalizedTextManager.getText(asset.description, pTooltip.description, false);
            pTooltip.setDescription(description, null);

            // 不设置 description2（底部说明），避免动态文本导致本地化缺失
            pTooltip.resetBottomDescription();

            // 属性加成：复用原版 BaseStats 数值栏渲染
            if (asset.base_stats != null)
            {
                BaseStatsHelper.showBaseStats(pTooltip.stats_description, pTooltip.stats_values, asset.base_stats, true);
            }

            // 属性加成与耐久度之间空一行
            pTooltip.addLineBreak();

            // 耐久度：参考装备 tooltip，在属性加成之后以数值行写出
            if (asset.durability > 0)
            {
                int current = asset.durability;
                string durText;
                if (pData.custom_data_string.dict.TryGetValue(DURABILITY_KEY, out durText))
                {
                    int parsed;
                    if (int.TryParse(durText, out parsed))
                    {
                        current = parsed;
                    }
                }

                pTooltip.addLineText("durability", current + "/" + asset.durability, null, false, true, 21);
            }
            else
            {
                // 无限耐久：显示本地化的“无限”文本
                string infiniteText = LocalizedTextManager.getText("accessory.durability_infinite", pTooltip.description, false);
                pTooltip.addLineText("durability", infiniteText, null, false, true, 21);
            }

            // 最大佩戴数：位于耐久度下一行，格式 当前佩戴数/最大佩戴数
            int worn = 0;
            string wornText;
            if (pData.custom_data_string.dict.TryGetValue(WORN_KEY, out wornText))
            {
                int.TryParse(wornText, out worn);
            }

            string repeatValue;
            if (asset.max_repeat_count >= 0)
            {
                repeatValue = worn + "/" + asset.max_repeat_count;
            }
            else
            {
                string repeatInfinite = LocalizedTextManager.getText("accessory.repeat_infinite", pTooltip.description, false);
                repeatValue = worn + "/" + repeatInfinite;
            }

            // addLineText 的 Localize 会把 '.' 转 '_'，因此先按本地化键取文本再以原文写入
            string repeatLabel = LocalizedTextManager.getText("accessory.max_repeat", pTooltip.description, false);
            pTooltip.addLineText(repeatLabel, repeatValue, null, false, false, 21);
        }

        private static string GetRarityLabelKey(Rarity pRarity)
        {
            switch (pRarity)
            {
                case Rarity.R1_Rare: return "accessory.rarity_rare";
                case Rarity.R2_Epic: return "accessory.rarity_epic";
                case Rarity.R3_Legendary: return "accessory.rarity_legendary";
                default: return "accessory.rarity_common";
            }
        }
    }
}
