namespace WorldboxAccessories
{
    /// <summary>
    /// 面向其他模组的静态入口。
    /// </summary>
    public static class AccessoryAPI
    {
        public const string VERSION = "0.1.0";

        /// <summary>语义化版本号。</summary>
        public static string ApiVersion
        {
            get { return VERSION; }
        }

        /// <summary>注册表与补丁初始化完成后为 true。</summary>
        public static bool IsReady { get; internal set; }

        // ---------- 注册表快捷方法 ----------

        public static AccessoryTypeAsset RegisterType(AccessoryTypeAsset asset)
        {
            return AccessoryTypeAssetLibrary.instance.add(asset);
        }

        public static AccessoryAssetGroup RegisterGroup(AccessoryAssetGroup asset)
        {
            return AccessoryAssetGroupLibrary.instance.add(asset);
        }

        public static AccessoryAsset RegisterAccessory(AccessoryAsset asset)
        {
            return AccessoryAssetLibrary.instance.add(asset);
        }

        public static AccessoryType GetType(string typeId)
        {
            return AccessoryType.of(typeId);
        }

        public static AccessoryAsset GetAccessory(string assetId)
        {
            return AccessoryAssetLibrary.instance.get(assetId);
        }

        public static AccessoryAssetGroup GetGroup(string groupId)
        {
            return AccessoryAssetGroupLibrary.instance.get(groupId);
        }
    }
}
