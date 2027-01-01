using System;
using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>
    /// 事件分发：按事件优先级降序、uid 升序调用，异常隔离，可拦截事件短路。
    /// </summary>
    internal static class AccessoryDispatch
    {
        internal static (Delegate callback, int priority) GetCallback(AccessoryAsset asset, AccessoryEvent ev)
        {
            switch (ev)
            {
                case AccessoryEvent.AttackTarget: return (asset.action_attack_target, asset.action_attack_target_priority);
                case AccessoryEvent.BeforeDeath: return (asset.action_before_death, asset.action_before_death_priority);
                case AccessoryEvent.Death: return (asset.action_death, asset.action_death_priority);
                case AccessoryEvent.GetHit: return (asset.action_get_hit, asset.action_get_hit_priority);
                case AccessoryEvent.Heal: return (asset.action_heal, asset.action_heal_priority);
                case AccessoryEvent.SpecialEffect: return (asset.action_special_effect, asset.action_special_effect_priority);
                case AccessoryEvent.LevelUp: return (asset.action_on_level_up, asset.action_on_level_up_priority);
                case AccessoryEvent.Kill: return (asset.action_on_kill, asset.action_on_kill_priority);
                default: return (null, -1);
            }
        }

        private static void LogError(string eventName, Accessory acc, Exception e)
        {
            long actorId = acc != null && acc.wearer != null && acc.wearer.data != null ? acc.wearer.data.id : 0L;
            string assetId = acc != null && acc.asset != null ? acc.asset.id : "?";
            ModLog.Error("callback " + eventName + " failed (asset=" + assetId + ", uid=" + (acc != null ? acc.uid : 0L) + ", actor=" + actorId + "): " + e);
        }

        internal static bool CanWearSafe(Actor actor, AccessoryAsset asset)
        {
            if (actor == null || asset == null)
            {
                return false;
            }

            try
            {
                return asset.can_wear == null || asset.can_wear(actor, asset);
            }
            catch (Exception e)
            {
                ModLog.Error("can_wear failed (asset=" + asset.id + ", actor=" + (actor.data != null ? actor.data.id : 0L) + "): " + e);
                return false;
            }
        }

        internal static bool DispatchAttack(Actor attacker, BaseSimObject target, WorldTile tile)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(attacker);
            if (comp == null)
            {
                return true;
            }

            List<Accessory> list = comp.GetEventList(AccessoryEvent.AttackTarget);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                AccessoryAttackAction action = acc.asset.action_attack_target;
                if (action == null)
                {
                    continue;
                }

                bool allowed;
                try
                {
                    allowed = action(attacker, target, tile);
                }
                catch (Exception e)
                {
                    LogError("action_attack_target", acc, e);
                    allowed = true;
                }

                if (!allowed)
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool DispatchGetHit(Actor defender, BaseSimObject attacker, ref float pDamage, WorldTile tile)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(defender);
            if (comp == null)
            {
                return true;
            }

            List<Accessory> list = comp.GetEventList(AccessoryEvent.GetHit);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                AccessoryHitAction action = acc.asset.action_get_hit;
                if (action == null)
                {
                    continue;
                }

                float previous = pDamage;
                bool allowed;
                try
                {
                    allowed = action(defender, attacker, ref pDamage, tile);
                }
                catch (Exception e)
                {
                    pDamage = previous;
                    LogError("action_get_hit", acc, e);
                    continue;
                }

                if (float.IsNaN(pDamage) || float.IsInfinity(pDamage))
                {
                    pDamage = previous;
                }

                if (!allowed)
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool DispatchHeal(Actor actor, ref float amount, WorldTile tile)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return true;
            }

            List<Accessory> list = comp.GetEventList(AccessoryEvent.Heal);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                AccessoryHealAction action = acc.asset.action_heal;
                if (action == null)
                {
                    continue;
                }

                bool allowed;
                try
                {
                    allowed = action(actor, ref amount, tile);
                }
                catch (Exception e)
                {
                    LogError("action_heal", acc, e);
                    allowed = true;
                }

                if (!allowed)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>死亡事件开始：重置每个饰品实例的“本次死亡已触发”标记。</summary>
        internal static void BeginDeathEvent(Actor actor)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return;
            }

            List<Accessory> all = comp.AllAccessories();
            for (int i = 0; i < all.Count; i++)
            {
                all[i].death_action_fired = false;
            }
        }

        /// <summary>返回 true 放行死亡；false 免疫此次死亡。</summary>
        internal static bool DispatchBeforeDeath(Actor actor)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return true;
            }

            List<Accessory> list = comp.GetEventList(AccessoryEvent.BeforeDeath);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                AccessoryBeforeDeathAction action = acc.asset.action_before_death;
                if (action == null)
                {
                    continue;
                }

                bool allowed;
                try
                {
                    allowed = action(actor, actor.current_tile);
                }
                catch (Exception e)
                {
                    LogError("action_before_death", acc, e);
                    allowed = true;
                }

                if (!allowed)
                {
                    return false;
                }
            }

            return true;
        }

        internal static void DispatchDeath(Actor actor)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return;
            }

            List<Accessory> list = comp.GetEventList(AccessoryEvent.Death);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null || acc.death_action_fired)
                {
                    continue;
                }

                AccessoryDeathAction action = acc.asset.action_death;
                acc.death_action_fired = true;
                if (action == null)
                {
                    continue;
                }

                try
                {
                    action(actor, actor.current_tile);
                }
                catch (Exception e)
                {
                    LogError("action_death", acc, e);
                }
            }
        }

        internal static void DispatchLevelUp(Actor actor, int newLevel)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return;
            }

            List<Accessory> list = comp.GetEventList(AccessoryEvent.LevelUp);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                AccessoryLevelUpAction action = acc.asset.action_on_level_up;
                if (action == null)
                {
                    continue;
                }

                try
                {
                    action(actor, newLevel);
                }
                catch (Exception e)
                {
                    LogError("action_on_level_up", acc, e);
                }
            }
        }

        internal static void DispatchKill(Actor killer, Actor victim, WorldTile tile)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(killer);
            if (comp == null)
            {
                return;
            }

            List<Accessory> list = comp.GetEventList(AccessoryEvent.Kill);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                AccessoryKillAction action = acc.asset.action_on_kill;
                if (action == null)
                {
                    continue;
                }

                try
                {
                    action(killer, victim, tile);
                }
                catch (Exception e)
                {
                    LogError("action_on_kill", acc, e);
                }
            }
        }

        internal static void DispatchPeriodic(Actor actor)
        {
            if (actor == null || !actor.isAlive())
            {
                return;
            }

            // 直接查询已存在组件，避免每 tick 对无饰品生物执行存档恢复逻辑
            AccessoryComponent comp = AccessoryRuntime.GetComponentRaw(actor, false);
            if (comp == null)
            {
                return;
            }

            double now = World.world.getCurWorldTime();
            if (comp.last_tick_time >= 0 && now - comp.last_tick_time < 1.0)
            {
                return;
            }

            comp.last_tick_time = now;

            List<Accessory> list = comp.GetEventList(AccessoryEvent.SpecialEffect);
            for (int i = 0; i < list.Count; i++)
            {
                Accessory acc = list[i];
                if (!acc.is_equipped || acc.asset == null)
                {
                    continue;
                }

                AccessoryAsset asset = acc.asset;
                AccessorySpecialEffectAction action = asset.action_special_effect;
                if (action == null || asset.special_effect_interval <= 0f)
                {
                    continue;
                }

                double elapsed = World.world.getWorldTimeElapsedSince(acc.special_last_time);
                if (elapsed < asset.special_effect_interval)
                {
                    continue;
                }

                acc.special_last_time = now;

                float chance = asset.special_effect_chance;
                if (chance < 1f && (chance <= 0f || !Randy.randomChance(chance)))
                {
                    continue;
                }

                try
                {
                    action(actor, actor.current_tile);
                }
                catch (Exception e)
                {
                    LogError("action_special_effect", acc, e);
                }
            }
        }

        internal static void DispatchOnEquip(Accessory acc, Actor actor)
        {
            if (acc == null || acc.asset == null || acc.asset.action_on_equip == null)
            {
                return;
            }

            try
            {
                acc.asset.action_on_equip(acc, actor);
            }
            catch (Exception e)
            {
                LogError("action_on_equip", acc, e);
            }
        }

        internal static void DispatchOnUnequip(Accessory acc, Actor actor)
        {
            if (acc == null || acc.asset == null || acc.asset.action_on_unequip == null)
            {
                return;
            }

            try
            {
                acc.asset.action_on_unequip(acc, actor);
            }
            catch (Exception e)
            {
                LogError("action_on_unequip", acc, e);
            }
        }
    }
}
