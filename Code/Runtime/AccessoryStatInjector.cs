using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>
    /// 属性注入：在 Actor.updateStats 完成全部 trait 的 base_stats 叠加之后调用，
    /// 按 uid 升序叠加已佩戴饰品的 base_stats（与 trait 相同的 mergeStats 规则）。
    /// 并行 Job 中仅读取快照，不写共享状态。
    /// </summary>
    internal static class AccessoryStatInjector
    {
        internal static void Apply(Actor actor)
        {
            if (actor == null || actor.stats == null)
            {
                return;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return;
            }

            List<Accessory> all = comp.AllAccessories();
            for (int i = 0; i < all.Count; i++)
            {
                Accessory acc = all[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                BaseStats stats = acc.asset.base_stats;
                if (stats != null)
                {
                    actor.stats.mergeStats(stats, 1f);
                }
            }
        }
    }
}
