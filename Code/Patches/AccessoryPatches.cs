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

    /// <summary>受击：前缀可拦截本次伤害。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.getHit))]
    internal static class ActorGetHitPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Actor __instance, BaseSimObject pAttacker)
        {
            if (__instance == null)
            {
                return true;
            }

            return AccessoryDispatch.DispatchGetHit(__instance, pAttacker, __instance.current_tile);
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

    /// <summary>攻击：与原版 trait action_attack_target 同一调用点（Actor.attackTargetActions）。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.attackTargetActions))]
    internal static class ActorAttackTargetActionsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance, BaseSimObject pTarget, WorldTile pTile)
        {
            if (__instance == null)
            {
                return;
            }

            // 原版调用点位于伤害结算之后，返回值不可回退已造成的伤害，仅短路后续饰品并记录
            bool allowed = AccessoryDispatch.DispatchAttack(__instance, pTarget, pTile);
            if (!allowed)
            {
                ModLog.Info("action_attack_target intercepted attack (actor=" + __instance.data.id + ")");
            }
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

    /// <summary>周期效果：与原版 trait 特殊效果同一更新节拍（Actor.u7_checkAugmentationEffects）。</summary>
    [HarmonyPatch(typeof(Actor), "u7_checkAugmentationEffects")]
    internal static class ActorAugmentationEffectsPatch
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

    /// <summary>死亡掉落注入：在 Actor.die 移除原版装备（takeAwayItems）之后触发饰品掉落。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    internal static class ActorDieDropPatch
    {
        private static readonly MethodInfo DropMethod = typeof(AccessoryDropService).GetMethod(
            "DropOnDeath",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                MethodInfo mr = codes[i].operand as MethodInfo;
                if (mr != null && mr.Name == "takeAwayItems" && mr.DeclaringType != null && mr.DeclaringType.Name == "Actor")
                {
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Ldarg_0));
                    codes.Insert(i + 2, new CodeInstruction(OpCodes.Call, DropMethod));
                    break;
                }
            }

            return codes;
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

    /// <summary>生物更新节拍上尝试拾取当前格的饰品掉落物。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.updateAge))]
    internal static class ActorUpdateAgePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            if (__instance != null && AccessoryDropService.HasDrops)
            {
                AccessoryDropService.TryPickup(__instance);
            }
        }
    }

    /// <summary>世界清空时清理未拾取的饰品掉落物。</summary>
    [HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    internal static class MapBoxClearWorldPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            AccessoryDropService.ClearAllDrops();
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
