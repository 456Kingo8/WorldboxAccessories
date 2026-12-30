using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品编辑器：作为人物窗口页签内容（由 WindowMetaTabButtonsContainer 管理显示/隐藏），
    /// 样式复用原版 traits_editor 的标题栏与说明节点；内部采用显式锚点布局，避免依赖父级布局组。
    /// </summary>
    public class ActorAccessoryEditor : MonoBehaviour
    {
        private static readonly List<ActorAccessoryEditor> _open = new List<ActorAccessoryEditor>();

        internal Actor actor;
        private UnitWindow _window;
        private RectTransform _pageRect;
        private LayoutElement _pageLayout;
        private RectTransform _contentRect;
        private RectTransform _itemsRect;
        private float _availableWidth = 220f;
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
                pageRect.anchorMin = new Vector2(0f, 1f);
                pageRect.anchorMax = new Vector2(1f, 1f);
                pageRect.pivot = new Vector2(0.5f, 1f);
                pageRect.anchoredPosition = Vector2.zero;
                pageRect.sizeDelta = new Vector2(0f, 140f);

                LayoutElement pageLayout = page.AddComponent<LayoutElement>();
                pageLayout.preferredWidth = 400f;
                pageLayout.flexibleWidth = 1f;
                pageLayout.preferredHeight = 140f;
                pageLayout.minHeight = 140f;

                editor = page.AddComponent<ActorAccessoryEditor>();
                editor._pageRect = pageRect;
                editor._pageLayout = pageLayout;
                editor._contentRect = content as RectTransform;
                editor.BuildPage(content);
                _open.Add(editor);
            }
            else
            {
                editor = existing.GetComponent<ActorAccessoryEditor>();
                if (editor == null)
                {
                    editor = existing.gameObject.AddComponent<ActorAccessoryEditor>();
                    editor._pageRect = existing as RectTransform;
                    editor._pageLayout = existing.GetComponent<LayoutElement>();
                    if (editor._pageLayout == null)
                    {
                        editor._pageLayout = existing.gameObject.AddComponent<LayoutElement>();
                        editor._pageLayout.flexibleWidth = 1f;
                    }

                    editor._contentRect = content as RectTransform;
                    editor.BuildPage(content);
                    _open.Add(editor);
                }
                else if (editor._contentRect == null)
                {
                    editor._contentRect = content as RectTransform;
                    editor._pageRect = existing as RectTransform;
                }
            }

            editor._window = window;
            editor.actor = window.actor;
            editor.SyncWidth();
            editor.Rebuild();
            return editor;
        }

        private static void SetTopRect(GameObject go, float y, float height)
        {
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(0f, height);
        }

        private void BuildPage(Transform content)
        {
            Transform templateTraits = content != null ? content.Find("content_traits_editor") : null;
            Transform templateTitle = templateTraits != null ? templateTraits.Find("tab_title_container_counting") : null;
            Transform templateDesc = templateTraits != null ? templateTraits.Find("Description") : null;

            // 标题栏：复用原版 traits_editor 的标题栏样式（显式铺满页宽）
            if (templateTitle != null)
            {
                GameObject titleClone = UnityEngine.Object.Instantiate(templateTitle.gameObject, transform, false);
                titleClone.name = "tab_title_container_counting";
                titleClone.SetActive(true);
                LayoutElement oldLayout = titleClone.GetComponent<LayoutElement>();
                if (oldLayout != null)
                {
                    UnityEngine.Object.Destroy(oldLayout);
                }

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

                SetTopRect(titleClone, 0f, 26f);
            }
            else
            {
                GameObject titleGo = AccessoryUiCore.CreateText(transform, "Title", "accessory.editor.title", 16, TextAnchor.MiddleCenter, Color.white).gameObject;
                SetTopRect(titleGo, 0f, 24f);
            }

            // 说明：复用原版 traits_editor 的 Description 样式
            if (templateDesc != null)
            {
                GameObject descClone = UnityEngine.Object.Instantiate(templateDesc.gameObject, transform, false);
                descClone.name = "Description";
                descClone.SetActive(true);
                LayoutElement oldLayout = descClone.GetComponent<LayoutElement>();
                if (oldLayout != null)
                {
                    UnityEngine.Object.Destroy(oldLayout);
                }

                LocalizedText[] descTexts = descClone.GetComponentsInChildren<LocalizedText>(true);
                for (int i = 0; i < descTexts.Length; i++)
                {
                    if (descTexts[i] != null)
                    {
                        descTexts[i].setKeyAndUpdate("accessory.editor.description");
                    }
                }

                SetTopRect(descClone, -28f, 22f);
            }

            GameObject items = AccessoryUiCore.CreateUIObject("Items", transform);
            _itemsRect = items.GetComponent<RectTransform>();
            _itemsRect.anchorMin = new Vector2(0f, 1f);
            _itemsRect.anchorMax = new Vector2(1f, 1f);
            _itemsRect.pivot = new Vector2(0.5f, 1f);
            _itemsRect.anchoredPosition = new Vector2(0f, -52f);
            _itemsRect.sizeDelta = new Vector2(0f, 60f);
        }

        private bool SyncWidth()
        {
            if (_contentRect == null)
            {
                return false;
            }

            float width = _contentRect.rect.width;
            if (width < 20f)
            {
                return false;
            }

            width -= 12f;
            if (width < 120f)
            {
                width = 120f;
            }

            if (Mathf.Abs(width - _availableWidth) > 1f)
            {
                _availableWidth = width;
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (SyncWidth() && actor != null)
            {
                Rebuild();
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
            if (_itemsRect == null)
            {
                return;
            }

            _buttons.Clear();
            AccessoryUiCore.ClearChildren(_itemsRect);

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

            float width = _availableWidth;
            int columns = Mathf.Max(1, (int)((width + 4f) / 42f));
            float gridWidth = columns * 38f + (columns - 1) * 4f;

            float y = 0f;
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

                // 分组标题：显式拉伸整行，文字左对齐
                GameObject header = AccessoryUiCore.CreateUIObject("Group_" + group.id, _itemsRect);
                RectTransform headerRect = header.GetComponent<RectTransform>();
                headerRect.anchorMin = new Vector2(0f, 1f);
                headerRect.anchorMax = new Vector2(1f, 1f);
                headerRect.pivot = new Vector2(0.5f, 1f);
                headerRect.anchoredPosition = new Vector2(0f, -y);
                headerRect.sizeDelta = new Vector2(0f, 20f);

                LocalizedText headerText = AccessoryUiCore.CreateText(
                    header.transform,
                    "Name",
                    group.name,
                    13,
                    TextAnchor.MiddleLeft,
                    AccessoryUiCore.ParseColor(group.color, Color.white));
                Text headerTextComp = headerText.GetComponent<Text>();
                if (headerTextComp != null)
                {
                    headerTextComp.alignment = TextAnchor.MiddleLeft;
                }

                RectTransform headerTextRect = headerText.GetComponent<RectTransform>();
                headerTextRect.anchorMin = Vector2.zero;
                headerTextRect.anchorMax = Vector2.one;
                headerTextRect.offsetMin = new Vector2(4f, 0f);
                headerTextRect.offsetMax = Vector2.zero;

                int rows = (inGroup.Count + columns - 1) / columns;
                float gridHeight = rows * 42f;

                // 格子网格：显式左上定位，从左到右排列
                GameObject grid = AccessoryUiCore.CreateUIObject("Rows_" + group.id, _itemsRect);
                RectTransform gridRect = grid.GetComponent<RectTransform>();
                gridRect.anchorMin = new Vector2(0f, 1f);
                gridRect.anchorMax = new Vector2(0f, 1f);
                gridRect.pivot = new Vector2(0f, 1f);
                gridRect.anchoredPosition = new Vector2(4f, -(y + 24f));
                gridRect.sizeDelta = new Vector2(gridWidth, gridHeight);

                GridLayoutGroup gridLayout = grid.AddComponent<GridLayoutGroup>();
                gridLayout.cellSize = new Vector2(38f, 38f);
                gridLayout.spacing = new Vector2(4f, 4f);
                gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gridLayout.constraintCount = columns;
                gridLayout.childAlignment = TextAnchor.UpperLeft;
                gridLayout.padding = new RectOffset(0, 0, 0, 0);

                for (int i = 0; i < inGroup.Count; i++)
                {
                    AccessoryAsset asset = inGroup[i];
                    GameObject cell = AccessoryUiCore.CreateUIObject("Item_" + asset.id, grid.transform);
                    ActorAccessoryEditorButton button = cell.AddComponent<ActorAccessoryEditorButton>();
                    button.Init(this, asset);
                    _buttons.Add(button);
                }

                y += 24f + gridHeight + 6f;
            }

            float itemsHeight = y > 0f ? y : 40f;
            _itemsRect.sizeDelta = new Vector2(0f, itemsHeight);

            float pageHeight = 52f + itemsHeight + 8f;
            if (_pageRect != null)
            {
                _pageRect.sizeDelta = new Vector2(0f, pageHeight);
            }

            if (_pageLayout != null)
            {
                _pageLayout.preferredHeight = pageHeight;
                _pageLayout.minHeight = pageHeight;
                _pageLayout.preferredWidth = 400f;
                _pageLayout.flexibleWidth = 1f;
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
