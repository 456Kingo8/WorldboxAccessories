using System;
using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>UI 刷新入口：窗口饰品区块与已打开的编辑器。</summary>
    internal static class AccessoryUi
    {
        /// <summary>佩戴/卸下后立即重算属性并刷新当前显示该生物的窗口属性行。</summary>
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

                    if (window.actor == actor)
                    {
                        // 仅刷新属性行，避免触发 UnitWindow.updateStats() 导致原版装备栏等刷新闪烁
                        window.updateStatsRows();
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
