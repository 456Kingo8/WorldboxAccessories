using System;

namespace WorldboxAccessories
{
    /// <summary>UI 刷新入口：窗口饰品区块与已打开的编辑器。</summary>
    internal static class AccessoryUi
    {
        internal static void RefreshAll()
        {
            try
            {
                UnitWindow[] windows = UnityEngine.Resources.FindObjectsOfTypeAll<UnitWindow>();
                for (int i = 0; i < windows.Length; i++)
                {
                    UnitWindow window = windows[i];
                    if (window != null && window.gameObject != null && window.gameObject.activeInHierarchy && window.actor != null)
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
                UnitWindow[] windows = UnityEngine.Resources.FindObjectsOfTypeAll<UnitWindow>();
                for (int i = 0; i < windows.Length; i++)
                {
                    UnitWindow window = windows[i];
                    if (window != null && window.gameObject != null && window.gameObject.activeInHierarchy && window.actor != null)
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
