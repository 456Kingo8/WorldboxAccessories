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

            // 初始化顺序：注册表（种类 → 分组 → 饰品）；Harmony 补丁与 UI 补丁在后续阶段接入
            AccessoryRegistries.EnsureInitialized();
            AccessoryAPI.IsReady = true;

            ModLog.Info("WorldboxAccessories ready");
        }

        [Hotfixable]
        public void Reload()
        {
            // 幂等：只确保注册表存在，不重复注册资产、不重复打补丁、不重复挂事件
            AccessoryRegistries.EnsureInitialized();
            AccessoryAPI.IsReady = true;
            ModLog.Info("WorldboxAccessories reloaded");
        }
    }
}
