using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品编辑器：作为人物窗口页签内容（由 WindowMetaTabButtonsContainer 管理显示/隐藏）。
    /// 结构：原版 traits_editor 标题栏 → 说明 → 饰品栏位（渲染所有栏位）→ 按分组渲染所有饰品。
    /// </summary>
    public class ActorAccessoryEditor : MonoBehaviour
    {

        internal Actor actor;
        private UnitWindow _window;
        private Transform _slotsRoot;
        private LayoutElement _slotsLayout;
        private Transform _itemsRoot;
        private LayoutElement _itemsLayout;
        private LayoutElement _pageLayout;
        private RectTransform _contentRect;

        private const float PAGE_WIDTH = 214f;   // 原版 content_traits_editor/tab_title_container_counting 宽度
        private const float DESC_WIDTH = 210f;   // 原版 Description 宽度
        private const float INNER_WIDTH = 206f;  // 页内条目可用宽度
        private const float CELL_SIZE = 20f;
        private const float CELL_GAP = 3f;
        private const float CELL_STEP = 23f;     // 20 格 + 3 像素空隙（一行 9 个）

        private readonly List<ActorAccessoryEditorButton> _buttons = new List<ActorAccessoryEditorButton>();
        private readonly Dictionary<string, List<string>> _savedGroupOrder = new Dictionary<string, List<string>>();
        private string _pendingFocusAssetId;

        /// <summary>跳转到饰品编辑器中指定饰品位置（左键点击栏位饰品）。</summary>
        internal static void FocusAsset(UnitWindow window, string assetId)
        {
            if (window == null || string.IsNullOrEmpty(assetId))
            {
                return;
            }

            AccessoryWindowUi ui = window.GetComponentInChildren<AccessoryWindowUi>(true);

            Transform content = window.transform.Find("Background/Scroll View/Viewport/Content");
            Transform page = content != null ? content.Find("content_accessory_editor") : null;
            ActorAccessoryEditor editor = page != null ? page.GetComponent<ActorAccessoryEditor>() : null;

            // 已在饰品编辑器页签且内容已就绪：跳过页签刷新/重建，直接滚动到目标饰品
            if (editor != null && ui != null && editor.actor == window.actor
                && editor.gameObject.activeInHierarchy && ui.IsAccessoryEditorTabActive())
            {
                editor._pendingFocusAssetId = null;
                editor.StartCoroutine(editor.ScrollToAssetCoroutine(assetId, false));
                return;
            }

            if (ui != null)
            {
                ui.EnsureAccessoryTab();
            }

            if (content == null)
            {
                return;
            }

            page = content.Find("content_accessory_editor");
            editor = page != null ? page.GetComponent<ActorAccessoryEditor>() : null;
            if (editor == null)
            {
                return;
            }

            editor.actor = window.actor;
            editor._pendingFocusAssetId = assetId;

            // 先切换到饰品编辑器页签（激活页内容节点），激活后再启动滚动协程
            AccessoryWindowUi.ShowAccessoryEditorTab(window);
            if (editor != null && editor.gameObject != null && editor.gameObject.activeInHierarchy && editor._pendingFocusAssetId != null)
            {
                editor.StartCoroutine(editor.ScrollToAssetCoroutine(editor._pendingFocusAssetId));
                editor._pendingFocusAssetId = null;
            }
        }

        private System.Collections.IEnumerator ScrollToAssetCoroutine(string assetId, bool waitForLayout = true)
        {
            if (waitForLayout)
            {
                yield return null;
                yield return null;
            }

            if (_itemsRoot == null || _window == null)
            {
                yield break;
            }

            GameObject item = FindItemRecursive(_itemsRoot, "Item_" + assetId);
            if (item == null)
            {
                yield break;
            }

            UnityEngine.UI.ScrollRect scrollRect = null;
            UnityEngine.UI.ScrollRect[] rects = _window.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true);
            for (int i = 0; i < rects.Length; i++)
            {
                if (rects[i] != null && rects[i].content != null && item.transform.IsChildOf(rects[i].content))
                {
                    scrollRect = rects[i];
                    break;
                }
            }

            if (scrollRect == null)
            {
                yield break;
            }

            Canvas.ForceUpdateCanvases();
            RectTransform contentRect = scrollRect.content;
            RectTransform viewportRect = scrollRect.viewport != null ? scrollRect.viewport : scrollRect.transform as RectTransform;
            if (contentRect == null || viewportRect == null)
            {
                yield break;
            }

            RectTransform targetRect = item.transform as RectTransform;
            Vector3 local = contentRect.InverseTransformPoint(targetRect.position);
            float fromTop = contentRect.rect.yMax - local.y;
            float scrollable = contentRect.rect.height - viewportRect.rect.height;
            if (scrollable > 0.01f)
            {
                float distance = fromTop - viewportRect.rect.height * 0.5f;
                distance = Mathf.Clamp(distance, 0f, scrollable);
                float targetNorm = 1f - distance / scrollable;

                // 参考原版 0.3 秒补间滚动，使用 smoothstep 缓动（加速 → 减速）
                float startNorm = scrollRect.verticalNormalizedPosition;
                const float duration = 0.3f;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    float eased = t * t * (3f - 2f * t);
                    scrollRect.verticalNormalizedPosition = Mathf.Lerp(startNorm, targetNorm, eased);
                    yield return null;
                }

                scrollRect.verticalNormalizedPosition = targetNorm;
            }
        }

        private static string GetGroupIdOf(string assetId)
        {
            AccessoryAsset asset = AccessoryAssetLibrary.instance.get(assetId);
            return asset != null ? asset.group_id : "";
        }

        private static GameObject FindItemRecursive(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name)
                {
                    return child.gameObject;
                }

                GameObject found = FindItemRecursive(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>在人物窗口 Content 下创建/获取饰品编辑器页内容节点。</summary>
        internal static ActorAccessoryEditor EnsurePage(UnitWindow window, Transform content)
        {
            if (window == null || content == null)
            {
                return null;
            }

            Transform existing = content.Find("content_accessory_editor");
            ActorAccessoryEditor editor;
            bool isNew = false;
            if (existing == null)
            {
                GameObject page = AccessoryUiCore.CreateUIObject("content_accessory_editor", content);
                RectTransform pageRect = page.GetComponent<RectTransform>();
                pageRect.anchorMin = new Vector2(0.5f, 1f);
                pageRect.anchorMax = new Vector2(0.5f, 1f);
                pageRect.pivot = new Vector2(0.5f, 1f);
                pageRect.anchoredPosition = Vector2.zero;
                pageRect.sizeDelta = new Vector2(PAGE_WIDTH, 140f);

                VerticalLayoutGroup layout = page.AddComponent<VerticalLayoutGroup>();
                layout.childControlWidth = false;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.padding = new RectOffset(0, 0, 0, 0);
                layout.spacing = 3f;

                ContentSizeFitter fitter = page.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                editor = page.AddComponent<ActorAccessoryEditor>();
                editor._contentRect = content as RectTransform;
                editor._pageLayout = page.GetComponent<LayoutElement>();
                if (editor._pageLayout == null)
                {
                    editor._pageLayout = page.AddComponent<LayoutElement>();
                }

                editor.ApplyPageWidth();
                editor.BuildPage(window, content);                isNew = true;
            }
            else
            {
                editor = existing.GetComponent<ActorAccessoryEditor>();
                if (editor == null)
                {
                    editor = existing.gameObject.AddComponent<ActorAccessoryEditor>();
                    editor._contentRect = content as RectTransform;
                    editor._pageLayout = existing.GetComponent<LayoutElement>();
                    if (editor._pageLayout == null)
                    {
                        editor._pageLayout = existing.gameObject.AddComponent<LayoutElement>();
                    }

                    editor.ApplyPageWidth();
                    editor.BuildPage(window, content);
                    isNew = true;
                }
                else if (editor._contentRect == null)
                {
                    editor._contentRect = content as RectTransform;
                    editor._pageLayout = existing.GetComponent<LayoutElement>();
                    if (editor._pageLayout == null)
                    {
                        editor._pageLayout = existing.gameObject.AddComponent<LayoutElement>();
                    }

                    editor.ApplyPageWidth();
                }
            }

            Actor previousActor = editor.actor;
            editor._window = window;
            editor.actor = window.actor;
            if (isNew || previousActor != editor.actor)
            {
                editor.Rebuild();
            }
            else
            {
                // 佩戴/卸下引起的刷新不重建条目按钮，避免点击过程中销毁当前按钮
                editor.RefreshSlotsAndStates();
            }

            return editor;
        }

        private void ApplyPageWidth()
        {
            if (_pageLayout == null)
            {
                return;
            }

            _pageLayout.preferredWidth = PAGE_WIDTH;
            _pageLayout.minWidth = PAGE_WIDTH;
            _pageLayout.flexibleWidth = 0f;
        }

        private void BuildPage(UnitWindow window, Transform content)
        {
            Transform templateTraits = content.Find("content_traits_editor");
            Transform templateTitle = templateTraits != null ? templateTraits.Find("tab_title_container_counting") : null;
            Transform templateDesc = templateTraits != null ? templateTraits.Find("Description") : null;

            // 标题栏：复用原版 traits_editor 的标题栏样式（固定 214 宽）
            if (templateTitle != null)
            {
                GameObject titleClone = UnityEngine.Object.Instantiate(templateTitle.gameObject, transform, false);
                titleClone.name = "tab_title_container_counting";
                titleClone.SetActive(true);
                Transform titleTab = titleClone.transform.Find("title_tab");
                LocalizedText titleText = titleTab != null ? titleTab.GetComponent<LocalizedText>() : null;
                if (titleText != null)
                {
                    titleText.setKeyAndUpdate("accessory.editor.title");
                }
                else
                {
                    LocalizedText[] texts = titleClone.GetComponentsInChildren<LocalizedText>(true);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        if (texts[i] != null && texts[i].key == "traits")
                        {
                            texts[i].setKeyAndUpdate("accessory.editor.title");
                        }
                    }
                }

                Transform counter = titleClone.transform.Find("title_tab_counter");
                if (counter != null)
                {
                    counter.gameObject.SetActive(false);
                }

                titleClone.GetComponent<RectTransform>().sizeDelta = new Vector2(PAGE_WIDTH, 22f);
                LayoutElement titleLayout = AccessoryUiCore.SetLayoutElement(titleClone, PAGE_WIDTH, 22f);
                titleLayout.flexibleWidth = 0f;
            }
            else
            {
                LocalizedText title = AccessoryUiCore.CreateText(transform, "Title", "accessory.editor.title", 16, TextAnchor.MiddleCenter, Color.white);
                title.GetComponent<RectTransform>().sizeDelta = new Vector2(PAGE_WIDTH, 22f);
                LayoutElement titleLayout = AccessoryUiCore.SetLayoutElement(title.gameObject, PAGE_WIDTH, 22f);
                titleLayout.flexibleWidth = 0f;
            }

            // 说明：复用原版 traits_editor 的 Description 样式（固定 210 宽）
            if (templateDesc != null)
            {
                GameObject descClone = UnityEngine.Object.Instantiate(templateDesc.gameObject, transform, false);
                descClone.name = "Description";
                descClone.SetActive(true);
                LocalizedText[] descTexts = descClone.GetComponentsInChildren<LocalizedText>(true);
                for (int i = 0; i < descTexts.Length; i++)
                {
                    if (descTexts[i] != null)
                    {
                        descTexts[i].setKeyAndUpdate("accessory.editor.description");
                    }
                }

                descClone.GetComponent<RectTransform>().sizeDelta = new Vector2(DESC_WIDTH, 23f);
                LayoutElement descLayout = AccessoryUiCore.SetLayoutElement(descClone, DESC_WIDTH, 23f);
                descLayout.flexibleWidth = 0f;
            }

            // 饰品栏位：位于说明下方、饰品分组列表上方，渲染所有栏位
            GameObject slots = AccessoryUiCore.CreateUIObject("AccessorySlots", transform);
            slots.GetComponent<RectTransform>().sizeDelta = new Vector2(INNER_WIDTH, CELL_SIZE);
            _slotsLayout = AccessoryUiCore.SetLayoutElement(slots, INNER_WIDTH, CELL_SIZE);
            _slotsLayout.flexibleWidth = 0f;
            _slotsRoot = slots.transform;

            // 分组列表
            GameObject items = AccessoryUiCore.CreateUIObject("Items", transform);
            items.GetComponent<RectTransform>().sizeDelta = new Vector2(INNER_WIDTH, 60f);
            _itemsLayout = AccessoryUiCore.SetLayoutElement(items, INNER_WIDTH, 60f);
            _itemsLayout.flexibleWidth = 0f;
            VerticalLayoutGroup itemsLayout = items.AddComponent<VerticalLayoutGroup>();
            itemsLayout.childControlWidth = false;
            itemsLayout.childControlHeight = true;
            itemsLayout.childForceExpandWidth = false;
            itemsLayout.childForceExpandHeight = false;
            itemsLayout.childAlignment = TextAnchor.UpperCenter;
            itemsLayout.spacing = 4f;
            _itemsRoot = items.transform;
        }

        private readonly Dictionary<string, int> _displayedLimits = new Dictionary<string, int>();
        private int _itemsVersion;

        // 外部特质/状态可能在窗口打开期间变化。只在可见编辑器比较上限，不在原版属性计算线程操作 UI。
        private void LateUpdate()
        {
            if (actor == null || _slotsRoot == null || _window == null || _window.actor != actor)
            {
                return;
            }

            if (_itemsVersion != AccessoryUi.EditorVersion)
            {
                RebuildItems();
            }

            var types = AccessoryTypeAssetLibrary.instance.list;
            var comp = AccessoryRuntime.GetComponentRaw(actor, false);
            for (int i = 0; i < types.Count; i++)
            {
                string id = types[i].id;
                if (!_displayedLimits.TryGetValue(id, out int old) || old != AccessoryComponent.GetMaxSlots(actor, id, comp))
                {
                    RefreshSlotsAndStates();
                    break;
                }
            }
        }

        /// <summary>刷新饰品栏位（编辑器页签：渲染所有种类全部栏位，含空位）。</summary>
        private bool RefreshSlots()
        {
            if (_slotsRoot == null)
            {
                return false;
            }

            // 全局刷新、页签重建和 LateUpdate 都必须在清空格子前检查拖拽。
            AccessoryWindowUi owner = _window != null ? _window.GetComponentInChildren<AccessoryWindowUi>(true) : null;
            if (owner != null && owner.ShouldDeferSlotRefresh())
            {
                return false;
            }

            AccessoryUiCore.ClearChildren(_slotsRoot);
            _displayedLimits.Clear();

            if (actor == null)
            {
                _slotsRoot.gameObject.SetActive(false);
                return true;
            }

            List<AccessoryTypeAsset> types = new List<AccessoryTypeAsset>();
            IReadOnlyList<AccessoryTypeAsset> allTypes = AccessoryTypeAssetLibrary.instance.getAll();
            for (int i = 0; i < allTypes.Count; i++)
            {
                types.Add(allTypes[i]);
            }

            SortByOrder(types, t => t.order);

            int perRow = Mathf.Max(1, (int)((INNER_WIDTH + CELL_GAP) / CELL_STEP));
            int index = 0;
            for (int t = 0; t < types.Count; t++)
            {
                AccessoryTypeAsset typeAsset = types[t];
                int maxSlots = actor.getAccessoryMaxSlots(typeAsset.id);
                _displayedLimits[typeAsset.id] = maxSlots;
                IReadOnlyList<Accessory> worn = actor.getAccessories(typeAsset.id);
                Dictionary<int, Accessory> wornBySlot = new Dictionary<int, Accessory>();
                for (int i = 0; i < worn.Count; i++)
                {
                    wornBySlot[worn[i].slot] = worn[i];
                }

                for (int slot = 0; slot < maxSlots; slot++)
                {
                    wornBySlot.TryGetValue(slot, out Accessory acc);
                    float x = (index % perRow) * CELL_STEP;
                    float y = -(index / perRow) * CELL_STEP;
                    GameObject cellGo = AccessoryWindowUi.CreateSlotCell(_slotsRoot, typeAsset, typeAsset.id, slot, acc, x, y, actor, _window);
                    AttachSlotCell(cellGo, owner, typeAsset.id, slot, acc);
                    index++;
                }

                // 超限槽位（已佩戴但超出当前上限）同样渲染
                List<Accessory> overLimit = new List<Accessory>();
                for (int i = 0; i < worn.Count; i++)
                {
                    if (worn[i].slot >= maxSlots)
                    {
                        overLimit.Add(worn[i]);
                    }
                }

                overLimit.Sort((a, b) => a.slot.CompareTo(b.slot));
                for (int i = 0; i < overLimit.Count; i++)
                {
                    float x = (index % perRow) * CELL_STEP;
                    float y = -(index / perRow) * CELL_STEP;
                    GameObject cellGo = AccessoryWindowUi.CreateSlotCell(_slotsRoot, typeAsset, typeAsset.id, overLimit[i].slot, overLimit[i], x, y, actor, _window);
                    AttachSlotCell(cellGo, owner, typeAsset.id, overLimit[i].slot, overLimit[i]);
                    index++;
                }
            }

            int rows = index == 0 ? 0 : (index + perRow - 1) / perRow;
            float height = rows == 0 ? 0f : rows * CELL_SIZE + (rows - 1) * CELL_GAP;
            _slotsRoot.gameObject.SetActive(rows > 0);
            if (_slotsLayout != null)
            {
                _slotsLayout.preferredHeight = height > 0f ? height : 0f;
                _slotsLayout.minHeight = height > 0f ? height : 0f;
            }
            return true;
        }

        internal void RefreshForDisplay()
        {
            Rebuild();
            if (!string.IsNullOrEmpty(_pendingFocusAssetId) && gameObject != null && gameObject.activeInHierarchy)
            {
                string assetId = _pendingFocusAssetId;
                _pendingFocusAssetId = null;
                StartCoroutine(ScrollToAssetCoroutine(assetId));
            }
        }

        /// <summary>轻量刷新：仅重建上方栏位与按钮状态，不重建条目按钮。</summary>
        internal void RefreshSlotsAndStates()
        {
            if (RefreshSlots())
            {
                RefreshStates();
            }
        }

        /// <summary>打开饰品编辑器页签。</summary>
        public static void Show(Actor actor, Transform parent)
        {
            if (actor == null)
            {
                return;
            }

            UnitWindow window = ResolveWindow(actor, parent);
            if (window != null)
            {
                AccessoryWindowUi.ShowAccessoryEditorTab(window);
            }
        }

        /// <summary>打开饰品编辑器页签（自动查找窗口）。</summary>
        public static void Show(Actor actor)
        {
            Show(actor, null);
        }

        public static void Toggle(Actor actor, Transform parent)
        {
            Show(actor, parent);
        }

        private static UnitWindow ResolveWindow(Actor actor, Transform parent)
        {
            if (parent != null)
            {
                UnitWindow fromParent = parent.GetComponentInParent<UnitWindow>();
                if (fromParent != null)
                {
                    return fromParent;
                }
            }

            UnitWindow[] windows = Resources.FindObjectsOfTypeAll<UnitWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null && windows[i].actor == actor)
                {
                    return windows[i];
                }
            }

            return null;
        }

        private static void AttachSlotCell(GameObject cellGo, AccessoryWindowUi owner, string typeId, int slot, Accessory accessory)
        {
            if (cellGo == null || owner == null)
            {
                return;
            }

            AccessorySlotCell cell = cellGo.AddComponent<AccessorySlotCell>();
            cell.owner = owner;
            cell.typeId = typeId;
            cell.slot = slot;
            cell.accessory = accessory;
        }

        internal void RefreshStates()
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i] != null)
                {
                    _buttons[i].RefreshState();
                }
            }
        }

        private void CaptureCurrentOrder()
        {
            if (_itemsRoot == null)
            {
                return;
            }

            for (int i = 0; i < _itemsRoot.childCount; i++)
            {
                Transform groove = _itemsRoot.GetChild(i);
                if (groove == null || !groove.name.StartsWith("Groove_"))
                {
                    continue;
                }

                string groupId = groove.name.Substring("Groove_".Length);
                List<string> order = new List<string>();
                for (int j = 0; j < groove.childCount; j++)
                {
                    Transform item = groove.GetChild(j);
                    if (item != null && item.name.StartsWith("Item_"))
                    {
                        order.Add(item.name.Substring("Item_".Length));
                    }
                }

                if (order.Count > 0)
                {
                    _savedGroupOrder[groupId] = order;
                }
            }
        }

        internal void Rebuild()
        {
            RefreshSlots();
            RebuildItems();
        }

        private void RebuildItems()
        {
            if (_itemsRoot == null)
            {
                return;
            }

            _itemsVersion = AccessoryUi.EditorVersion;
            CaptureCurrentOrder();
            _buttons.Clear();
            AccessoryUiCore.ClearChildren(_itemsRoot);

            List<AccessoryAssetGroup> groups = new List<AccessoryAssetGroup>();
            IReadOnlyList<AccessoryAssetGroup> allGroups = AccessoryAssetGroupLibrary.instance.getAll();
            for (int i = 0; i < allGroups.Count; i++)
            {
                groups.Add(allGroups[i]);
            }

            SortByOrder(groups, g => g.order);

            List<AccessoryAsset> assets = new List<AccessoryAsset>();
            IReadOnlyList<AccessoryAsset> allAssets = AccessoryAssetLibrary.instance.getAll();
            for (int i = 0; i < allAssets.Count; i++)
            {
                assets.Add(allAssets[i]);
            }

            SortByOrder(assets, a => a.order);

            // 凹槽固定 206 宽：2 边距 + 7 列 28×28 格子 + 6 个 1 像素间距 = 206
            float gridWidth = 206f;

            float totalHeight = 0f;
            for (int g = 0; g < groups.Count; g++)
            {
                AccessoryAssetGroup group = groups[g];
                // 跳过内部回退用的占位默认分组，不在编辑器中展示
                if (group.id == AccessoryAssetGroupLibrary.DEFAULT_GROUP_ID)
                {
                    continue;
                }

                List<AccessoryAsset> inGroup = new List<AccessoryAsset>();
                for (int i = 0; i < assets.Count; i++)
                {
                    if (assets[i].group_id == group.id)
                    {
                        inGroup.Add(assets[i]);
                    }
                }

                // 参考 traits_editor 的分组样式：居中分组标题，使用原版字体与 group.color
                GameObject header = AccessoryUiCore.CreateUIObject("Group_" + group.id, _itemsRoot);
                AccessoryUiCore.SetLayoutElement(header, gridWidth, 22f);
                header.GetComponent<RectTransform>().sizeDelta = new Vector2(gridWidth, 22f);
                LocalizedText headerText = AccessoryUiCore.CreateText(
                    header.transform,
                    "Name",
                    group.name,
                    10,
                    TextAnchor.MiddleCenter,
                    AccessoryUiCore.ParseColor(group.color, Color.white));
                RectTransform headerTextRect = headerText.GetComponent<RectTransform>();
                headerTextRect.anchorMin = Vector2.zero;
                headerTextRect.anchorMax = Vector2.one;
                headerTextRect.offsetMin = Vector2.zero;
                headerTextRect.offsetMax = Vector2.zero;

                // 参考原版标题文字阴影
                Shadow headerShadow = headerText.gameObject.AddComponent<Shadow>();
                headerShadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
                headerShadow.effectDistance = new Vector2(1.4f, -1.2f);
                headerShadow.useGraphicAlpha = true;

                totalHeight += 22f + 4f;

                // 凹槽：原版 windowInnerSliced 背景 + GridLayoutGroupExtended（支持 DraggableLayoutElement 拖拽排序）
                int grooveColumns = 9;
                int rows = inGroup.Count == 0 ? 0 : (inGroup.Count + grooveColumns - 1) / grooveColumns;
                float grooveHeight = rows == 0 ? 8f : rows * 20f + (rows - 1) * 2f + 8f;

                GameObject groove = AccessoryUiCore.CreateUIObject("Groove_" + group.id, _itemsRoot);
                AccessoryUiCore.SetLayoutElement(groove, gridWidth, grooveHeight);
                groove.GetComponent<RectTransform>().sizeDelta = new Vector2(gridWidth, grooveHeight);
                // 凹槽背景：独立子节点贴图，避免与布局组件同对象导致不渲染
                GameObject grooveBgGo = AccessoryUiCore.CreateUIObject("GrooveBg", groove.transform);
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

                // 浅色凹槽背景，确保在窗口底色上可见
                grooveBg.color = new Color(0.86f, 0.86f, 0.88f, 1f);
                grooveBg.raycastTarget = false;

                LayoutGroupExt.GridLayoutGroupExtended gridLayout = groove.AddComponent<LayoutGroupExt.GridLayoutGroupExtended>();
                gridLayout.cellSize = new Vector2(20f, 20f);
                gridLayout.spacing = new Vector2(2f, 2f);
                gridLayout.constraint = LayoutGroupExt.GridLayoutGroupExtended.Constraint.FixedColumnCount;
                gridLayout.constraintCount = grooveColumns;
                gridLayout.childAlignment = TextAnchor.UpperLeft;
                gridLayout.padding = new RectOffset(5, 5, 4, 4);

                // 应用拖拽保存的顺序
                List<string> savedOrder;
                if (_savedGroupOrder.TryGetValue(group.id, out savedOrder) && savedOrder != null && savedOrder.Count > 0)
                {
                    inGroup.Sort((a, b) =>
                    {
                        int ia = savedOrder.IndexOf(a.id);
                        int ib = savedOrder.IndexOf(b.id);
                        if (ia < 0 && ib < 0)
                        {
                            return 0;
                        }

                        if (ia < 0)
                        {
                            return 1;
                        }

                        if (ib < 0)
                        {
                            return -1;
                        }

                        return ia.CompareTo(ib);
                    });
                }

                for (int i = 0; i < inGroup.Count; i++)
                {
                    AccessoryAsset asset = inGroup[i];
                    GameObject cell = AccessoryUiCore.CreateUIObject("Item_" + asset.id, groove.transform);
                    cell.GetComponent<RectTransform>().sizeDelta = new Vector2(20f, 20f);
                    ActorAccessoryEditorButton button = cell.AddComponent<ActorAccessoryEditorButton>();
                    button.Init(this, asset);
                    cell.AddComponent<DraggableLayoutElement>();
                    _buttons.Add(button);
                }

                totalHeight += grooveHeight + 4f;
            }

            if (_itemsLayout != null)
            {
                _itemsLayout.preferredHeight = totalHeight > 0f ? totalHeight : 0f;
                _itemsLayout.minHeight = totalHeight > 0f ? totalHeight : 0f;
            }
        }

        private static void SortByOrder<T>(List<T> list, Func<T, int> orderGetter)
        {
            List<int> indices = new List<int>();
            for (int i = 0; i < list.Count; i++)
            {
                indices.Add(i);
            }

            indices.Sort((a, b) =>
            {
                int byOrder = orderGetter(list[a]).CompareTo(orderGetter(list[b]));
                return byOrder != 0 ? byOrder : a.CompareTo(b);
            });

            List<T> sorted = new List<T>();
            for (int i = 0; i < indices.Count; i++)
            {
                sorted.Add(list[indices[i]]);
            }

            list.Clear();
            list.AddRange(sorted);
        }
    }
}
