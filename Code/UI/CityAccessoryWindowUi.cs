using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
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

        private sealed class CityHeaderHook
        {
            internal Transform header;

            internal void OnTabShow(WindowMetaTab tab)
            {
                if (header != null)
                {
                    header.gameObject.SetActive(true);
                }
            }
        }

        private static readonly ConditionalWeakTable<WindowMetaTabButtonsContainer, CityHeaderHook> _headerHooks =
            new ConditionalWeakTable<WindowMetaTabButtonsContainer, CityHeaderHook>();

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
                EnsureHeaderHook(window, page.headerElement);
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

            // 原版城市窗口顶部常驻村庄信息（Viewport/Header）不在 Content 下，
            // 需加入本页签的 tab_elements，切换页签时才会重新显示
            Transform header = null;
            if (contentRoot.parent != null)
            {
                header = contentRoot.parent.Find("Header");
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

        private static void EnsureHeaderHook(CityWindow window, Transform header)
        {
            if (window == null || header == null)
            {
                return;
            }

            WindowMetaTabButtonsContainer container = window.scroll_window != null ? window.scroll_window.tabs : null;
            if (container == null)
            {
                return;
            }

            CityHeaderHook hook;
            if (!_headerHooks.TryGetValue(container, out hook))
            {
                hook = new CityHeaderHook();
                _headerHooks.Add(container, hook);
                container.addTabShowCallback(hook.OnTabShow);
            }

            hook.header = header;
            if (!header.gameObject.activeSelf)
            {
                header.gameObject.SetActive(true);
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
            if (existing == null)
            {
                GameObject tabGo = UnityEngine.Object.Instantiate(template.gameObject, tabsParent, false);
                tabGo.name = TAB_NAME;
                tabGo.SetActive(true);
                existing = tabGo.transform;
            }

            if (existing == null)
            {
                return;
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
                // 只隐藏本页签独占元素；Header 由页签显示回调保持常驻显示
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

                float y = 0f;
                for (int t = 0; t < types.Count; t++)
                {
                    AccessoryTypeAsset typeAsset = types[t];
                    List<StoredAccessory> inType = new List<StoredAccessory>();
                    for (int i = 0; i < stored.Count; i++)
                    {
                        AccessoryAsset asset = AccessoryAssetLibrary.instance.get(stored[i].asset_id);
                        if (asset != null && asset.type == typeAsset.id)
                        {
                            inType.Add(stored[i]);
                        }
                    }

                    float sectionHeight = BuildSection(typeAsset, inType, stored, y);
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

        private float BuildSection(AccessoryTypeAsset typeAsset, List<StoredAccessory> inType, List<StoredAccessory> allStored, float topY)
        {
            const int columns = 6;
            const float cellSize = 28f;
            const float spacing = 4f;
            const float titleHeight = 20f;

            int rows = inType.Count == 0 ? 0 : (inType.Count + columns - 1) / columns;
            float gridHeight = rows == 0 ? 0f : 4f + rows * cellSize + (rows - 1) * spacing + 4f;
            float sectionHeight = titleHeight + gridHeight;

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

            Image bg = section.AddComponent<Image>();
            Sprite bgSprite = AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_WINDOW_BG);
            if (bgSprite != null)
            {
                bg.sprite = bgSprite;
                bg.type = Image.Type.Sliced;
            }

            bg.color = new Color(0.86f, 0.86f, 0.88f, 1f);
            bg.raycastTarget = false;

            // 种类标题
            LocalizedText title = AccessoryUiCore.CreateText(
                section.transform,
                "Title",
                typeAsset.name,
                10,
                TextAnchor.MiddleCenter,
                AccessoryUiCore.ParseColor(typeAsset.color, Color.white));
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = Vector2.zero;
            titleRect.sizeDelta = new Vector2(0f, titleHeight);

            Shadow shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(1.4f, -1.2f);
            shadow.useGraphicAlpha = true;

            if (inType.Count > 0)
            {
                GameObject grid = AccessoryUiCore.CreateUIObject("Items", section.transform);
                RectTransform gridRect = grid.GetComponent<RectTransform>();
                gridRect.anchorMin = new Vector2(0.5f, 1f);
                gridRect.anchorMax = new Vector2(0.5f, 1f);
                gridRect.pivot = new Vector2(0.5f, 1f);
                gridRect.anchoredPosition = new Vector2(0f, -titleHeight);
                gridRect.sizeDelta = new Vector2(210f, gridHeight);

                GridLayoutGroup gridLayout = grid.AddComponent<GridLayoutGroup>();
                gridLayout.cellSize = new Vector2(cellSize, cellSize);
                gridLayout.spacing = new Vector2(spacing, spacing);
                gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gridLayout.constraintCount = columns;
                gridLayout.childAlignment = TextAnchor.UpperLeft;
                gridLayout.padding = new RectOffset(4, 4, 4, 4);
                gridLayout.startCorner = GridLayoutGroup.Corner.UpperLeft;
                gridLayout.startAxis = GridLayoutGroup.Axis.Horizontal;

                for (int i = 0; i < inType.Count; i++)
                {
                    StoredAccessory item = inType[i];
                    AccessoryAsset asset = AccessoryAssetLibrary.instance.get(item.asset_id);
                    if (asset == null)
                    {
                        continue;
                    }

                    int sameCount = 0;
                    for (int j = 0; j < allStored.Count; j++)
                    {
                        if (allStored[j].asset_id == item.asset_id)
                        {
                            sameCount++;
                        }
                    }

                    CreateCell(grid.transform, item, asset, sameCount);
                }
            }

            _sections.Add(section);
            return sectionHeight;
        }

        private static void CreateCell(Transform parent, StoredAccessory item, AccessoryAsset asset, int storedCount)
        {
            GameObject cell = AccessoryUiCore.CreateUIObject("AccessorySlot_" + item.uid, parent);
            RectTransform rect = cell.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(28f, 28f);

            Image bg = cell.AddComponent<Image>();
            Sprite buttonSprite = AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_BUTTON);
            if (buttonSprite != null)
            {
                bg.sprite = buttonSprite;
            }

            bg.color = new Color(0.5f, 0.53f, 0.6f, 1f);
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
                    iconRect.offsetMin = new Vector2(2f, 2f);
                    iconRect.offsetMax = new Vector2(-2f, -2f);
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
            tip.hoverAction = () => AccessoryTooltips.ShowFor(tipHost, tipAsset, durability, storedCount);
        }
    }
}
