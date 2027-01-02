using NeoModLoader.api;
using NeoModLoader.api.attributes;

namespace WorldboxAccessories
{
    /// <summary>
    /// NeoModLoader 模组入口。
    /// </summary>
    public class WorldboxAccessoriesMod : BasicMod<WorldboxAccessoriesMod>, IReloadable
    {
        protected override void OnModLoad()
        {
            ModLog.Info("WorldboxAccessories " + AccessoryAPI.VERSION + " loading");

            // 初始化顺序：注册表（种类 → 分组 → 饰品）→ Harmony 补丁；UI 补丁在后续阶段接入
            AccessoryRegistries.EnsureInitialized();
            AccessoryPatches.Initialize();
            AccessoryTooltips.Initialize();
            AccessoryAPI.IsReady = true;

            ModLog.Info("WorldboxAccessories ready");
        }

        [Hotfixable]
        public void Reload()
        {
            AccessoryAPI.IsReady = false;
            // 幂等：确保注册表存在，补丁先卸载再重打，不重复挂事件
            AccessoryRegistries.EnsureInitialized();
            AccessoryPatches.Reload();
            AccessoryAPI.IsReady = true;
            ModLog.Info("WorldboxAccessories reloaded");
        }
    }
}
