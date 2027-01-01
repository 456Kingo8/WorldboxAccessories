using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>栏位格子点击：左键跳转到饰品编辑器对应饰品位置；右键取消该栏位饰品。</summary>
    public class AccessorySlotClick : MonoBehaviour, IPointerClickHandler
    {
        internal Actor actor;
        internal UnitWindow window;
        internal Accessory accessory;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (actor == null || accessory == null)
            {
                return;
            }

            if (eventData.button == PointerEventData.InputButton.Right)
            {
                actor.removeAccessory(accessory);
            }
            else if (eventData.button == PointerEventData.InputButton.Left && accessory.asset != null)
            {
                ActorAccessoryEditor.FocusAsset(window, accessory.asset.id);
            }
        }
    }

    /// <summary>主信息页和编辑器共用的拖拽槽位。</summary>
    public class AccessorySlotCell : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        internal AccessoryWindowUi owner;
        internal string typeId;
        internal int slot;
        internal Accessory accessory;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (owner == null || accessory == null || eventData == null)
            {
                return;
            }

            eventData.eligibleForClick = false;
            owner.BeginDrag(this, eventData.pointerId);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (owner != null && owner.IsDragSource(this, eventData))
            {
                owner.UpdateDragGhost(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (owner != null && owner.IsDragSource(this, eventData))
            {
                GameObject hit = eventData.pointerCurrentRaycast.gameObject;
                owner.FinishDrag(hit != null ? hit.GetComponentInParent<AccessorySlotCell>() : null);
            }
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (owner != null && eventData?.pointerDrag != null
                && owner.IsDragSource(eventData.pointerDrag.GetComponent<AccessorySlotCell>(), eventData))
            {
                owner.FinishDrag(this);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // 编辑器打开时主信息区可能未激活，由可见的源格处理未收到 OnEndDrag 的情况。
            if (!hasFocus && owner != null && owner.IsDragSource(this))
            {
                owner.FinishDrag(null);
            }
        }

        private void OnDisable()
        {
            // 切页或关窗时可能收不到 OnEndDrag；禁用过程中不重建 UI。
            if (owner != null && owner.IsDragSource(this))
            {
                owner.ClearDrag();
            }
        }
    }

    /// <summary>
    /// 主信息页签的饰品栏位区块：位于“概况”(ui_general:overview) 上方，
    /// 仅在佩戴饰品数量 &gt; 0 时渲染，且只渲染已佩戴饰品。
    /// 同时负责注册饰品编辑器页签（WindowMetaTab）与页内容。
    /// </summary>
    public class AccessoryWindowUi : MonoBehaviour
    {
        internal UnitWindow window;
        private AccessorySlotCell _dragging;
        private int _dragPointerId;
        private Actor _dragActor;
        private GameObject _dragGhost;
        private bool _tabCallbacksHooked;
        private bool _tabSetupDone;

        private static readonly HashSet<int> _loggedWindows = new HashSet<int>();
        internal static readonly List<UnitWindow> ActiveWindows = new List<UnitWindow>();

        internal static void AttachOrRefresh(UnitWindow window)
        {
            if (window == null || window.actor == null)
            {
                return;
            }

            if (!ActiveWindows.Contains(window))
            {
                ActiveWindows.Add(window);
            }

            AccessoryWindowUi ui = window.GetComponentInChildren<AccessoryWindowUi>(true);
            if (ui == null)
            {
                Transform content = window.transform.Find("Background/Scroll View/Viewport/Content");
                Transform overviewNode = null;
                Transform anchorParent = null;
                Transform anchorAfter = null;

                if (content != null)
                {
                    overviewNode = FindOverviewSection(content);
                    anchorParent = content;
                }

                if (anchorParent == null)
                {
                    UnitEquipmentContainer equipment = window.GetComponentInChildren<UnitEquipmentContainer>(true);
                    if (equipment != null && equipment.gameObject.activeInHierarchy)
                    {
                        anchorParent = equipment.transform.parent;
                        anchorAfter = equipment.transform;
                    }
                    else
                    {
                        anchorParent = FindVisibleMainContent(window);
                        if (anchorParent == null)
                        {
                            anchorParent = window.transform;
                        }
                    }
                }

                GameObject root = AccessoryUiCore.CreateUIObject("AccessorySection", anchorParent);
                if (overviewNode != null)
                {
                    // 挂载在原版“概况”(ui_general:overview) 上方
                    root.transform.SetSiblingIndex(overviewNode.GetSiblingIndex());
                }
                else if (anchorAfter != null)
                {
                    int index = anchorAfter.GetSiblingIndex() + 1;
                    root.transform.SetSiblingIndex(Mathf.Min(index, anchorParent.childCount - 1));
                }

                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = new Vector2(0.5f, 1f);
                rootRect.anchorMax = new Vector2(0.5f, 1f);
                rootRect.pivot = new Vector2(0.5f, 1f);
                rootRect.anchoredPosition = new Vector2(0f, 0f);
                rootRect.sizeDelta = new Vector2(214f, 68f);

                AccessoryUiCore.SetLayoutElement(root, 214f, 68f);
                LayoutElement rootLayoutElement = root.GetComponent<LayoutElement>();
                rootLayoutElement.flexibleWidth = 0f;
                rootLayoutElement.minHeight = 68f;

                LayoutGroup parentLayout = anchorParent.GetComponent<LayoutGroup>();
                if (parentLayout == null && anchorAfter != null)
                {
                    RectTransform eqRect = anchorAfter as RectTransform;
                    if (eqRect != null)
                    {
                        rootRect.anchorMin = eqRect.anchorMin;
                        rootRect.anchorMax = eqRect.anchorMax;
                        rootRect.pivot = new Vector2(eqRect.pivot.x, 1f);
                        rootRect.sizeDelta = new Vector2(eqRect.rect.width > 10f ? eqRect.rect.width : 214f, 68f);
                        rootRect.anchoredPosition = new Vector2(eqRect.anchoredPosition.x, eqRect.anchoredPosition.y - eqRect.rect.height - 4f);
                    }
                }

                ui = root.AddComponent<AccessoryWindowUi>();
                ui.window = window;

                int windowId = window.GetInstanceID();
                if (_loggedWindows.Add(windowId))
                {
                    ModLog.Info("accessory UI attached: anchor=" + DescribePath(anchorParent)
                        + " before=" + DescribePath(overviewNode)
                        + " parentLayout=" + (parentLayout != null ? parentLayout.GetType().Name : "none")
                        + " siblings=" + (anchorParent != null ? anchorParent.childCount : 0));
                }
            }

            ui.Refresh();
            ui.EnsureAccessoryTab();
        }

        /// <summary>在窗口 Content 下查找本地化 key 为 ui_general:overview（概况）的区块节点。</summary>
        private static Transform FindOverviewSection(Transform content)
        {
            if (content == null)
            {
                return null;
            }

            for (int i = 0; i < content.childCount; i++)
            {
                Transform child = content.GetChild(i);
                LocalizedText[] texts = child.GetComponentsInChildren<LocalizedText>(true);
                for (int j = 0; j < texts.Length; j++)
                {
                    if (texts[j] != null && texts[j].key == "ui_general:overview")
                    {
                        return child;
                    }
                }
            }

            return content.Find("content_more_icons");
        }

        private static Transform FindVisibleMainContent(UnitWindow window)
        {
            if (window == null)
            {
                return null;
            }

            StatsWindow stats = window as StatsWindow;
            if (stats != null && stats._stats_rows_container != null)
            {
                Transform t = stats._stats_rows_container.transform;
                if (t.gameObject.activeInHierarchy)
                {
                    return t.parent != null ? t.parent : t;
                }
            }

            return null;
        }

        private static string DescribePath(Transform t)
        {
            if (t == null)
            {
                return "null";
            }

            string path = t.name;
            Transform p = t.parent;
            int depth = 0;
            while (p != null && depth < 4)
            {
                path = p.name + "/" + path;
                p = p.parent;
                depth++;
            }

            return path;
        }

        /// <summary>注册饰品编辑器页签：克隆原版 traits 页签并挂入 WindowMetaTabButtonsContainer。</summary>
        internal void EnsureAccessoryTab()
        {
            if (window == null)
            {
                return;
            }

            WindowMetaTab template = window._button_trait_editor;
            if (template == null)
            {
                return;
            }

            WindowMetaTabButtonsContainer container = template.container;
            if (container == null)
            {
                container = window.GetComponentInChildren<WindowMetaTabButtonsContainer>(true);
            }

            if (container == null)
            {
                return;
            }

            Transform content = window.transform.Find("Background/Scroll View/Viewport/Content");
            if (content == null)
            {
                return;
            }

            ActorAccessoryEditor editor = ActorAccessoryEditor.EnsurePage(window, content);
            if (editor == null)
            {
                return;
            }

            if (_tabSetupDone)
            {
                // 页签与页内容已建立：仅由 EnsurePage 做轻量状态刷新，避免重复克隆/重绑监听
                return;
            }

            Transform page = editor.transform;

            // 饰品栏位区块归属主内容页签，切换页签时随主内容一起隐藏/显示
            WindowMetaTab mainTab = container.tab_default;
            if (mainTab != null && mainTab.tab_elements != null && !mainTab.tab_elements.Contains(transform))
            {
                mainTab.tab_elements.Add(transform);
            }

            Transform tabsParent = template.transform.parent;
            Transform existing = tabsParent != null ? tabsParent.Find("AccessoryTab") : null;
            if (existing == null && tabsParent != null)
            {
                GameObject tabGo = UnityEngine.Object.Instantiate(template.gameObject, tabsParent, false);
                tabGo.name = "AccessoryTab";
                tabGo.SetActive(true);
                existing = tabGo.transform;
            }

            if (existing == null)
            {
                return;
            }

            // 初始位置放在装备编辑器页签按钮下方（同属页签栏）
            if (window._button_equipment_editor != null
                && window._button_equipment_editor.transform != null
                && window._button_equipment_editor.transform.parent == tabsParent)
            {
                existing.SetSiblingIndex(window._button_equipment_editor.transform.GetSiblingIndex() + 1);
            }
            else if (template != null && template.transform != null && template.transform.parent == tabsParent)
            {
                existing.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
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

            // 保留原版特质页签共享的元素（人物头像、状态与特质栏位等），仅替换特质编辑内容节点
            List<Transform> preservedElements = new List<Transform>();
            for (int i = 0; i < tab.tab_elements.Count; i++)
            {
                Transform t = tab.tab_elements[i];
                if (t != null && t.name != "content_traits_editor" && t != page && !preservedElements.Contains(t))
                {
                    preservedElements.Add(t);
                }
            }

            if (template != null && template != tab && template.tab_elements != null)
            {
                for (int i = 0; i < template.tab_elements.Count; i++)
                {
                    Transform t = template.tab_elements[i];
                    if (t != null && t.name != "content_traits_editor" && t != page && !preservedElements.Contains(t))
                    {
                        preservedElements.Add(t);
                    }
                }
            }

            tab.tab_elements.Clear();
            tab.tab_elements.AddRange(preservedElements);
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
                if (texts[i] != null)
                {
                    texts[i].setKeyAndUpdate("accessory.editor.title");
                }
            }

            TipButton tip = existing.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = "accessory.editor.title";
                tip.textOnClickDescription = "accessory.editor.description";
            }

            if (!container._tabs.Contains(tab))
            {
                container._tabs.Add(tab);
            }

            if (!tab.tab_elements.Contains(page))
            {
                container.addTabContent(tab, page);
            }

            container.refillTabsWithContent();

            if (!_tabCallbacksHooked)
            {
                _tabCallbacksHooked = true;
                container.addTabShowCallback(OnContainerTabShow);
            }

            _tabSetupDone = true;

            if (!container.isActiveTab(tab))
            {
                page.gameObject.SetActive(false);
            }
        }

        private void OnContainerTabShow(WindowMetaTab tab)
        {
            ClearDrag();
            Refresh();
            if (window != null)
            {
                Transform content = window.transform.Find("Background/Scroll View/Viewport/Content");
                if (content != null)
                {
                    Transform page = content.Find("content_accessory_editor");
                    if (page != null)
                    {
                        ActorAccessoryEditor editor = page.GetComponent<ActorAccessoryEditor>();
                        if (editor != null)
                        {
                            editor.RefreshForDisplay();
                        }
                    }
                }
            }
        }

        internal static void ShowAccessoryEditorTab(UnitWindow window)
        {
            if (window == null)
            {
                return;
            }

            AccessoryWindowUi ui = window.GetComponentInChildren<AccessoryWindowUi>(true);
            if (ui != null)
            {
                ui.EnsureAccessoryTab();
            }

            WindowMetaTabButtonsContainer container = null;
            if (window._button_trait_editor != null)
            {
                container = window._button_trait_editor.container;
            }

            if (container == null)
            {
                container = window.GetComponentInChildren<WindowMetaTabButtonsContainer>(true);
            }

            if (container == null)
            {
                return;
            }

            for (int i = 0; i < container._tabs.Count; i++)
            {
                WindowMetaTab tab = container._tabs[i];
                if (tab != null && tab.gameObject.name == "AccessoryTab")
                {
                    container.showTab(tab);
                    return;
                }
            }
        }

        /// <summary>当前是否正处于饰品编辑器页签。</summary>
        internal bool IsAccessoryEditorTabActive()
        {
            if (window == null)
            {
                return false;
            }

            WindowMetaTabButtonsContainer container = null;
            if (window._button_trait_editor != null)
            {
                container = window._button_trait_editor.container;
            }

            if (container == null)
            {
                container = window.GetComponentInChildren<WindowMetaTabButtonsContainer>(true);
            }

            if (container == null || container._tabs == null)
            {
                return false;
            }

            for (int i = 0; i < container._tabs.Count; i++)
            {
                WindowMetaTab tab = container._tabs[i];
                if (tab != null && tab.gameObject.name == "AccessoryTab")
                {
                    return container.isActiveTab(tab);
                }
            }

            return false;
        }

        private bool IsMainTabActive()
        {
            if (window == null)
            {
                return true;
            }

            WindowMetaTabButtonsContainer container = null;
            if (window._button_trait_editor != null)
            {
                container = window._button_trait_editor.container;
            }

            if (container == null)
            {
                container = window.GetComponentInChildren<WindowMetaTabButtonsContainer>(true);
            }

            if (container == null || container.tab_default == null)
            {
                return true;
            }

            return container.isActiveTab(container.tab_default);
        }

        internal void Refresh()
        {
            if (this == null || window == null || ShouldDeferSlotRefresh())
            {
                return;
            }

            Actor actor = window.actor;
            if (actor == null || !IsMainTabActive())
            {
                gameObject.SetActive(false);
                return;
            }

            AccessoryUiCore.ClearChildren(transform);

            // 按种类汇总已佩戴饰品（种类按 order 升序、同 order 按注册顺序；含超限槽位）
            List<AccessoryTypeAsset> types = new List<AccessoryTypeAsset>();
            IReadOnlyList<AccessoryTypeAsset> allTypes = AccessoryTypeAssetLibrary.instance.getAll();
            for (int i = 0; i < allTypes.Count; i++)
            {
                types.Add(allTypes[i]);
            }

            List<int> orderIndices = new List<int>();
            for (int i = 0; i < types.Count; i++)
            {
                orderIndices.Add(i);
            }

            orderIndices.Sort((a, b) =>
            {
                int byOrder = types[a].order.CompareTo(types[b].order);
                return byOrder != 0 ? byOrder : a.CompareTo(b);
            });

            List<SlotEntry> entries = new List<SlotEntry>();
            for (int t = 0; t < orderIndices.Count; t++)
            {
                AccessoryTypeAsset typeAsset = types[orderIndices[t]];
                IReadOnlyList<Accessory> worn = actor.getAccessories(typeAsset.id);
                for (int i = 0; i < worn.Count; i++)
                {
                    if (worn[i].asset != null)
                    {
                        entries.Add(new SlotEntry { typeId = typeAsset.id, slot = worn[i].slot, accessory = worn[i], typeAsset = typeAsset });
                    }
                }
            }

            if (entries.Count == 0)
            {
                // 主信息页签：未佩戴任何饰品时隐藏
                gameObject.SetActive(false);
                return;
            }

            entries.Sort((a, b) =>
            {
                int byOrder = a.typeAsset.order.CompareTo(b.typeAsset.order);
                if (byOrder != 0)
                {
                    return byOrder;
                }

                int byType = types.IndexOf(a.typeAsset).CompareTo(types.IndexOf(b.typeAsset));
                if (byType != 0)
                {
                    return byType;
                }

                return a.slot.CompareTo(b.slot);
            });

            gameObject.SetActive(true);

            const int slotsPerRow = 9;
            int totalRows = (entries.Count + slotsPerRow - 1) / slotsPerRow;
            float rootHeight = 48f + (totalRows - 1) * 23f;

            RectTransform rootRect = transform as RectTransform;
            if (rootRect != null)
            {
                rootRect.sizeDelta = new Vector2(214f, rootHeight);
            }

            LayoutElement rootLayout = GetComponent<LayoutElement>();
            if (rootLayout != null)
            {
                rootLayout.preferredHeight = rootHeight;
                rootLayout.minHeight = rootHeight;
            }

            // 标题：与原版“概况”标题居中对齐，并带同款阴影
            LocalizedText title = AccessoryUiCore.CreateText(transform, "Title", "accessory.window.title", 9, TextAnchor.MiddleCenter, Color.white);
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, 0f);
            titleRect.sizeDelta = new Vector2(0f, 22f);
            Shadow titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            titleShadow.effectDistance = new Vector2(1.4f, -1.2f);
            titleShadow.useGraphicAlpha = true;

            // 仅渲染已佩戴饰品：20 格 + 3 像素空隙，每行 9 个自动换行
            for (int i = 0; i < entries.Count; i++)
            {
                SlotEntry entry = entries[i];
                float x = 4f + (i % slotsPerRow) * 23f;
                float y = -27f - (i / slotsPerRow) * 23f;
                GameObject cellGo = CreateSlotCell(transform, entry.typeAsset, entry.typeId, entry.slot, entry.accessory, x, y, actor, window);
                AccessorySlotCell cell = cellGo.AddComponent<AccessorySlotCell>();
                cell.owner = this;
                cell.typeId = entry.typeId;
                cell.slot = entry.slot;
                cell.accessory = entry.accessory;
            }
        }

        /// <summary>创建单个槽位格子（主信息页签与编辑器页签共用；贴图与编辑器按钮一致）。</summary>
        internal static GameObject CreateSlotCell(Transform parent, AccessoryTypeAsset typeAsset, string typeId, int slot, Accessory accessory, float x, float y, Actor actor, UnitWindow window)
        {
            GameObject cellGo = AccessoryUiCore.CreateUIObject("Slot_" + slot, parent);
            RectTransform cellRect = cellGo.GetComponent<RectTransform>();
            cellRect.anchorMin = new Vector2(0f, 1f);
            cellRect.anchorMax = new Vector2(0f, 1f);
            cellRect.pivot = new Vector2(0f, 1f);
            cellRect.anchoredPosition = new Vector2(x, y);
            cellRect.sizeDelta = new Vector2(20f, 20f);

            AccessoryAsset asset = accessory != null ? accessory.asset : null;
            Color bgColor = accessory != null
                ? new Color(1f, 0.72f, 0.1f, 1f)
                : new Color(0.5f, 0.53f, 0.6f, 1f);
            Image bg = cellGo.AddComponent<Image>();
            Sprite customBg = AccessoryUiCore.GetCustomSprite(asset?.path_background);

            if (customBg == null && typeAsset != null)
            {
                customBg = AccessoryUiCore.GetCustomSprite(typeAsset.path_slot_background);
            }

            if (customBg != null)
            {
                bg.sprite = customBg;
                bg.color = Color.white;
            }
            else
            {
                Sprite vanilla = AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_BUTTON);
                if (vanilla != null)
                {
                    bg.sprite = vanilla;
                }

                bg.color = bgColor;
            }

            bg.raycastTarget = true;

            bool empty = accessory == null;
            Sprite iconSprite = AccessoryUiCore.GetCustomSprite(empty ? typeAsset?.path_icon : asset?.path_icon);
            if (iconSprite != null)
            {
                GameObject iconGo = AccessoryUiCore.CreateUIObject("Icon", cellGo.transform);
                RectTransform iconRect = iconGo.GetComponent<RectTransform>();
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(2f, 2f);
                iconRect.offsetMax = new Vector2(-2f, -2f);
                Image icon = iconGo.AddComponent<Image>();
                icon.sprite = iconSprite;
                icon.color = empty ? new Color(1f, 1f, 1f, 0.3f) : Color.white;
                icon.raycastTarget = false;
                icon.preserveAspect = true;
            }

            Image border = AccessoryUiCore.AddBorder(cellGo.transform, asset);
            if (border != null && customBg == null)
            {
                // 默认按钮贴图自带暗金外框，仅保留透明点击区域。
                bg.sprite = null;
                bg.color = Color.clear;
            }
            else if (border == null && !empty)
            {
                Outline outline = cellGo.AddComponent<Outline>();
                outline.effectColor = new Color(1f, 0.95f, 0.35f, 1f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
                outline.useGraphicAlpha = true;
            }

            // TipButton.Start 需要同一对象上有 Button（或 Slider）才会挂接 hover tooltip
            Button cellButton = cellGo.AddComponent<Button>();
            cellButton.targetGraphic = bg;
            cellButton.transition = Selectable.Transition.None;
            cellButton.onClick.AddListener(() => { });

            if (actor != null)
            {
                AccessorySlotClick click = cellGo.AddComponent<AccessorySlotClick>();
                click.actor = actor;
                click.window = window;
                click.accessory = accessory;
            }

            TipButton tip = cellGo.AddComponent<TipButton>();
            if (asset != null)
            {
                // 原版 trait 风格 tooltip（复用 tooltips/tooltip_trait 预制体格式）
                AccessoryAsset tipAsset = asset;
                GameObject tipHost = cellGo;
                int tipWorn = 0;
                if (actor != null)
                {
                    IReadOnlyList<Accessory> wornList = actor.getAccessories(typeId);
                    for (int wi = 0; wi < wornList.Count; wi++)
                    {
                        if (wornList[wi].asset != null && wornList[wi].asset.id == asset.id)
                        {
                            tipWorn++;
                        }
                    }
                }

                tip.hoverAction = () => AccessoryTooltips.ShowFor(tipHost, tipAsset,
                    accessory.is_infinite_durability ? -1 : accessory.durability, tipWorn,
                    pOverLimit: accessory.is_equipped && accessory.wearer != null &&
                        accessory.slot >= accessory.wearer.getAccessoryMaxSlots(accessory.type_id));
            }
            else if (typeAsset != null)
            {
                // 空栏位：展示该栏位可容纳的饰品类型（不设置 description2，避免本地化缺失）
                tip.textOnClick = typeAsset.name;
                tip.textOnClickDescription = typeAsset.name;
            }

            return cellGo;
        }

        // ---------- 拖拽排序 ----------

        internal bool IsDragSource(AccessorySlotCell cell) => cell != null && ReferenceEquals(_dragging, cell);

        internal bool IsDragSource(AccessorySlotCell cell, PointerEventData eventData) =>
            eventData != null && eventData.pointerId == _dragPointerId && IsDragSource(cell);

        // EventSystem 失焦时可能先按最后的射线结果触发 OnDrop，再通知源格失焦。
        private static bool HasInputFocus =>
            Application.isFocused && EventSystem.current != null && EventSystem.current.isFocused;

        internal bool ShouldDeferSlotRefresh()
        {
            if (ReferenceEquals(_dragging, null))
            {
                return false;
            }

            if (_dragging != null && window != null && ReferenceEquals(window.actor, _dragActor))
            {
                return true;
            }

            // 窗口换人或源格已被 Unity 销毁，旧拖拽不能阻塞新内容。
            ClearDrag();
            return false;
        }

        internal void BeginDrag(AccessorySlotCell cell, int pointerId)
        {
            if (window == null || window.actor == null || !HasInputFocus || ShouldDeferSlotRefresh())
            {
                return;
            }

            _dragActor = window.actor;
            _dragging = cell;
            _dragPointerId = pointerId;
            CreateDragGhost(cell);
        }

        internal void UpdateDragGhost(PointerEventData eventData)
        {
            if (_dragGhost == null || eventData == null)
            {
                return;
            }

            RectTransform parentRect = _dragGhost.transform.parent as RectTransform;
            RectTransform ghostRect = _dragGhost.GetComponent<RectTransform>();
            if (parentRect == null || ghostRect == null)
            {
                return;
            }

            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position, eventData.pressEventCamera, out local))
            {
                ghostRect.anchoredPosition = local;
            }
        }

        private void CreateDragGhost(AccessorySlotCell cell)
        {
            Sprite sprite = null;
            Color color = new Color(1f, 1f, 1f, 0.85f);
            AccessoryAsset asset = cell.accessory != null ? cell.accessory.asset : null;
            if (asset != null && !string.IsNullOrEmpty(asset.path_icon))
            {
                sprite = AccessoryUiCore.GetCustomSprite(asset.path_icon);
            }

            if (sprite == null)
            {
                Image cellBg = cell.GetComponent<Image>();
                if (cellBg != null)
                {
                    sprite = cellBg.sprite;
                    color = cellBg.color;
                    color.a = 0.85f;
                }
            }

            GameObject ghost = AccessoryUiCore.CreateUIObject(
                "AccessoryDragGhost",
                window != null && window.transform is RectTransform ? window.transform : transform);
            RectTransform rect = ghost.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(20f, 20f);
            Image img = ghost.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            CanvasGroup cg = ghost.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            ghost.transform.SetAsLastSibling();
            _dragGhost = ghost;
        }

        internal void ClearDrag()
        {
            _dragging = null;
            _dragPointerId = default;
            _dragActor = null;
            if (_dragGhost != null)
            {
                UnityEngine.Object.Destroy(_dragGhost);
            }
            _dragGhost = null;
        }

        internal void FinishDrag(AccessorySlotCell target)
        {
            AccessorySlotCell source = _dragging;
            Actor actor = _dragActor;
            // 先解除保护，允许移动 API 立即刷新；随后到达的 OnEndDrag 不再处理同一手势。
            ClearDrag();

            // 拖拽期间其他模组可能已卸下或替换饰品，不能只凭旧槽号交换。
            if (source != null && target != null && HasInputFocus && target.owner == this && window != null
                && actor != null && ReferenceEquals(window.actor, actor)
                && source.typeId == target.typeId && source.slot != target.slot
                && ReferenceEquals(actor.getAccessoryAt(source.typeId, source.slot), source.accessory)
                && ReferenceEquals(actor.getAccessoryAt(target.typeId, target.slot), target.accessory))
            {
                bool moved = target.accessory == null
                    ? actor.moveAccessoryToSlot(source.accessory, target.slot)
                    : actor.swapAccessorySlots(source.typeId, source.slot, target.slot);
                if (moved)
                {
                    return;
                }
            }

            // 取消或目标失效时没有 API 刷新，只补刷当前窗口的两处栏位。
            AttachOrRefresh(window);
        }

        private struct SlotEntry
        {
            internal string typeId;
            internal int slot;
            internal Accessory accessory;
            internal AccessoryTypeAsset typeAsset;
        }
    }
}
