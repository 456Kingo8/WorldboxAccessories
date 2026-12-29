namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品分组定义，格式参照原版 ActorTraitGroup。
    /// </summary>
    public class AccessoryAssetGroup : Asset
    {
        /// <summary>显示名；支持本地化键，默认等于 id。</summary>
        public string name = "";

        /// <summary>十六进制颜色（如 #FFFFFF）。</summary>
        public string color = "#FFFFFF";

        /// <summary>分组图标路径（可选）。</summary>
        public string path_icon = "";

        /// <summary>排序权重。</summary>
        public int order = 0;

        internal AccessoryAssetGroup CloneWithId(string newId)
        {
            AccessoryAssetGroup copy = (AccessoryAssetGroup)MemberwiseClone();
            copy.id = newId;
            return copy;
        }
    }
}
