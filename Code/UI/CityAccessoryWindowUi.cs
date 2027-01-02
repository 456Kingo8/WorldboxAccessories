using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 城市窗口饰品仓库独立页签：与城市原版资源/装备仓库分离，
    /// 在 CityWindow 页签栏注册独立页签（AccessoryTab），页内容按 AccessoryType 分槽位展示仓库饰品。
    /// </summary>
    internal static class CityAccessoryWindowUi
    {
        internal const string PAGE_NAME = "content_city_accessories";
        internal const string TAB_NAME = "CityAccessoryTab";
        internal const string TITLE_NAME = "tab_title_container_accessories";
        internal const string LEGACY_RES_NAME = "content_city_accessory_resources";
        internal const string LEGACY_FOOD_NAME = "content_city_accessory_food";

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

                Transform contentRoot = window.transform.Find("Background/Scroll View/Viewport/Content");
                if (contentRoot == null)
                {
                    return;
                }

                // 清理旧版插入在库存页签中的分组
                Transform inventory = contentRoot.Find("content_inventory");
                if (inventory != null)
                {
                    Transform legacy = inventory.Find("content_accessories");
                    if (legacy != null)
                    {
                        UnityEngine.Object.Destroy(legacy.gameObject);
                    }
                }

                Transform existingPage = contentRoot.Find(PAGE_NAME);
                if (existingPage != null && existingPage.GetComponent<GridLayoutGroup>() != null)
                {
                    // 清理旧版本克隆残留（含原版 GridLayoutGroup）
                    UnityEngine.Object.Destroy(existingPage.gameObject);
                    existingPage = null;
                }

                CityAccessoryWarehousePage page;
                if (existingPage == null)
                {
                    page = CreatePage(contentRoot, inventory);
                    if (page == null)
                    {
                        return;
                    }
                }
                else
                {
                    page = existingPage.GetComponent<CityAccessoryWarehousePage>();
                    if (page == null)
                    {
                        page = existingPage.gameObject.AddComponent<CityAccessoryWarehousePage>();
                    }
                }

                page.window = window;
                page.city = city;

                // 复用城市窗口顶部常驻村庄信息（年龄/声望/人口/战士/领土/忠诚度/篝火动画）
                // 并补充饰品仓库标题栏
                EnsureTopElements(contentRoot, page);

                EnsureTab(window, page);
                page.Refresh();
            }
            catch (Exception e)
            {
                ModLog.Error("city accessory tab attach failed: " + e);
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
                List<CityAccessoryWarehousePage> pages = CityAccessoryWarehousePage.ActivePages;
                for (int i = pages.Count - 1; i >= 0; i--)
                {
                    CityAccessoryWarehousePage page = pages[i];
                    if (page == null)
                    {
                        pages.RemoveAt(i);
                        continue;
                    }

                    if (page.city == city)
                    {
                        page.Refresh();
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Error("city accessory tab refresh failed: " + e);
            }
        }

        private static void EnsureTopElements(Transform contentRoot, CityAccessoryWarehousePage page)
        {
            // 清理上一版本误加的资源/食物克隆节点
            DestroyIfExists(contentRoot, LEGACY_RES_NAME);
            DestroyIfExists(contentRoot, LEGACY_FOOD_NAME);

            // 原版页签（Info/Inventory）的 tab_elements 中包含 Viewport/Header/header_top，
            // 顶部村庄信息（年龄/声望/人口/战士/领土/忠诚度与篝火动画）由此随页签显隐；
            // 本页签同样把 header_top 加入 tab_elements，与其它原版页签行为一致
            Transform header = null;
            if (contentRoot.parent != null)
            {
                header = contentRoot.parent.Find("Header/header_top");
                if (header == null)
                {
                    Transform headerRoot = contentRoot.parent.Find("Header");
                    if (headerRoot != null)
                    {
                        header = headerRoot;
                    }
                }
            }

            Transform titleTemplate = contentRoot.Find("tab_title_container_inventory");
            if (titleTemplate == null)
            {
                titleTemplate = contentRoot.Find("tab_title_container_village");
            }

            Transform title = EnsureClone(contentRoot, titleTemplate, TITLE_NAME);
            if (title != null)
            {
                LocalizedText[] texts = title.GetComponentsInChildren<LocalizedText>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null && texts[i].key != "accessory.city.warehouse")
                    {
                        texts[i].setKeyAndUpdate("accessory.city.warehouse");
                    }
                }
            }

            page.headerElement = header;
            page.titleElement = title;

            // Content 内排布顺序：页面标题 → 饰品仓库槽位区
            if (title != null)
            {
                title.SetAsLastSibling();
            }

            if (page != null)
            {
                page.transform.SetAsLastSibling();
            }
        }

        private static void DestroyIfExists(Transform parent, string name)
        {
            if (parent == null)
            {
                return;
            }

            Transform existing = parent.Find(name);
            if (existing != null)
            {
                UnityEngine.Object.Destroy(existing.gameObject);
            }
        }

        private static Transform EnsureClone(Transform parent, Transform template, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing;
            }

            if (template == null)
            {
                return null;
            }

            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
            clone.name = name;
            clone.SetActive(true);
            return clone.transform;
        }

        private static CityAccessoryWarehousePage CreatePage(Transform contentRoot, Transform inventoryTemplate)
        {
            // 不复用原版 content_inventory：其自带 GridLayoutGroup，且挂有原版库存逻辑；
            // 这里直接创建干净的页内容节点，由本模组自行布局。
            GameObject pageGo = AccessoryUiCore.CreateUIObject(PAGE_NAME, contentRoot);

            RectTransform rect = pageGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(210f, 100f);

            ContentSizeFitter fitter = pageGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            LayoutElement pageLayout = pageGo.AddComponent<LayoutElement>();
            pageLayout.preferredWidth = 210f;
            pageLayout.minWidth = 210f;
            pageLayout.flexibleWidth = 0f;

            pageGo.SetActive(true);
            CityAccessoryWarehousePage page = pageGo.AddComponent<CityAccessoryWarehousePage>();
            return page;
        }

        private static Transform FindFamilyTab(WindowMetaTabButtonsContainer container, Transform tabsParent)
        {
            if (container != null && container._tabs != null)
            {
                for (int i = 0; i < container._tabs.Count; i++)
                {
                    WindowMetaTab tab = container._tabs[i];
                    if (tab != null && tab.gameObject != null
                        && tab.gameObject.name.IndexOf("Family", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return tab.transform;
                    }
                }
            }

            if (tabsParent != null)
            {
                for (int i = 0; i < tabsParent.childCount; i++)
                {
                    Transform child = tabsParent.GetChild(i);
                    if (child != null && child.name.IndexOf("Family", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return child;
                    }
                }
            }

            return null;
        }

        private static void EnsureTab(CityWindow window, CityAccessoryWarehousePage page)
        {
            WindowMetaTabButtonsContainer container = window.scroll_window != null ? window.scroll_window.tabs : null;
            if (container == null)
            {
                return;
            }

            WindowMetaTab template = null;
            if (container._tabs != null)
            {
                for (int i = 0; i < container._tabs.Count; i++)
                {
                    WindowMetaTab t = container._tabs[i];
                    if (t != null && t.gameObject.name == "city_inventory")
                    {
                        template = t;
                        break;
                    }
                }

                if (template == null && container._tabs.Count > 0)
                {
                    template = container._tabs[0];
                }
            }

            if (template == null)
            {
                return;
            }

            Transform tabsParent = template.transform.parent;
            if (tabsParent == null)
            {
                return;
            }

            Transform existing = tabsParent.Find(TAB_NAME);
            bool created = false;
            if (existing == null)
            {
                GameObject tabGo = UnityEngine.Object.Instantiate(template.gameObject, tabsParent, false);
                tabGo.name = TAB_NAME;
                tabGo.SetActive(true);
                existing = tabGo.transform;
                created = true;
            }

            if (existing == null)
            {
                return;
            }

            // 初始位置放在城市“家庭”页签按钮下方
            if (created)
            {
                Transform familyTab = FindFamilyTab(container, tabsParent);
                if (familyTab != null)
                {
                    existing.SetSiblingIndex(familyTab.GetSiblingIndex() + 1);
                }
                else if (template != null && template.transform != null && template.transform.parent == tabsParent)
                {
                    existing.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
                }
            }

            WindowMetaTab tab = existing.GetComponent<WindowMetaTab>();
            if (tab == null)
            {
                return;
            }

            tab.container = container;
            if (tab.tab_elements == null)
            {
                tab.tab_elements = new List<Transform>();
            }

            tab.tab_elements.Clear();
            if (tab.tab_action == null)
            {
                tab.tab_action = new WindowMetaTabEvent();
            }
            else
            {
                tab.tab_action.RemoveAllListeners();
            }

            WindowMetaTabButtonsContainer captured = container;
            tab.tab_action.AddListener(t =>
            {
                if (captured != null && t != null)
                {
                    captured.showTab(t);
                }
            });

            if (tab._canvas_group == null)
            {
                tab._canvas_group = existing.GetComponent<CanvasGroup>();
                if (tab._canvas_group == null)
                {
                    tab._canvas_group = existing.gameObject.AddComponent<CanvasGroup>();
                }
            }

            LocalizedText[] texts = existing.GetComponentsInChildren<LocalizedText>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].key != "accessory.city.warehouse")
                {
                    texts[i].setKeyAndUpdate("accessory.city.warehouse");
                }
            }

            TipButton tip = existing.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = "accessory.city.warehouse";
                tip.textOnClickDescription = "accessory.city.warehouse";
            }

            if (!container._tabs.Contains(tab))
            {
                container._tabs.Add(tab);
            }

            Transform[] elements =
            {
                page.headerElement,
                page.titleElement,
                page.transform
            };
            for (int i = 0; i < elements.Length; i++)
            {
                if (elements[i] != null && !tab.tab_elements.Contains(elements[i]))
                {
                    tab.tab_elements.Add(elements[i]);
                }
            }

            container.refillTabsWithContent();

            if (!container.isActiveTab(tab))
            {
                // 与其它原版页签一致：仅本页签独占内容由页签切换控制显隐；
                // header_top 已加入 tab_elements，切换页签时会按原版逻辑统一显隐
                if (page.titleElement != null)
                {
                    page.titleElement.gameObject.SetActive(false);
                }

                page.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>城市饰品仓库页内容：按 AccessoryType 分槽位（每个种类一个独立槽位区块）展示仓库饰品。</summary>
    public class CityAccessoryWarehousePage : MonoBehaviour
    {
        internal static readonly List<CityAccessoryWarehousePage> ActivePages = new List<CityAccessoryWarehousePage>();

        internal CityWindow window;
        internal City city;
        internal Transform headerElement;
        internal Transform titleElement;

        private readonly List<GameObject> _sections = new List<GameObject>();
        private float _totalHeight;

        private void Awake()
        {
            if (!ActivePages.Contains(this))
            {
                ActivePages.Add(this);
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
            ActivePages.Remove(this);
        }

        internal void Refresh()
        {
            try
            {
                CaptureCurrentOrder();
                ClearSections();
                if (city == null)
                {
                    return;
                }

                List<StoredAccessory> stored = CityAccessoryStorage.GetAccessories(city);

                List<AccessoryTypeAsset> types = new List<AccessoryTypeAsset>();
                IReadOnlyList<AccessoryTypeAsset> allTypes = AccessoryTypeAssetLibrary.instance.getAll();
                for (int i = 0; i < allTypes.Count; i++)
                {
                    types.Add(allTypes[i]);
                }

                SortTypes(types);

                // 只统计本次刷新快照，按库存顺序分组，保留空种类的区块。
                var byType = new Dictionary<string, List<StoredAccessory>>();
                var counts = new Dictionary<string, int>();
                foreach (AccessoryTypeAsset type in types)
                {
                    byType[type.id] = new List<StoredAccessory>();
                }
                foreach (StoredAccessory item in stored)
                {
                    AccessoryAsset asset = AccessoryAssetLibrary.instance.get(item.asset_id);
                    if (string.IsNullOrEmpty(asset?.type) || !byType.TryGetValue(asset.type, out var items)) continue;

                    items.Add(item);
                    counts.TryGetValue(item.asset_id, out int count);
                    counts[item.asset_id] = count + 1;
                }

                float y = 0f;
                for (int t = 0; t < types.Count; t++)
                {
                    AccessoryTypeAsset typeAsset = types[t];
                    float sectionHeight = BuildSection(typeAsset, byType[typeAsset.id], counts, y);
                    y -= sectionHeight + 6f;
                    _totalHeight += sectionHeight + 6f;
                }

                RectTransform rect = transform as RectTransform;
                float height = Mathf.Max(0f, _totalHeight - 6f) + 8f;
                if (rect != null)
                {
                    rect.sizeDelta = new Vector2(210f, height);
                }

                LayoutElement layout = GetComponent<LayoutElement>();
                if (layout != null)
                {
                    layout.preferredHeight = height;
                    layout.minHeight = height;
                }
            }
            catch (Exception e)
            {
                ModLog.Error("city accessory warehouse page refresh failed: " + e);
            }
        }

        private static void SortTypes(List<AccessoryTypeAsset> types)
        {
            List<int> indices = new List<int>();
            for (int i = 0; i < types.Count; i++)
            {
                indices.Add(i);
            }

            indices.Sort((a, b) =>
            {
                int byOrder = types[a].order.CompareTo(types[b].order);
                return byOrder != 0 ? byOrder : a.CompareTo(b);
            });

            List<AccessoryTypeAsset> sorted = new List<AccessoryTypeAsset>();
            for (int i = 0; i < indices.Count; i++)
            {
                sorted.Add(types[indices[i]]);
            }

            types.Clear();
            types.AddRange(sorted);
        }

        /// <summary>拖拽由 DraggableLayoutElement（凹槽自带）完成；刷新前捕获当前视觉顺序并写回仓库。</summary>
        private void CaptureCurrentOrder()
        {
            if (city == null)
            {
                return;
            }

            for (int s = 0; s < _sections.Count; s++)
            {
                GameObject section = _sections[s];
                if (section == null || !section.name.StartsWith("AccessoryTypeSlot_"))
                {
                    continue;
                }

                string typeId = section.name.Substring("AccessoryTypeSlot_".Length);
                Transform grid = section.transform.Find("Items");
                if (grid == null)
                {
                    continue;
                }

                List<long> order = new List<long>();
                for (int i = 0; i < grid.childCount; i++)
                {
                    Transform child = grid.GetChild(i);
                    if (child != null && child.name.StartsWith("AccessorySlot_"))
                    {
                        if (long.TryParse(child.name.Substring("AccessorySlot_".Length), out long uid))
                        {
                            order.Add(uid);
                        }
                    }
                }

                if (order.Count > 1)
                {
                    CityAccessoryStorage.ApplyOrder(city, typeId, order);
                }
            }
        }

        private void ClearSections()
        {
            for (int i = 0; i < _sections.Count; i++)
            {
                if (_sections[i] != null)
                {
                    _sections[i].SetActive(false);
                    UnityEngine.Object.Destroy(_sections[i]);
                }
            }

            _sections.Clear();
            _totalHeight = 0f;
        }

        private float BuildSection(AccessoryTypeAsset typeAsset, List<StoredAccessory> inType, Dictionary<string, int> counts, float topY)
        {
            const int columns = 9;
            const float cellSize = 20f;
            const float spacing = 2f;

            // 不论城市是否存有该类型饰品，栏位都渲染（空栏位至少显示一行高度）
            int rows = inType.Count == 0 ? 1 : (inType.Count + columns - 1) / columns;
            float gridHeight = 4f + rows * cellSize + (rows - 1) * spacing + 4f;
            float sectionHeight = gridHeight;

            // 每个 AccessoryType 独占一个完整槽位区块
            GameObject section = AccessoryUiCore.CreateUIObject("AccessoryTypeSlot_" + typeAsset.id, transform);
            RectTransform sectionRect = section.GetComponent<RectTransform>();
            sectionRect.anchorMin = new Vector2(0.5f, 1f);
            sectionRect.anchorMax = new Vector2(0.5f, 1f);
            sectionRect.pivot = new Vector2(0.5f, 1f);
            sectionRect.anchoredPosition = new Vector2(0f, topY);
            sectionRect.sizeDelta = new Vector2(210f, sectionHeight);

            LayoutElement sectionLayout = section.AddComponent<LayoutElement>();
            sectionLayout.preferredWidth = 210f;
            sectionLayout.minWidth = 210f;
            sectionLayout.preferredHeight = sectionHeight;
            sectionLayout.minHeight = sectionHeight;
            sectionLayout.flexibleWidth = 0f;
            sectionLayout.ignoreLayout = true;

            // 凹槽背景：独立子节点（置于最底层），避免与布局组件同对象不渲染
            GameObject grooveBgGo = AccessoryUiCore.CreateUIObject("GrooveBg", section.transform);
            RectTransform grooveBgRect = grooveBgGo.GetComponent<RectTransform>();
            grooveBgRect.anchorMin = Vector2.zero;
            grooveBgRect.anchorMax = Vector2.one;
            grooveBgRect.offsetMin = Vector2.zero;
            grooveBgRect.offsetMax = Vector2.zero;
            LayoutElement grooveBgLayout = grooveBgGo.AddComponent<LayoutElement>();
            grooveBgLayout.ignoreLayout = true;
            Image grooveBg = grooveBgGo.AddComponent<Image>();
            Sprite grooveSprite = AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_WINDOW_BG);
            if (grooveSprite == null)
            {
                grooveSprite = AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_BUTTON);
            }

            if (grooveSprite != null)
            {
                grooveBg.sprite = grooveSprite;
                grooveBg.type = Image.Type.Sliced;
            }

            grooveBg.color = new Color(0.86f, 0.86f, 0.88f, 1f);
            grooveBg.raycastTarget = false;
            grooveBgGo.transform.SetAsFirstSibling();

            // 种类名作为低透明度背景文字铺满整个槽位，不额外占一行
            Color titleColor = AccessoryUiCore.ParseColor(typeAsset.color, Color.white);
            titleColor.a = 0.3f;
            LocalizedText title = AccessoryUiCore.CreateText(
                section.transform,
                "Title",
                typeAsset.name,
                10,
                TextAnchor.MiddleCenter,
                titleColor);
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            Text titleText = title.GetComponent<Text>();
            if (titleText != null)
            {
                titleText.raycastTarget = false;
            }

            GameObject grid = AccessoryUiCore.CreateUIObject("Items", section.transform);
            RectTransform gridRect = grid.GetComponent<RectTransform>();
            gridRect.anchorMin = new Vector2(0f, 1f);
            gridRect.anchorMax = new Vector2(1f, 1f);
            gridRect.pivot = new Vector2(0.5f, 1f);
            gridRect.anchoredPosition = Vector2.zero;
            gridRect.sizeDelta = new Vector2(0f, gridHeight);

            // 凹槽使用原版 GridLayoutGroupExtended，DraggableLayoutElement 的拖拽换位由凹槽自带支持
            LayoutGroupExt.GridLayoutGroupExtended gridLayout = grid.AddComponent<LayoutGroupExt.GridLayoutGroupExtended>();
            gridLayout.cellSize = new Vector2(cellSize, cellSize);
            gridLayout.spacing = new Vector2(spacing, spacing);
            gridLayout.constraint = LayoutGroupExt.GridLayoutGroupExtended.Constraint.FixedColumnCount;
            gridLayout.constraintCount = columns;
            gridLayout.childAlignment = TextAnchor.UpperLeft;
            gridLayout.padding = new RectOffset(7, 7, 4, 4);
            gridLayout.startCorner = LayoutGroupExt.GridLayoutGroupExtended.Corner.UpperLeft;
            gridLayout.startAxis = LayoutGroupExt.GridLayoutGroupExtended.Axis.Horizontal;

            for (int i = 0; i < inType.Count; i++)
            {
                StoredAccessory item = inType[i];
                AccessoryAsset asset = AccessoryAssetLibrary.instance.get(item.asset_id);
                if (asset == null)
                {
                    continue;
                }

                CreateCell(grid.transform, item, asset, counts[item.asset_id], typeAsset.id);
            }

            _sections.Add(section);
            return sectionHeight;
        }

        private void CreateCell(Transform parent, StoredAccessory item, AccessoryAsset asset, int storedCount, string typeId)
        {
            GameObject cell = AccessoryUiCore.CreateUIObject("AccessorySlot_" + item.uid, parent);
            RectTransform rect = cell.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(20f, 20f);

            // 透明点击区域（无外边框，直接显示贴图）
            Image bg = cell.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = true;

            if (!string.IsNullOrEmpty(asset.path_icon))
            {
                Sprite iconSprite = AccessoryUiCore.GetCustomSprite(asset.path_icon);
                if (iconSprite != null)
                {
                    GameObject iconGo = AccessoryUiCore.CreateUIObject("Icon", cell.transform);
                    RectTransform iconRect = iconGo.GetComponent<RectTransform>();
                    iconRect.anchorMin = Vector2.zero;
                    iconRect.anchorMax = Vector2.one;
                    iconRect.offsetMin = Vector2.zero;
                    iconRect.offsetMax = Vector2.zero;
                    Image icon = iconGo.AddComponent<Image>();
                    icon.sprite = iconSprite;
                    icon.raycastTarget = false;
                    icon.preserveAspect = true;
                }
            }

            Button button = cell.AddComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { });

            int durability = asset.durability <= 0 ? -1 : item.durability;
            AccessoryAsset tipAsset = asset;
            GameObject tipHost = cell;
            TipButton tip = cell.AddComponent<TipButton>();
            tip.hoverAction = () => AccessoryTooltips.ShowFor(tipHost, tipAsset, durability, pStoredCount: storedCount);

            // 原版凹槽拖拽：依赖 CanvasGroup + DraggableLayoutElement（与装备编辑器凹槽一致）
            CanvasGroup canvasGroup = cell.AddComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
            cell.AddComponent<DraggableLayoutElement>();
        }
    }
}
