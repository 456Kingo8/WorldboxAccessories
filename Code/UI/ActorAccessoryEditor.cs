using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>饰品编辑器：参照 ActorTraitsEditor，按分组展示全部已注册饰品并实时查询注册表。</summary>
    public class ActorAccessoryEditor : MonoBehaviour
    {
        private static readonly List<ActorAccessoryEditor> _open = new List<ActorAccessoryEditor>();

        internal Actor actor;
        private RectTransform _content;
        private readonly List<ActorAccessoryEditorButton> _buttons = new List<ActorAccessoryEditorButton>();

        /// <summary>打开编辑器；parent 为挂载父节点（通常为当前生物窗口）。</summary>
        public static void Show(Actor actor, Transform parent)
        {
            if (actor == null)
            {
                return;
            }

            for (int i = 0; i < _open.Count; i++)
            {
                ActorAccessoryEditor existing = _open[i];
                if (existing != null && existing.actor == actor)
                {
                    if (parent != null && existing.transform.parent != parent)
                    {
                        existing.transform.SetParent(parent, false);
                    }

                    existing.Rebuild();
                    return;
                }
            }

            Transform host = parent;
            if (host == null)
            {
                UnitWindow[] windows = Resources.FindObjectsOfTypeAll<UnitWindow>();
                for (int i = 0; i < windows.Length; i++)
                {
                    if (windows[i] != null && windows[i].actor == actor)
                    {
                        host = windows[i].transform;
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

            GameObject root = AccessoryUiCore.CreateUIObject("ActorAccessoryEditor", host);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(520f, 420f);
            rootRect.anchoredPosition = Vector2.zero;

            Image bg = root.AddComponent<Image>();
            Sprite windowSprite = AccessoryUiCore.GetVanillaSprite(AccessoryUiCore.SPRITE_WINDOW_BG);
            if (windowSprite != null)
            {
                bg.sprite = windowSprite;
            }

            bg.color = new Color(0.16f, 0.17f, 0.22f, 0.98f);
            bg.raycastTarget = true;

            ActorAccessoryEditor editor = root.AddComponent<ActorAccessoryEditor>();
            editor.actor = actor;

            // 标题
            LocalizedText title = AccessoryUiCore.CreateText(root.transform, "Title", "accessory.editor.title", 16, TextAnchor.MiddleLeft, Color.white);
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.pivot = new Vector2(0f, 1f);
            titleRect.sizeDelta = new Vector2(300f, 24f);
            titleRect.anchoredPosition = new Vector2(14f, -8f);

            // 关闭按钮
            Button close = AccessoryUiCore.CreateButton(root.transform, "Close", "x", AccessoryUiCore.SPRITE_BUTTON, 14, () =>
            {
                UnityEngine.Object.Destroy(root);
            });
            RectTransform closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(28f, 24f);
            closeRect.anchoredPosition = new Vector2(-10f, -8f);

            // 滚动区
            GameObject viewport = AccessoryUiCore.CreateUIObject("Viewport", root.transform);
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = new Vector2(0f, 0f);
            viewportRect.anchorMax = new Vector2(1f, 1f);
            viewportRect.offsetMin = new Vector2(12f, 12f);
            viewportRect.offsetMax = new Vector2(-12f, -38f);
            viewport.AddComponent<RectMask2D>();
            Image viewportImage = viewport.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.15f);
            viewportImage.raycastTarget = false;

            GameObject content = AccessoryUiCore.CreateUIObject("Content", viewport.transform);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = new Vector2(0f, 0f);
            contentRect.anchoredPosition = Vector2.zero;

            VerticalLayoutGroup contentLayout = content.AddComponent<VerticalLayoutGroup>();
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = false;
            contentLayout.childForceExpandHeight = false;
            contentLayout.spacing = 4f;
            ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = root.AddComponent<ScrollRect>();
            scroll.viewport = viewportRect;
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            editor._content = contentRect;
            _open.Add(editor);
            editor.Rebuild();
        }

        /// <summary>打开编辑器（自动查找父节点）。</summary>
        public static void Show(Actor actor)
        {
            Show(actor, null);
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
            if (_content == null)
            {
                return;
            }

            _buttons.Clear();
            AccessoryUiCore.ClearChildren(_content);

            // 分组按 order 升序、同 order 按注册顺序；组内饰品同理；空分组不显示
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

                GameObject header = AccessoryUiCore.CreateUIObject("Group_" + group.id, _content);
                AccessoryUiCore.SetLayoutElement(header, 480f, 20f);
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

                GameObject grid = AccessoryUiCore.CreateUIObject("Rows_" + group.id, _content);
                AccessoryUiCore.SetLayoutElement(grid, 480f, 42f);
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
