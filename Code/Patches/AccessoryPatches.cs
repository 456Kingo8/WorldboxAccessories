using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace WorldboxAccessories
{
    /// <summary>
    /// Harmony 补丁注册与事件调用点。
    /// </summary>
    internal static class AccessoryPatches
    {
        private const string HARMONY_ID = "WorldboxAccessories";
        private static Harmony _harmony;
        private static bool _patched;

        internal static void Initialize()
        {
            if (_patched)
            {
                return;
            }

            _harmony = new Harmony(HARMONY_ID);
            _harmony.PatchAll(Assembly.GetExecutingAssembly());
            _patched = true;
        }

        internal static void Reload()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }

            _patched = false;
            Initialize();
        }
    }

    /// <summary>
    /// 死亡前（最低优先级，可免疫死亡）+ 死亡后回调。
    /// 与原版 trait 的 action_death 同一调用点：Actor.checkCallbacksOnDeath。
    /// </summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.checkCallbacksOnDeath))]
    internal static class ActorCheckCallbacksOnDeathPatch
    {
        [ThreadStatic]
        private static HashSet<long> _immuneActors;

        [HarmonyPrefix]
        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(Actor __instance)
        {
            if (__instance == null)
            {
                return true;
            }

            AccessoryDispatch.BeginDeathEvent(__instance);
            if (AccessoryDispatch.DispatchBeforeDeath(__instance))
            {
                if (_immuneActors != null)
                {
                    _immuneActors.Remove(__instance.data.id);
                }

                return true;
            }

            // 免疫此次死亡：存活且生命值至少修正为 1
            if (__instance.getHealth() <= 0)
            {
                __instance.setHealth(1, true);
            }

            if (_immuneActors == null)
            {
                _immuneActors = new HashSet<long>();
            }

            _immuneActors.Add(__instance.data.id);
            return false;
        }

        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            if (__instance == null)
            {
                return;
            }

            long id = __instance.data.id;
            if (_immuneActors != null && _immuneActors.Remove(id))
            {
                return;
            }

            AccessoryDispatch.DispatchDeath(__instance);
        }
    }

    /// <summary>受击：前缀可修改或取消伤害，但保留原版受击流程（trait/状态回调、受击反馈等）。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.getHit))]
    internal static class ActorGetHitPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Actor __instance, BaseSimObject pAttacker, ref float pDamage, ref bool pCheckDamageReduction)
        {
            if (__instance == null)
            {
                return true;
            }

            float originalDamage = pDamage;
            bool allowed = AccessoryDispatch.DispatchGetHit(__instance, pAttacker, ref pDamage, __instance.current_tile);
            if (!allowed || (pDamage <= 0f && pDamage != originalDamage))
            {
                // 仅取消或最终改为非正数时绕过原版最低 1 点修正，仍执行 getHit 的受击回调。
                pDamage = 0f;
                pCheckDamageReduction = false;
            }

            return true;
        }
    }

    /// <summary>回血：前缀可通过 ref 修改回血量，返回 false 取消本次回血。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.restoreHealth))]
    internal static class ActorRestoreHealthPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Actor __instance, ref int __0)
        {
            if (__instance == null)
            {
                return true;
            }

            float amount = __0;
            if (!AccessoryDispatch.DispatchHeal(__instance, ref amount, __instance.current_tile))
            {
                return false;
            }

            int adjusted = (int)amount;
            __0 = adjusted < 0 ? 0 : adjusted;
            return true;
        }
    }

    /// <summary>
    /// 攻击：在 MapBox.applyAttack 伤害结算前分发，返回 false 取消本次攻击（不造成伤害、不触发击杀/击退等），
    /// 同时仍调用原版 attackTargetActions 以保留原版 trait 的 action_attack_target 行为。
    /// </summary>
    [HarmonyPatch(typeof(MapBox), nameof(MapBox.applyAttack))]
    internal static class MapBoxApplyAttackPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(AttackData pData, BaseSimObject pTargetToCheck)
        {
            BaseSimObject initiator = pData.initiator;
            if (initiator == null || !initiator.isActor() || initiator.a == null)
            {
                return true;
            }

            Actor attacker = initiator.a;
            BaseSimObject target = pTargetToCheck != null ? pTargetToCheck : pData.target;
            bool allowed = AccessoryDispatch.DispatchAttack(attacker, target, pData.hit_tile);
            if (!allowed)
            {
                // 保留原版 trait 动作（其返回值在原版中不参与拦截），但跳过本次攻击的伤害与后续结算
                try
                {
                    attacker.attackTargetActions(target, pData.hit_tile);
                }
                catch (System.Exception e)
                {
                    ModLog.Error("action_attack_target vanilla passthrough failed: " + e);
                }

                ModLog.Info("action_attack_target intercepted attack (actor=" + attacker.data.id + ")");
                return false;
            }

            return true;
        }
    }

    /// <summary>升级后回调。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.levelUp))]
    internal static class ActorLevelUpPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            if (__instance == null || __instance.data == null)
            {
                return;
            }

            AccessoryDispatch.DispatchLevelUp(__instance, __instance.data.level);
        }
    }

    /// <summary>击杀后回调：佩戴者为击杀者，目标死亡结算完成时调用。</summary>
    [HarmonyPatch(typeof (Actor), nameof(Actor.newKillAction))]
    internal static class ActorNewKillActionPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance, Actor pDeadUnit)
        {
            if (__instance == null || pDeadUnit == null)
            {
                return;
            }

            AccessoryDispatch.DispatchKill(__instance, pDeadUnit, __instance.current_tile);
        }
    }

    // 周期效果改在 Actor.updateAge（每 tick 对所有生物调用，主线程）触发：
    // 原版 u7_checkAugmentationEffects 只会对拥有原版周期特质的生物执行，无特质生物不会调用。

    /// <summary>生物释放：清理佩戴者组件。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.Dispose))]
    internal static class ActorDisposePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            AccessoryRuntime.RemoveComponent(__instance);
        }
    }


    [HarmonyPatch(typeof(BaseStatAsset), nameof(BaseStatAsset.getLocaleID))]
    internal static class SlotStatLocalePatch
    {
        [HarmonyPrefix]
        private static void Prefix(BaseStatAsset __instance)
        {
            if (__instance is AccessorySlotStat stat)
            {
                stat.RefreshLocale();
            }
        }
    }

    // 部分种类可能早于原版属性库初始化注册。
    [HarmonyPatch(typeof(BaseStatsLibrary), nameof(BaseStatsLibrary.init))]
    internal static class BaseStatsLibraryInitPatch
    {
        [HarmonyPostfix]
        private static void Postfix(BaseStatsLibrary __instance)
        {
            AccessorySlotStat.RegisterAll(__instance);
        }
    }

    /// <summary>属性加成注入：Actor.updateStats 中全部 trait 叠加完成后叠加饰品 base_stats。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.updateStats))]
    internal static class ActorUpdateStatsPatch
    {
        private static readonly MethodInfo InjectMethod = typeof(AccessoryStatInjector).GetMethod(
            "Apply",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i + 2 < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ldarg_0
                    && codes[i + 1].opcode == OpCodes.Ldarg_0
                    && codes[i + 2].opcode == OpCodes.Ldstr
                    && (codes[i + 2].operand as string) == "possessed")
                {
                    codes.Insert(i, new CodeInstruction(OpCodes.Ldarg_0));
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Call, InjectMethod));
                    break;
                }
            }

            return codes;
        }
    }

    /// <summary>
    /// 死亡掉落：Actor.die 前捕获击杀者（原版 die 可能在内部清空 attackedBy），
    /// die 完成后触发饰品掉落处理（击杀者优先佩戴 → 城市饰品仓库 → 丢弃）。
    /// </summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    internal static class ActorDieDropPatch
    {
        private static readonly Dictionary<Actor, BaseSimObject> _killers = new Dictionary<Actor, BaseSimObject>();

        [HarmonyPrefix]
        private static void Prefix(Actor __instance)
        {
            if (__instance != null)
            {
                _killers[__instance] = __instance.attackedBy;
            }
        }

        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            if (__instance == null)
            {
                return;
            }

            BaseSimObject killer;
            if (!_killers.TryGetValue(__instance, out killer))
            {
                killer = null;
            }

            _killers.Remove(__instance);
            AccessoryDropService.DropOnDeath(__instance, killer);
        }
    }

    /// <summary>城市分配 Item（City.giveItem）后插入饰品分配：尝试把城市饰品仓库中可佩戴的饰品交给该生物。</summary>
    [HarmonyPatch(typeof(City), nameof(City.giveItem))]
    internal static class CityGiveItemPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor pActor, City pCity)
        {
            if (pActor == null)
            {
                return;
            }

            City city = pCity != null ? pCity : pActor.city;
            if (city == null)
            {
                return;
            }

            try
            {
                CityAccessoryStorage.TryGiveOne(city, pActor);
            }
            catch (Exception e)
            {
                ModLog.Error("city accessory distribution failed: " + e);
            }
        }
    }

    /// <summary>生物创建后尝试恢复饰品数据。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.create))]
    internal static class ActorCreatePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            if (__instance != null)
            {
                AccessoryPersistence.EnsureRestored(__instance);
            }
        }
    }

    /// <summary>生物更新节拍：周期效果触发与饰品掉落物拾取。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.updateAge))]
    internal static class ActorUpdateAgePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            if (__instance == null)
            {
                return;
            }

            AccessoryDispatch.DispatchPeriodic(__instance);
        }
    }

    // 在原版读取当帧绘制列表前按需注册，也适用于渲染系统启动后才加载的模组。
    [HarmonyPatch(typeof(QuantumSpriteManager), nameof(QuantumSpriteManager.updateSystems))]
    internal static class AccessoryActorRenderPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            AccessoryActorRenderer.EnsureRegistered();
        }
    }

    /// <summary>世界清空时清理饰品引用记录和城市仓库缓存。</summary>
    [HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    internal static class MapBoxClearWorldPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            AccessoryPersistence.OnWorldCleared();
            CityAccessoryStorage.OnWorldCleared();
        }
    }


    /// <summary>城市窗口打开时在库存页签（content_inventory）中插入饰品仓库分组。</summary>
    [HarmonyPatch(typeof(CityWindow), nameof(CityWindow.startShowingWindow))]
    internal static class CityWindowStartShowingPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CityWindow __instance)
        {
            if (__instance != null)
            {
                CityAccessoryWindowUi.AttachOrRefresh(__instance);
            }
        }
    }

    /// <summary>生物窗口打开时在装备栏下方构建饰品栏位区块。</summary>
    [HarmonyPatch(typeof(UnitWindow), nameof(UnitWindow.OnEnable))]
    internal static class UnitWindowOnEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UnitWindow __instance)
        {
            if (__instance != null)
            {
                AccessoryWindowUi.AttachOrRefresh(__instance);
            }
        }
    }
}
