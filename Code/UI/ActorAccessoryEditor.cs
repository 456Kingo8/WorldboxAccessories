using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品编辑器：作为生物窗口内容页使用原版 traits_editor 的标题栏/说明样式，
    /// 按分组实时展示全部已注册饰品并支持点击佩戴/卸下。
    /// </summary>
    public class ActorAccessoryEditor : MonoBehaviour
    {
        private static readonly List<ActorAccessoryEditor> _open = new List<ActorAccessoryEditor>();

        internal Actor actor;
        private UnitWindow _window;
        private Transform _itemsRoot;
        private readonly List<ActorAccessoryEditorButton> _buttons = new List<ActorAccessoryEditorButton>();

        /// <summary>点击编辑按钮：已打开则关闭，否则打开。</summary>
        public static void Toggle(Actor actor, Transform parent)
        {
            ActorAccessoryEditor existing = Find(actor);
            if (existing != null)
            {
                existing.Close();
                return;
            }

            Show(actor, parent);
        }

        /// <summary>打开编辑器；parent 为挂载父节点（通常为当前生物窗口）。</summary>
        public static void Show(Actor actor, Transform parent)
        {
            if (actor == null)
            {
                return;
            }

            ActorAccessoryEditor existing = Find(actor);
            if (existing != null)
            {
                if (parent != null && existing._window == null)
                {
                    existing._window = parent.GetComponentInParent<UnitWindow>();
                }

                existing.Rebuild();
                return;
            }

            UnitWindow window = ResolveWindow(actor, parent);
            Transform content = window != null ? window.transform.Find("Background/Scroll View/Viewport/Content") : null;
            Transform host = content;
            if (host == null)
            {
                host = parent;
            }

            if (host == null)
            {
                UnitWindow[] windows = Resources.FindObjectsOfTypeAll<UnitWindow>();
                for (int i = 0; i < windows.Length; i++)
                {
                    if (windows[i] != null && windows[i].actor == actor)
                    {
                        host = windows[i].transform;
                        window = windows[i];
                        break;
                    }
                }
            }

            if (host == null)
            {
                Canvas canvas = UnityEngine.Object.FindObjectOfType<Canvas>();
                if (canvas != null)
                {
                    host = canvas.transform;
                }
            }

            if (host == null)
            {
                return;
            }

            GameObject root = AccessoryUiCore.CreateUIObject("ActorAccessoryEditorPage", host);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0f, 1f);
            rootRect.anchorMax = new Vector2(1f, 1f);
            rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = new Vector2(0f, 200f);

            AccessoryUiCore.SetLayoutElement(root, 400f, 200f);
            LayoutElement rootElement = root.GetComponent<LayoutElement>();
            rootElement.flexibleWidth = 1f;
            rootElement.minHeight = 120f;

            VerticalLayoutGroup rootLayout = root.AddComponent<VerticalLayoutGroup>();
            rootLayout.childControlWidth = true;
            rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;
            rootLayout.spacing = 4f;

            ContentSizeFitter rootFitter = root.AddComponent<ContentSizeFitter>();
            rootFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ActorAccessoryEditor editor = root.AddComponent<ActorAccessoryEditor>();
            editor.actor = actor;
            editor._window = window;

            // 如果窗口存在原版 traits_editor，则把它放在其附近（概况区块上方）
            Transform overviewNode = content != null ? content.Find("content_more_icons") : null;
            if (content != null && overviewNode != null)
            {
                root.transform.SetSiblingIndex(overviewNode.GetSiblingIndex());
            }

            Transform templateTraits = content != null ? content.Find("content_traits_editor") : null;
            Transform templateTitle = templateTraits != null ? templateTraits.Find("tab_title_container_counting") : null;
            Transform templateDesc = templateTraits != null ? templateTraits.Find("Description") : null;

            // 标题栏：直接复用原版 traits_editor 的标题栏样式
            if (templateTitle != null)
            {
                GameObject titleClone = UnityEngine.Object.Instantiate(templateTitle.gameObject, root.transform, false);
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

                AccessoryUiCore.SetLayoutElement(titleClone, 400f, 24f);
                titleClone.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }
            else
            {
                LocalizedText title = AccessoryUiCore.CreateText(root.transform, "Title", "accessory.editor.title", 16, TextAnchor.MiddleCenter, Color.white);
                AccessoryUiCore.SetLayoutElement(title.gameObject, 400f, 24f);
                title.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            // 说明：复用原版 traits_editor 的 Description 样式
            if (templateDesc != null)
            {
                GameObject descClone = UnityEngine.Object.Instantiate(templateDesc.gameObject, root.transform, false);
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

                AccessoryUiCore.SetLayoutElement(descClone, 400f, 22f);
                descClone.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            // 关闭按钮（原版按钮样式）
            Button close = AccessoryUiCore.CreateButton(root.transform, "CloseEditor", "accessory.editor.close", AccessoryUiCore.SPRITE_BUTTON, 12, () =>
            {
                editor.Close();
            });
            AccessoryUiCore.SetLayoutElement(close.gameObject, 96f, 20f);

            // 条目容器
            GameObject items = AccessoryUiCore.CreateUIObject("Items", root.transform);
            AccessoryUiCore.SetLayoutElement(items, 400f, 100f);
            items.GetComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalLayoutGroup itemsLayout = items.AddComponent<VerticalLayoutGroup>();
            itemsLayout.childControlWidth = true;
            itemsLayout.childControlHeight = true;
            itemsLayout.childForceExpandWidth = false;
            itemsLayout.childForceExpandHeight = false;
            itemsLayout.spacing = 4f;
            ContentSizeFitter itemsFitter = items.AddComponent<ContentSizeFitter>();
            itemsFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            editor._itemsRoot = items.transform;
            _open.Add(editor);
            editor.Rebuild();
        }

        /// <summary>打开编辑器（自动查找父节点）。</summary>
        public static void Show(Actor actor)
        {
            Show(actor, null);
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

        private static ActorAccessoryEditor Find(Actor actor)
        {
            for (int i = _open.Count - 1; i >= 0; i--)
            {
                ActorAccessoryEditor editor = _open[i];
                if (editor == null)
                {
                    _open.RemoveAt(i);
                    continue;
                }

                if (editor.actor == actor)
                {
                    return editor;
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

        internal void Close()
        {
            _open.Remove(this);
            if (this != null && gameObject != null)
            {
                UnityEngine.Object.Destroy(gameObject);
            }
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
                AccessoryUiCore.SetLayoutElement(header, 480f, 20f);
                header.GetComponent<LayoutElement>().flexibleWidth = 1f;
                header.GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 20f);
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

                GameObject grid = AccessoryUiCore.CreateUIObject("Rows_" + group.id, _itemsRoot);
                AccessoryUiCore.SetLayoutElement(grid, 480f, 42f);
                grid.GetComponent<LayoutElement>().flexibleWidth = 1f;
                grid.GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 42f);
                GridLayoutGroup gridLayout = grid.AddComponent<GridLayoutGroup>();
                gridLayout.cellSize = new Vector2(38f, 38f);
                gridLayout.spacing = new Vector2(4f, 4f);
                gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gridLayout.constraintCount = 11;

                for (int i = 0; i < inGroup.Count; i++)
                {
                    AccessoryAsset asset = inGroup[i];
                    GameObject cell = AccessoryUiCore.CreateUIObject("Item_" + asset.id, grid.transform);
                    ActorAccessoryEditorButton button = cell.AddComponent<ActorAccessoryEditorButton>();
                    button.Init(this, asset);
                    _buttons.Add(button);
                }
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
