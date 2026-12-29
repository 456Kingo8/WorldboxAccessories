namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品种类定义（注册表资产）。决定该种类的默认槽位数与展示信息。
    /// </summary>
    public class AccessoryTypeAsset : Asset
    {
        /// <summary>默认槽位数；负数按 0 处理，0 表示默认不提供槽位。</summary>
        public int default_slots = 1;

        /// <summary>显示名；支持本地化键，默认等于 id。</summary>
        public string name = "";

        /// <summary>十六进制颜色（如 #FFFFFF），用于 UI 着色。</summary>
        public string color = "#FFFFFF";

        /// <summary>图标资源路径；空表示无图标。</summary>
        public string path_icon = "";

        /// <summary>该种类空槽位的自定义背景图路径；空或加载失败时回退原版背景。</summary>
        public string path_slot_background = "";

        /// <summary>展示排序权重，小在前，相同按注册顺序。</summary>
        public int order = 0;

        internal AccessoryTypeAsset CloneWithId(string newId)
        {
            AccessoryTypeAsset copy = (AccessoryTypeAsset)MemberwiseClone();
            copy.id = newId;
            return copy;
        }
    }
}
