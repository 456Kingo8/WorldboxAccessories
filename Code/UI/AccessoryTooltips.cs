using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    // 原版按提示类型复用实例。只改饰品实例，在原版重新布局、定位之前应用尺寸。
    [DefaultExecutionOrder(100)]
    internal sealed class AccessoryTooltipSize : MonoBehaviour
    {
        private RectTransform root;
        private LayoutElement minimum;
        private readonly System.Collections.Generic.List<(RectTransform rect, float width)> widths = new();
        private Text description;
        private HorizontalWrapMode originalWrap;

        internal static void Apply(Tooltip tip, AccessoryAsset asset)
        {
            float width = asset.tooltip_width;
            float height = asset.tooltip_height;
            bool customWidth = width > 0 && !float.IsInfinity(width);
            bool customHeight = height > 0 && !float.IsInfinity(height);
            var size = tip.GetComponent<AccessoryTooltipSize>();
            if (size != null) size.Restore();
            if (!customWidth && !customHeight) return;
            if (size == null) size = tip.gameObject.AddComponent<AccessoryTooltipSize>();

            size.enabled = true;
            size.root = (RectTransform)tip.transform;
            float scale = tip.GetComponentInParent<Canvas>().scaleFactor * tip.transform.localScale.x;
            if (scale <= 0) scale = 1;
            if (customHeight)
            {
                // 保留原版 ContentSizeFitter，让内容大于指定高度时仍能撑开背景。
                if (size.minimum == null) size.minimum = tip.gameObject.AddComponent<LayoutElement>();
                size.minimum.minHeight = Mathf.Min(height, Screen.height / scale);
            }
            if (!customWidth) return;

            float delta = Mathf.Min(width, Screen.width / scale) - size.root.rect.width;
            size.Resize(size.root, delta);
            // 预制体各层布局组只控制高度。保留原边距，不拉伸图标、星级或图标背景。
            foreach (RectTransform row in size.root)
            {
                if (row.name == "Species") continue;
                size.Resize(row, delta);
                foreach (RectTransform child in row)
                {
                    if (child.name == "IconBG") continue;
                    size.Resize(child, delta);
                    if (row.name == "Icon and Info" && child.name == "Background")
                        foreach (RectTransform label in child) size.Resize(label, delta);
                }
            }
            size.description = tip.description;
            size.originalWrap = tip.description.horizontalOverflow;
            tip.description.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void Resize(RectTransform rect, float delta)
        {
            if (rect.anchorMin.x != rect.anchorMax.x) return;
            widths.Add((rect, rect.sizeDelta.x));
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(1, rect.sizeDelta.x + delta));
        }

        private void Restore()
        {
            foreach (var entry in widths)
                if (entry.rect != null) entry.rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, entry.width);
            widths.Clear();
            if (description != null) description.horizontalOverflow = originalWrap;
            description = null;
            if (minimum != null) minimum.minHeight = -1;
            enabled = false;
        }

        private void OnDisable()
        {
            if (enabled) Restore();
        }

        // 原版按鼠标方向选边；宽提示在两侧空间都不足时还需移回屏内。
        private void LateUpdate()
        {
            Vector3 pos = root.position;
            Vector3 scale = root.lossyScale;
            Rect bounds = root.rect;
            pos.x = Mathf.Clamp(pos.x, -bounds.xMin * scale.x, Screen.width - bounds.xMax * scale.x);
            pos.y = Mathf.Clamp(pos.y, -bounds.yMin * scale.y, Screen.height - bounds.yMax * scale.y);
            root.position = pos;
        }
    }

    /// <summary>
    /// 饰品 tooltip：注册独立 tooltip 类型，复用原版 traits 的 tooltip 预制体与渲染格式
    /// （名称/稀有度着色、图标、星级、描述、底部说明、BaseStats 数值栏与耐久度行）。
    /// </summary>
    internal static class AccessoryTooltips
    {
        internal const string TOOLTIP_TYPE = "accessory";
        private const string OVER_LIMIT_KEY = "accessory.slot_over_limit";
        private const string DATA_KEY = "accessory_asset_id";
        private const string DURABILITY_KEY = "accessory_durability";
        private const string WORN_KEY = "accessory_worn_count";
        private const string STOCK_KEY = "accessory_stored_count";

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

        internal static void ShowFor(GameObject pHost, AccessoryAsset pAsset, int pCurrentDurability = -1, int pCurrentWorn = -1, int pStoredCount = -1, bool pOverLimit = false)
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
            if (pOverLimit) data.custom_data_string.dict[OVER_LIMIT_KEY] = "1";
            if (pCurrentDurability >= 0)
            {
                data.custom_data_string.dict[DURABILITY_KEY] = pCurrentDurability.ToString();
            }

            if (pCurrentWorn >= 0)
            {
                data.custom_data_string.dict[WORN_KEY] = pCurrentWorn.ToString();
            }

            if (pStoredCount >= 0)
            {
                data.custom_data_string.dict[STOCK_KEY] = pStoredCount.ToString();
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

            AccessoryTooltipSize.Apply(pTooltip, asset);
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
                    iconImage.sprite = sprite;
                    iconImage.color = sprite != null ? Color.white : Color.clear;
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
            if (pData.custom_data_string.dict.ContainsKey(OVER_LIMIT_KEY))
            {
                string warning = LocalizedTextManager.getText(OVER_LIMIT_KEY, pTooltip.description, false);
                description = (string.IsNullOrEmpty(description) ? "" : description + "\n") + "<color=#FF5555>" + warning + "</color>";
            }
            pTooltip.setDescription(description, null);

            // 不设置 description2（底部说明），避免动态文本导致本地化缺失
            pTooltip.resetBottomDescription();

            int durability = asset.durability > 0 ? ReadCount(pData, DURABILITY_KEY, asset.durability) : -1;
            int stock = ReadCount(pData, STOCK_KEY, -1);
            int worn = stock >= 0 ? -1 : ReadCount(pData, WORN_KEY, 0);
            SlotStatIcons icons = pTooltip.stats_description.GetComponent<SlotStatIcons>();
            if (icons != null) icons.Clear();
            pTooltip.clearTextRows();
            if (asset.tooltip_stats != null)
            {
                try
                {
                    asset.tooltip_stats(pTooltip, asset, durability, worn, stock);
                    return;
                }
                catch (System.Exception ex)
                {
                    ModLog.Warning("tooltip_stats failed (asset=" + asset.id + "): " + ex);
                    pTooltip.clearTextRows();
                }
            }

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
                pTooltip.addLineText("durability", durability + "/" + asset.durability, null, false, true, 21);
            }
            else
            {
                // 无限耐久：显示本地化的“无限”文本
                string infiniteText = LocalizedTextManager.getText("accessory.durability_infinite", pTooltip.description, false);
                pTooltip.addLineText("durability", infiniteText, null, false, true, 21);
            }

            if (stock >= 0)
            {
                string stockLabel = LocalizedTextManager.getText("accessory.city.stock", pTooltip.description, false);
                pTooltip.addLineText(stockLabel, stock.ToString(), null, false, false, 21);
            }

            string limit = asset.max_repeat_count >= 0
                ? asset.max_repeat_count.ToString()
                : LocalizedTextManager.getText("accessory.repeat_infinite", pTooltip.description, false);
            string repeatValue = stock >= 0 ? limit : worn + "/" + limit;

            // addLineText 的 Localize 会把 '.' 转 '_'，因此先按本地化键取文本再以原文写入
            string repeatLabel = LocalizedTextManager.getText("accessory.max_repeat", pTooltip.description, false);
            pTooltip.addLineText(repeatLabel, repeatValue, null, false, false, 21);
            if (asset.base_stats != null)
            {
                SlotStatIcons.Show(pTooltip.stats_description, icons);
            }
        }

        private static int ReadCount(TooltipData data, string key, int fallback)
        {
            return data.custom_data_string.dict.TryGetValue(key, out string text) && int.TryParse(text, out int value)
                ? value : fallback;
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
