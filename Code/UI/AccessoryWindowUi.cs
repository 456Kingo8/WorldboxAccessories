using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorldboxAccessories
{
    /// <summary>饰品槽位格子（支持拖拽排序）。</summary>
    public class AccessorySlotCell : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        internal AccessoryWindowUi owner;
        internal string typeId;
        internal int slot;
        internal Accessory accessory;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (owner == null || accessory == null)
            {
                return;
            }

            owner.BeginDrag(this);
        }

        public void OnDrag(PointerEventData eventData)
        {
            // 拖拽过程无需额外视觉
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (owner != null)
            {
                owner.CancelDrag();
            }
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (owner != null)
            {
                owner.DropOn(this);
            }
        }
    }

    /// <summary>生物窗口饰品栏位区块：位于原版装备栏下方。</summary>
    public class AccessoryWindowUi : MonoBehaviour
    {
        /// <summary>运行期全局显示模式：true = 所有栏位（默认），false = 仅已佩戴。</summary>
        internal static bool ShowAllSlots = true;

        internal UnitWindow window;
        private int _builtSignature;

        private AccessorySlotCell _dragging;
        private GameObject _editButtonGo;
        private LocalizedText _toggleSideLabel;

        private static readonly HashSet<int> _loggedWindows = new HashSet<int>();

        internal static void AttachOrRefresh(UnitWindow window)
        {
            if (window == null || window.actor == null)
            {
                return;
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
                rootRect.anchorMin = new Vector2(0f, 1f);
                rootRect.anchorMax = new Vector2(1f, 1f);
                rootRect.pivot = new Vector2(0.5f, 1f);
                rootRect.anchoredPosition = new Vector2(0f, 0f);
                rootRect.sizeDelta = new Vector2(0f, 68f);

                AccessoryUiCore.SetLayoutElement(root, 400f, 68f);
                LayoutElement rootLayoutElement = root.GetComponent<LayoutElement>();
                rootLayoutElement.flexibleWidth = 1f;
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
                        rootRect.sizeDelta = new Vector2(eqRect.rect.width > 10f ? eqRect.rect.width : 200f, 68f);
                        rootRect.anchoredPosition = new Vector2(eqRect.anchoredPosition.x, eqRect.anchoredPosition.y - eqRect.rect.height - 4f);
                    }
                }

                ui = root.AddComponent<AccessoryWindowUi>();
                ui.window = window;
                ui.EnsureSideButtons();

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

            Transform byName = content.Find("content_more_icons");
            return byName;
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

        /// <summary>在人物窗口左侧放置编辑入口（正方形按钮）与其下方的模式切换按钮，避免遮挡标题文字。</summary>
        private void EnsureSideButtons()
        {
            if (window == null)
            {
                return;
            }

            if (_editButtonGo == null)
            {
                Button edit = AccessoryUiCore.CreateButton(window.transform, "AccessoryEditorButton", "accessory.editor.open", AccessoryUiCore.SPRITE_BUTTON, 9, () =>
                {
                    if (window != null && window.actor != null)
                    {
                        ActorAccessoryEditor.Toggle(window.actor, window.transform);
                    }
                });
                _editButtonGo = edit.gameObject;
                RectTransform rect = edit.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = new Vector2(-10f, 18f);
                rect.sizeDelta = new Vector2(32f, 32f);
                edit.transform.SetAsLastSibling();
            }

            if (_toggleSideLabel == null)
            {
                string modeKey = ShowAllSlots ? "accessory.window.show_all" : "accessory.window.show_equipped";
                Button toggle = AccessoryUiCore.CreateButton(window.transform, "AccessoryModeButton", modeKey, AccessoryUiCore.SPRITE_BUTTON, 10, () =>
                {
                    ShowAllSlots = !ShowAllSlots;
                    Refresh();
                    if (window != null)
                    {
                        AccessoryWindowUi ui = window.GetComponentInChildren<AccessoryWindowUi>(true);
                        if (ui != null)
                        {
                            ui.Refresh();
                        }
                    }
                });
                RectTransform rect = toggle.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = new Vector2(-10f, -16f);
                rect.sizeDelta = new Vector2(84f, 24f);
                toggle.transform.SetAsLastSibling();
                _toggleSideLabel = toggle.GetComponentInChildren<LocalizedText>(true);
                TipButton tip = toggle.gameObject.AddComponent<TipButton>();
                tip.textOnClick = "accessory.window.toggle_tooltip";
            }
        }

        private void RefreshSideToggleLabel()
        {
            if (_toggleSideLabel != null)
            {
                string modeKey = ShowAllSlots ? "accessory.window.show_all" : "accessory.window.show_equipped";
                _toggleSideLabel.setKeyAndUpdate(modeKey);
            }
        }

        internal void Refresh()
        {
            if (this == null || window == null)
            {
                return;
            }

            Actor actor = window.actor;
            if (actor == null)
            {
                gameObject.SetActive(false);
                return;
            }

            AccessoryUiCore.ClearChildren(transform);
            EnsureSideButtons();
            RefreshSideToggleLabel();

            // 按种类汇总槽位（种类按 order 升序、同 order 按注册顺序）
            List<AccessoryTypeAsset> types = new List<AccessoryTypeAsset>();
            IReadOnlyList<AccessoryTypeAsset> allTypes = AccessoryTypeAssetLibrary.instance.getAll();
            for (int i = 0; i < allTypes.Count; i++)
            {
                types.Add(allTypes[i]);
            }

            List<int> originalIndex = new List<int>();
            for (int i = 0; i < types.Count; i++)
            {
                originalIndex.Add(i);
            }

            originalIndex.Sort((a, b) =>
            {
                int byOrder = types[a].order.CompareTo(types[b].order);
                return byOrder != 0 ? byOrder : a.CompareTo(b);
            });

            List<SlotEntry> entries = new List<SlotEntry>();
            for (int t = 0; t < originalIndex.Count; t++)
            {
                AccessoryTypeAsset typeAsset = types[originalIndex[t]];
                int maxSlots = actor.getAccessoryMaxSlots(typeAsset.id);
                IReadOnlyList<Accessory> worn = actor.getAccessories(typeAsset.id);

                Dictionary<int, Accessory> wornBySlot = new Dictionary<int, Accessory>();
                for (int i = 0; i < worn.Count; i++)
                {
                    wornBySlot[worn[i].slot] = worn[i];
                }

                if (ShowAllSlots)
                {
                    for (int slot = 0; slot < maxSlots; slot++)
                    {
                        wornBySlot.TryGetValue(slot, out Accessory acc);
                        entries.Add(new SlotEntry { typeId = typeAsset.id, slot = slot, accessory = acc, typeAsset = typeAsset });
                    }
                }
                else
                {
                    for (int i = 0; i < worn.Count; i++)
                    {
                        entries.Add(new SlotEntry { typeId = typeAsset.id, slot = worn[i].slot, accessory = worn[i], typeAsset = typeAsset });
                    }
                }

                // 超限槽位：因槽位收缩保留的已佩戴实例仍渲染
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
                    bool already = false;
                    if (!ShowAllSlots)
                    {
                        already = true; // 已佩戴模式只包含一次
                    }

                    if (!already)
                    {
                        entries.Add(new SlotEntry { typeId = typeAsset.id, slot = overLimit[i].slot, accessory = overLimit[i], typeAsset = typeAsset });
                    }
                }
            }

            bool anyContent = entries.Count > 0;
            bool allSlotsEmpty = true;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].accessory != null)
                {
                    allSlotsEmpty = false;
                    break;
                }
            }

            if (!ShowAllSlots && allSlotsEmpty)
            {
                // 仅已佩戴且无饰品：保留标题与切换按钮，隐藏格子区
                gameObject.SetActive(true);
                BuildHeader(actor);
                return;
            }

            if (!anyContent)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            RectTransform rootRect = transform as RectTransform;
            if (rootRect != null)
            {
                rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x, 68f);
            }

            VerticalLayoutGroup oldVertical = gameObject.GetComponent<VerticalLayoutGroup>();
            if (oldVertical != null)
            {
                UnityEngine.Object.Destroy(oldVertical);
            }

            BuildHeader(actor);

            if (entries.Count == 0)
            {
                return;
            }

            float x = 4f;
            for (int i = 0; i < entries.Count; i++)
            {
                if (i > 0)
                {
                    // 相邻槽位之间的分隔栏（原版 UI 组件，不新增贴图）
                    GameObject separator = AccessoryUiCore.CreateUIObject("Separator", transform);
                    RectTransform sepRect = separator.GetComponent<RectTransform>();
                    sepRect.anchorMin = new Vector2(0f, 1f);
                    sepRect.anchorMax = new Vector2(0f, 1f);
                    sepRect.pivot = new Vector2(0f, 1f);
                    sepRect.anchoredPosition = new Vector2(x, -30f);
                    sepRect.sizeDelta = new Vector2(4f, 28f);
                    Image sepImage = separator.AddComponent<Image>();
                    sepImage.color = new Color(1f, 1f, 1f, 0.25f);
                    sepImage.raycastTarget = false;
                    x += 4f + 4f;
                }

                CreateCell(transform, entries[i], x);
                x += 36f + 4f;
            }
        }

        private void BuildHeader(Actor actor)
        {
            // 标题：与原版“概况”(ui_general:overview) 标题居中对齐
            LocalizedText title = AccessoryUiCore.CreateText(transform, "Title", "accessory.window.title", 12, TextAnchor.MiddleCenter, Color.white);
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, 0f);
            titleRect.sizeDelta = new Vector2(0f, 22f);

            EnsureSideButtons();
            RefreshSideToggleLabel();
        }

        private void CreateCell(Transform parent, SlotEntry entry, float x)
        {
            GameObject cellGo = AccessoryUiCore.CreateUIObject("Slot_" + entry.slot, parent);
            RectTransform cellRect = cellGo.GetComponent<RectTransform>();
            cellRect.anchorMin = new Vector2(0f, 1f);
            cellRect.anchorMax = new Vector2(0f, 1f);
            cellRect.pivot = new Vector2(0f, 1f);
            cellRect.anchoredPosition = new Vector2(x, -27f);
            cellRect.sizeDelta = new Vector2(36f, 36f);

            AccessoryAsset asset = entry.accessory != null ? entry.accessory.asset : null;
            // 与编辑器饰品按钮一致的贴图与着色
            Color bgColor = entry.accessory != null
                ? new Color(1f, 0.86f, 0.45f, 1f)
                : new Color(0.55f, 0.58f, 0.66f, 1f);
            Image bg = cellGo.AddComponent<Image>();
            Sprite customBg = null;
            if (asset != null)
            {
                customBg = AccessoryUiCore.GetCustomSprite(asset.path_background);
            }

            if (customBg == null && entry.typeAsset != null)
            {
                customBg = AccessoryUiCore.GetCustomSprite(entry.typeAsset.path_slot_background);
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

            if (asset != null && !string.IsNullOrEmpty(asset.path_icon))
            {
                Sprite iconSprite = AccessoryUiCore.GetCustomSprite(asset.path_icon);
                if (iconSprite != null)
                {
                    GameObject iconGo = AccessoryUiCore.CreateUIObject("Icon", cellGo.transform);
                    RectTransform iconRect = iconGo.GetComponent<RectTransform>();
                    iconRect.anchorMin = Vector2.zero;
                    iconRect.anchorMax = Vector2.one;
                    iconRect.offsetMin = new Vector2(4f, 4f);
                    iconRect.offsetMax = new Vector2(-4f, -4f);
                    Image icon = iconGo.AddComponent<Image>();
                    icon.sprite = iconSprite;
                    icon.raycastTarget = false;
                    icon.preserveAspect = true;
                }
            }

            TipButton tip = cellGo.AddComponent<TipButton>();
            if (asset != null)
            {
                tip.textOnClick = asset.name;
                tip.textOnClickDescription = asset.description;
                string extra = (entry.typeAsset != null ? entry.typeAsset.name : entry.typeId) + " / " + asset.rarity;
                if (entry.accessory != null && !entry.accessory.is_infinite_durability)
                {
                    extra += " / " + entry.accessory.durability + "/" + entry.accessory.max_durability;
                }

                tip.text_description_2 = extra;
            }
            else if (entry.typeAsset != null)
            {
                tip.textOnClick = entry.typeAsset.name;
                tip.textOnClickDescription = entry.typeAsset.id + " #" + entry.slot;
            }

            AccessorySlotCell cell = cellGo.AddComponent<AccessorySlotCell>();
            cell.owner = this;
            cell.typeId = entry.typeId;
            cell.slot = entry.slot;
            cell.accessory = entry.accessory;
        }

        // ---------- 拖拽排序 ----------

        internal void BeginDrag(AccessorySlotCell cell)
        {
            _dragging = cell;
        }

        internal void DropOn(AccessorySlotCell target)
        {
            AccessorySlotCell source = _dragging;
            _dragging = null;
            if (source == null || target == null || source.accessory == null)
            {
                return;
            }

            Actor actor = window != null ? window.actor : null;
            if (actor == null)
            {
                return;
            }

            if (source.typeId != target.typeId)
            {
                Refresh();
                return;
            }

            if (target.accessory == null)
            {
                actor.moveAccessoryToSlot(source.accessory, target.slot);
            }
            else if (!ReferenceEquals(source, target))
            {
                actor.swapAccessorySlots(source.typeId, source.slot, target.slot);
            }

            _builtSignature++;
            Refresh();
        }

        internal void CancelDrag()
        {
            if (_dragging == null)
            {
                return;
            }

            _dragging = null;
            Refresh();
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
