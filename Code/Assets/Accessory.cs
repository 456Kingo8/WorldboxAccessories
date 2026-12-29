using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品实例：AccessoryAsset 在某个生物身上的一次佩戴。非 Asset，不注册。
    /// </summary>
    public class Accessory
    {
        /// <summary>对应定义。</summary>
        public AccessoryAsset asset { get; private set; }

        /// <summary>实例唯一编号，跨存档保持不变。</summary>
        public long uid { get; private set; }

        /// <summary>佩戴者；卸下后为 null。</summary>
        public Actor wearer { get; internal set; }

        /// <summary>种类 id，取自 asset.type。</summary>
        public string type_id
        {
            get { return asset != null ? asset.type : ""; }
        }

        /// <summary>0 起始槽位下标。</summary>
        public int slot { get; internal set; }

        /// <summary>是否仍处于佩戴状态。</summary>
        public bool is_equipped { get; internal set; }

        /// <summary>第三方附加的字符串键值数据；随存档保存。</summary>
        public IDictionary<string, string> custom_data { get; private set; }

        // 耐久逻辑（归零回调与默认移除）在后续阶段接入评分系统时完善
        private int _durability;

        internal Accessory(AccessoryAsset pAsset, long pUid, Actor pWearer, int pSlot)
        {
            asset = pAsset;
            uid = pUid;
            wearer = pWearer;
            slot = pSlot;
            is_equipped = true;
            custom_data = new Dictionary<string, string>();
            _durability = is_infinite_durability ? -1 : max_durability;
        }

        /// <summary>最大耐久；无限耐久时为 -1。</summary>
        public int max_durability
        {
            get { return asset != null && asset.durability > 0 ? asset.durability : -1; }
        }

        /// <summary>是否无限耐久。</summary>
        public bool is_infinite_durability
        {
            get { return max_durability < 0; }
        }

        /// <summary>
        /// 当前耐久。有限耐久时夹紧到 [0, max_durability]，无限耐久时恒为 -1。
        /// 耐久归零回调与默认移除将在后续阶段接入。
        /// </summary>
        public int durability
        {
            get { return is_infinite_durability ? -1 : _durability; }
            set
            {
                if (is_infinite_durability)
                {
                    ModLog.Warning("Accessory '" + (asset != null ? asset.id : "?") + "' has infinite durability, write ignored");
                    return;
                }

                int max = max_durability;
                int clamped = value < 0 ? 0 : (value > max ? max : value);
                _durability = clamped;
            }
        }

    }
}
