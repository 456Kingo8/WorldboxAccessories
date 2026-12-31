using System;
using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>原版特质/装备状态快照，用于判断饰品回调是否改动了原版栏位数据。</summary>
    internal sealed class VanillaActorState
    {
        internal HashSet<ActorTrait> traits;
        internal HashSet<Item> equipmentItems;
    }

    /// <summary>UI 刷新入口：窗口饰品区块与已打开的编辑器。</summary>
    internal static class AccessoryUi
    {
        internal static VanillaActorState CaptureVanillaState(Actor actor)
        {
            VanillaActorState state = new VanillaActorState();
            if (actor == null)
            {
                return state;
            }

            state.traits = actor.traits != null
                ? new HashSet<ActorTrait>(actor.traits)
                : new HashSet<ActorTrait>();
            state.equipmentItems = new HashSet<Item>();
            if (actor.equipment != null)
            {
                foreach (Item item in actor.equipment.getItems())
                {
                    if (item != null)
                    {
                        state.equipmentItems.Add(item);
                    }
                }
            }

            return state;
        }

        /// <summary>
        /// 仅在原版特质/装备集合确实发生变化时，通过原版容器方法刷新对应的栏位
        /// （ActorTraitsContainer.reloadTraits / UnitEquipmentContainer.reloadEquipment）。
        /// </summary>
        internal static void RefreshVanillaContainers(Actor actor, VanillaActorState before)
        {
            if (actor == null || before == null)
            {
                return;
            }

            bool traitsChanged = false;
            HashSet<ActorTrait> currentTraits = actor.traits != null ? actor.traits : new HashSet<ActorTrait>();
            if (currentTraits.Count != before.traits.Count || !before.traits.SetEquals(currentTraits))
            {
                traitsChanged = true;
            }

            bool equipmentChanged = false;
            HashSet<Item> currentItems = new HashSet<Item>();
            if (actor.equipment != null)
            {
                foreach (Item item in actor.equipment.getItems())
                {
                    if (item != null)
                    {
                        currentItems.Add(item);
                    }
                }
            }

            if (currentItems.Count != before.equipmentItems.Count || !before.equipmentItems.SetEquals(currentItems))
            {
                equipmentChanged = true;
            }

            if (!traitsChanged && !equipmentChanged)
            {
                return;
            }

            try
            {
                List<UnitWindow> windows = AccessoryWindowUi.ActiveWindows;
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    UnitWindow window = windows[i];
                    if (window == null || window.gameObject == null || !window.gameObject.activeInHierarchy)
                    {
                        windows.RemoveAt(i);
                        continue;
                    }

                    if (window.actor != actor)
                    {
                        continue;
                    }

                    if (traitsChanged)
                    {
                        ActorTraitsContainer traitsContainer = window.GetComponentInChildren<ActorTraitsContainer>(true);
                        if (traitsContainer != null && traitsContainer.gameObject.activeInHierarchy)
                        {
                            traitsContainer.reloadTraits(false);
                        }
                    }

                    if (equipmentChanged)
                    {
                        UnitEquipmentContainer equipmentContainer = window.GetComponentInChildren<UnitEquipmentContainer>(true);
                        if (equipmentContainer != null && equipmentContainer.gameObject.activeInHierarchy)
                        {
                            equipmentContainer.reloadEquipment(false);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Error("vanilla container refresh failed: " + e);
            }
        }

        /// <summary>佩戴/卸下后立即重算属性并刷新当前显示该生物的窗口属性行（不刷新特质/装备栏位）。</summary>
        internal static void RefreshStats(Actor actor)
        {
            if (actor == null)
            {
                return;
            }

            try
            {
                if (actor.isAlive())
                {
                    actor.updateStats();
                }
            }
            catch (Exception e)
            {
                ModLog.Error("stats refresh failed: " + e);
            }

            try
            {
                List<UnitWindow> windows = AccessoryWindowUi.ActiveWindows;
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    UnitWindow window = windows[i];
                    if (window == null || window.gameObject == null || !window.gameObject.activeInHierarchy)
                    {
                        windows.RemoveAt(i);
                        continue;
                    }

                    if (window.actor != actor)
                    {
                        continue;
                    }

                    IRefreshElement[] elements = window._refreshable_elements;
                    if (elements == null)
                    {
                        continue;
                    }

                    for (int e = 0; e < elements.Length; e++)
                    {
                        IRefreshElement element = elements[e];
                        if (element == null)
                        {
                            continue;
                        }

                        // 特质/装备栏位由变化检测单独按需刷新，避免每次佩戴/卸下都重建
                        if (element is UnitEquipmentContainer || element is ActorTraitsContainer)
                        {
                            continue;
                        }

                        try
                        {
                            element.refresh();
                        }
                        catch (Exception ex)
                        {
                            ModLog.Error("stats element refresh failed: " + ex);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Error("stats window refresh failed: " + e);
            }
        }

        internal static void RefreshAll()
        {
            try
            {
                List<UnitWindow> windows = AccessoryWindowUi.ActiveWindows;
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    UnitWindow window = windows[i];
                    if (window == null || window.gameObject == null || !window.gameObject.activeInHierarchy)
                    {
                        windows.RemoveAt(i);
                        continue;
                    }

                    if (window.actor != null)
                    {
                        AccessoryWindowUi.AttachOrRefresh(window);
                    }
                }

                ActorAccessoryEditor.RefreshAllEditors();
            }
            catch (Exception e)
            {
                ModLog.Error("UI refresh failed: " + e);
            }
        }

        internal static void RefreshEditorsRebuild()
        {
            try
            {
                List<UnitWindow> windows = AccessoryWindowUi.ActiveWindows;
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    UnitWindow window = windows[i];
                    if (window == null || window.gameObject == null || !window.gameObject.activeInHierarchy)
                    {
                        windows.RemoveAt(i);
                        continue;
                    }

                    if (window.actor != null)
                    {
                        AccessoryWindowUi.AttachOrRefresh(window);
                    }
                }

                ActorAccessoryEditor[] editors = UnityEngine.Resources.FindObjectsOfTypeAll<ActorAccessoryEditor>();
                for (int i = 0; i < editors.Length; i++)
                {
                    if (editors[i] != null)
                    {
                        editors[i].Rebuild();
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Error("UI rebuild failed: " + e);
            }
        }
    }
}
