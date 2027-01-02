using System;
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

        internal Dictionary<string, string> SavedCustomData { get; set; }

        // 调用方可能一直持有同一个字典引用，存图时按内容比较，不能只看键数或 getter 调用。
        internal bool HasCustomDataChanges()
        {
            if (SavedCustomData == null) return custom_data.Count != 0;
            if (custom_data.Count != SavedCustomData.Count) return true;
            foreach (var pair in SavedCustomData)
            {
                if (!custom_data.TryGetValue(pair.Key, out string value) || value != pair.Value) return true;
            }

            return false;
        }

        internal double special_last_time;
        internal bool equipping;
        internal bool unequipping;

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
            special_last_time = World.world != null ? World.world.getCurWorldTime() : 0d;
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
        /// 当前耐久。有限耐久时夹紧到 [0, max_durability]；无限耐久恒为 -1，写入无效并告警。
        /// 有限耐久由 &gt; 0 变为 0 时触发 action_durability_zero（每次归零触发一次，恢复后重新武装）；
        /// 回调为 null 或抛异常时执行默认行为：移除该饰品。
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
                int previous = _durability;
                _durability = clamped;

                if (previous != clamped)
                {
                    if (wearer != null)
                    {
                        AccessoryPersistence.Save(wearer);
                    }

                    if (previous > 0 && clamped == 0)
                    {
                        OnDurabilityZero();
                    }
                }
            }
        }

        private void OnDurabilityZero()
        {
            AccessoryDurabilityZeroAction action = asset != null ? asset.action_durability_zero : null;
            if (action != null)
            {
                try
                {
                    action(this, wearer);
                    return;
                }
                catch (Exception e)
                {
                    ModLog.Error("action_durability_zero failed (asset=" + asset.id + ", uid=" + uid + "): " + e);
                }
            }

            // 未完成佩戴时由外层回滚，不能递归卸下或留下默认已损坏的实例。
            if (equipping)
            {
                is_equipped = false;
            }
            else if (wearer != null)
            {
                wearer.removeAccessory(this);
            }
        }

        /// <summary>读档恢复耐久：不触发归零回调，有限耐久夹紧到 [1, max]，无限耐久固定 -1。</summary>
        internal void RestoreDurability(int value)
        {
            if (is_infinite_durability)
            {
                _durability = -1;
                return;
            }

            int max = max_durability;
            int v = value;
            if (v < 1)
            {
                v = 1;
            }

            if (v > max)
            {
                v = max;
            }

            _durability = v;
        }

        /// <summary>卸下该饰品。</summary>
        public bool unequip()
        {
            return wearer != null && wearer.removeAccessory(this);
        }
    }
}
