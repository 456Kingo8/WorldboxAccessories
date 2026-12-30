using System;
using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品定义（注册表资产），格式参照原版 ActorTrait。
    /// </summary>
    public class AccessoryAsset : Asset
    {
        // ---------- 基础信息 ----------

        /// <summary>所属种类：必须是已注册的 AccessoryTypeAsset.id。</summary>
        public string type = "";

        /// <summary>所属分组 id；空或未注册时回退默认分组。</summary>
        public string group_id = "";

        /// <summary>显示名；支持本地化键，默认等于 id。</summary>
        public string name = "";

        /// <summary>描述文本；支持本地化键。</summary>
        public string description = "";

        /// <summary>图标资源路径；空表示无图标。</summary>
        public string path_icon = "";

        /// <summary>已佩戴槽位的自定义背景图路径；空或加载失败时回退原版背景。</summary>
        public string path_background = "";

        /// <summary>稀有度，复用游戏 Rarity 枚举。</summary>
        public Rarity rarity = Rarity.R0_Normal;

        /// <summary>同组内排序权重。</summary>
        public int order = 0;

        // ---------- 数据字段 ----------

        /// <summary>属性加成，格式与 ActorTrait.base_stats 一致；null 表示无加成。</summary>
        public BaseStats base_stats;

        /// <summary>配方表：List + 二元组，支持任意多个资源；空表示无配方。</summary>
        public List<(string resource_id, int count)> recipe = new List<(string resource_id, int count)>();

        /// <summary>打造的金币消耗，负值钳制为 0；本期仅数据。</summary>
        public int gold_cost = 0;

        /// <summary>佩戴者死亡时该饰品是否掉落。</summary>
        public bool can_drop = true;

        /// <summary>同一生物最大可重复佩戴数量；-1（默认）表示可无限重复佩戴。</summary>
        public int max_repeat_count = -1;

        /// <summary>最大耐久度；&lt;= 0 表示无限耐久（默认 -1）；&gt; 0 为最大耐久。</summary>
        public int durability = -1;

        // ---------- 判定委托 ----------

        /// <summary>生物能否佩戴该饰品；null 等价于恒为 true。</summary>
        public AccessoryWearCheck can_wear;

        /// <summary>生物能否打造该饰品；null 等价于恒为 false。</summary>
        public AccessoryCraftCheck can_craft;

        // ---------- 动作回调 ----------

        public AccessoryBeforeDeathAction action_before_death;
        public AccessoryDeathAction action_death;
        public AccessoryHitAction action_get_hit;
        public AccessoryAttackAction action_attack_target;
        public AccessoryHealAction action_heal;
        public AccessorySpecialEffectAction action_special_effect;

        /// <summary>周期触发间隔（秒，游戏时间）；&lt;= 0 表示禁用。</summary>
        public float special_effect_interval = 0f;

        /// <summary>每次周期触发时的触发概率，钳制到 [0, 1]。</summary>
        public float special_effect_chance = 1f;

        public AccessoryEquipAction action_on_equip;
        public AccessoryEquipAction action_on_unequip;
        public AccessoryLevelUpAction action_on_level_up;
        public AccessoryKillAction action_on_kill;
        public AccessoryDurabilityZeroAction action_durability_zero;

        internal AccessoryAsset CloneWithId(string newId)
        {
            AccessoryAsset copy = (AccessoryAsset)MemberwiseClone();
            copy.id = newId;
            copy.recipe = recipe == null
                ? new List<(string resource_id, int count)>()
                : new List<(string resource_id, int count)>(recipe);
            if (base_stats != null)
            {
                copy.base_stats = (BaseStats)base_stats.Clone();
            }

            return copy;
        }
    }
}
