namespace WorldboxAccessories
{
    /// <summary>
    /// 注册表库初始化：固定顺序为 种类 → 分组 → 饰品，并接入游戏资产列表。
    /// </summary>
    internal static class AccessoryRegistries
    {
        internal static void EnsureInitialized()
        {
            AccessoryTypeAssetLibrary types = AccessoryTypeAssetLibrary.instance;
            AccessoryAssetGroupLibrary groups = AccessoryAssetGroupLibrary.instance;
            AccessoryAssetLibrary accessories = AccessoryAssetLibrary.instance;

            RegisterWithGame(types);
            AccessorySlotStat.RegisterAll(AssetManager.base_stats_library);
            RegisterWithGame(groups);
            RegisterWithGame(accessories);
        }

        private static void RegisterWithGame(BaseAssetLibrary library)
        {
            AssetManager manager = AssetManager._instance;
            if (manager == null)
            {
                return;
            }

            if (manager._list != null && !manager._list.Contains(library))
            {
                manager._list.Add(library);
            }

            if (manager._dict != null && !string.IsNullOrEmpty(library.id) && !manager._dict.ContainsKey(library.id))
            {
                manager._dict[library.id] = library;
            }
        }
    }
}
