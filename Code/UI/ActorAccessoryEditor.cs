using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品编辑器：作为人物窗口页签内容（由 WindowMetaTabButtonsContainer 管理显示/隐藏），
    /// 样式复用原版 traits_editor 的标题栏与说明节点。
    /// </summary>
    public class ActorAccessoryEditor : MonoBehaviour
    {
        private static readonly List<ActorAccessoryEditor> _open = new List<ActorAccessoryEditor>();

        internal Actor actor;
        private UnitWindow _window;
        private Transform _itemsRoot;
        private LayoutElement _itemsLayout;
        private LayoutElement _pageLayout;
        private RectTransform _contentRect;
        private const float PAGE_WIDTH = 214f;   // 原版 content_traits_editor/tab_title_container_counting 宽度
        private const float DESC_WIDTH = 210f;   // 原版 Description 宽度
        private const float INNER_WIDTH = 206f;  // 页内条目可用宽度
        private float _availableWidth = INNER_WIDTH;
        private readonly List<ActorAccessoryEditorButton> _buttons = new List<ActorAccessoryEditorButton>();

        /// <summary>在人物窗口 Content 下创建/获取饰品编辑器页内容节点。</summary>
        internal static ActorAccessoryEditor EnsurePage(UnitWindow window, Transform content)
        {
            if (window == null || content == null)
            {
                return null;
            }

            Transform existing = content.Find("content_accessory_editor");
            ActorAccessoryEditor editor;
            if (existing == null)
            {
                GameObject page = AccessoryUiCore.CreateUIObject("content_accessory_editor", content);
                RectTransform pageRect = page.GetComponent<RectTransform>();
                pageRect.anchorMin = new Vector2(0.5f, 1f);
                pageRect.anchorMax = new Vector2(0.5f, 1f);
                pageRect.pivot = new Vector2(0.5f, 1f);
                pageRect.anchoredPosition = Vector2.zero;
                pageRect.sizeDelta = new Vector2(PAGE_WIDTH, 120f);

                VerticalLayoutGroup layout = page.AddComponent<VerticalLayoutGroup>();
                layout.childControlWidth = false;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.padding = new RectOffset(0, 0, 4, 4);
                layout.spacing = 4f;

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
                editor.BuildPage(window, content);
                _open.Add(editor);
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
                    _open.Add(editor);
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

            editor._window = window;
            editor.actor = window.actor;
            editor._availableWidth = INNER_WIDTH;
            editor.Rebuild();
            return editor;
        }

        private void BuildPage(UnitWindow window, Transform content)
        {
            Transform templateTraits = content.Find("content_traits_editor");
            Transform templateTitle = templateTraits != null ? templateTraits.Find("tab_title_container_counting") : null;
            Transform templateDesc = templateTraits != null ? templateTraits.Find("Description") : null;

            // 标题栏：复用原版 traits_editor 的标题栏样式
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

            // 说明：复用原版 traits_editor 的 Description 样式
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

            GameObject items = AccessoryUiCore.CreateUIObject("Items", transform);
            items.GetComponent<RectTransform>().sizeDelta = new Vector2(INNER_WIDTH, 60f);
            _itemsLayout = AccessoryUiCore.SetLayoutElement(items, INNER_WIDTH, 60f);
            _itemsLayout.flexibleWidth = 0f;
            VerticalLayoutGroup itemsLayout = items.AddComponent<VerticalLayoutGroup>();
            itemsLayout.childControlWidth = true;
            itemsLayout.childControlHeight = true;
            itemsLayout.childForceExpandWidth = true;
            itemsLayout.childForceExpandHeight = false;
            itemsLayout.spacing = 4f;
            _itemsRoot = items.transform;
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

        internal static void RefreshAllEditors()
        {
            for (int i = _open.Count - 1; i >= 0; i--)
            {
                if (_open[i] == null)
                {
                    _open.RemoveAt(i);
                    continue;
                }

                _open[i].RefreshStates();
            }
        }

        private void OnDestroy()
        {
            _open.Remove(this);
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

        internal void Rebuild()
        {
            if (_itemsRoot == null)
            {
                return;
            }

            _buttons.Clear();
            AccessoryUiCore.ClearChildren(_itemsRoot);

            List<AccessoryAssetGroup> groups = new List<AccessoryAssetGroup>();
            IReadOnlyList<AccessoryAssetGroup> allGroups = AccessoryAssetGroupLibrary.instance.getAll();
            for (int i = 0; i < allGroups.Count; i++)
            {
                groups.Add(allGroups[i]);
            }

            SortByOrder(groups);

            List<AccessoryAsset> assets = new List<AccessoryAsset>();
            IReadOnlyList<AccessoryAsset> allAssets = AccessoryAssetLibrary.instance.getAll();
            for (int i = 0; i < allAssets.Count; i++)
            {
                assets.Add(allAssets[i]);
            }

            SortAssets(assets);

            float width = INNER_WIDTH;
            _availableWidth = width;
            if (_pageLayout != null)
            {
                _pageLayout.preferredWidth = PAGE_WIDTH;
                _pageLayout.minWidth = PAGE_WIDTH;
            }

            int columns = Mathf.Max(1, (int)((width + 4f) / 42f));
            float gridWidth = columns * 38f + (columns - 1) * 4f;

            float totalHeight = 0f;
            for (int g = 0; g < groups.Count; g++)
            {
                AccessoryAssetGroup group = groups[g];
                List<AccessoryAsset> inGroup = new List<AccessoryAsset>();
                for (int i = 0; i < assets.Count; i++)
                {
                    if (assets[i].group_id == group.id)
                    {
                        inGroup.Add(assets[i]);
                    }
                }

                if (inGroup.Count == 0)
                {
                    continue;
                }

                GameObject header = AccessoryUiCore.CreateUIObject("Group_" + group.id, _itemsRoot);
                AccessoryUiCore.SetLayoutElement(header, gridWidth, 20f);
                header.GetComponent<LayoutElement>().flexibleWidth = 1f;
                header.GetComponent<RectTransform>().sizeDelta = new Vector2(gridWidth, 20f);
                LocalizedText headerText = AccessoryUiCore.CreateText(
                    header.transform,
                    "Name",
                    group.name,
                    13,
                    TextAnchor.MiddleLeft,
                    AccessoryUiCore.ParseColor(group.color, Color.white));
                RectTransform headerTextRect = headerText.GetComponent<RectTransform>();
                headerTextRect.anchorMin = Vector2.zero;
                headerTextRect.anchorMax = Vector2.one;
                headerTextRect.offsetMin = Vector2.zero;
                headerTextRect.offsetMax = Vector2.zero;

                int rows = (inGroup.Count + columns - 1) / columns;
                float gridHeight = rows * 42f;

                GameObject grid = AccessoryUiCore.CreateUIObject("Rows_" + group.id, _itemsRoot);
                AccessoryUiCore.SetLayoutElement(grid, gridWidth, gridHeight);
                grid.GetComponent<LayoutElement>().flexibleWidth = 0f;
                grid.GetComponent<RectTransform>().sizeDelta = new Vector2(gridWidth, gridHeight);
                GridLayoutGroup gridLayout = grid.AddComponent<GridLayoutGroup>();
                gridLayout.cellSize = new Vector2(38f, 38f);
                gridLayout.spacing = new Vector2(4f, 4f);
                gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gridLayout.constraintCount = columns;

                for (int i = 0; i < inGroup.Count; i++)
                {
                    AccessoryAsset asset = inGroup[i];
                    GameObject cell = AccessoryUiCore.CreateUIObject("Item_" + asset.id, grid.transform);
                    ActorAccessoryEditorButton button = cell.AddComponent<ActorAccessoryEditorButton>();
                    button.Init(this, asset);
                    _buttons.Add(button);
                }

                totalHeight += 20f + 4f + gridHeight + 4f;
            }

            if (_itemsLayout != null)
            {
                _itemsLayout.preferredHeight = totalHeight > 0f ? totalHeight : 60f;
                _itemsLayout.minHeight = totalHeight > 0f ? totalHeight : 60f;
                _itemsLayout.preferredWidth = width;
                _itemsLayout.minWidth = 0f;
            }
        }

        private static void SortByOrder(List<AccessoryAssetGroup> groups)
        {
            List<int> indices = new List<int>();
            for (int i = 0; i < groups.Count; i++)
            {
                indices.Add(i);
            }

            indices.Sort((a, b) =>
            {
                int byOrder = groups[a].order.CompareTo(groups[b].order);
                return byOrder != 0 ? byOrder : a.CompareTo(b);
            });

            List<AccessoryAssetGroup> sorted = new List<AccessoryAssetGroup>();
            for (int i = 0; i < indices.Count; i++)
            {
                sorted.Add(groups[indices[i]]);
            }

            groups.Clear();
            groups.AddRange(sorted);
        }

        private static void SortAssets(List<AccessoryAsset> assets)
        {
            List<int> indices = new List<int>();
            for (int i = 0; i < assets.Count; i++)
            {
                indices.Add(i);
            }

            indices.Sort((a, b) =>
            {
                int byOrder = assets[a].order.CompareTo(assets[b].order);
                return byOrder != 0 ? byOrder : a.CompareTo(b);
            });

            List<AccessoryAsset> sorted = new List<AccessoryAsset>();
            for (int i = 0; i < indices.Count; i++)
            {
                sorted.Add(assets[indices[i]]);
            }

            assets.Clear();
            assets.AddRange(sorted);
        }
    }
}
