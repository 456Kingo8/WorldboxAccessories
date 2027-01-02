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

    /// <summary>这里只拦截濒死反应。原版稍后才判死，获救时不会进入死亡提交分支。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.checkCallbacksOnDeath))]
    internal static class ActorCheckCallbacksOnDeathPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(Actor __instance)
        {
            if (__instance == null || AccessoryDispatch.DispatchBeforeDeath(__instance))
            {
                return true;
            }

            if (__instance.getHealth() <= 0)
            {
                __instance.setHealth(1, true);
            }
            return false;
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

            // 先限制加法范围，再截断小数。float 无法精确表示 int.MaxValue。
            int limit = int.MaxValue - Math.Max(0, __instance.getHealth());
            __0 = amount <= 0f ? 0 : (double)amount >= limit ? limit : (int)amount;
            return true;
        }
    }

    /// <summary>
    /// 攻击：在 MapBox.applyAttack 伤害结算前分发。返回 false 只跳过当前目标的结算，
    /// 保留原版 attackTargetActions 特质动作，不占用命中名额。
    /// </summary>
    [HarmonyPatch(typeof(MapBox), nameof(MapBox.applyAttack))]
    internal static class MapBoxApplyAttackPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(AttackData pData, BaseSimObject pTargetToCheck, ref AttackDataResult __result)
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

                // 只跳过当前目标。默认值 Hit 会触发命中特效并扣减剩余目标数。
                __result = AttackDataResult.Continue;
                ModLog.Info("action_attack_target intercepted attack (actor=" + (attacker.data?.id ?? 0L) + ")");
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

    /// <summary>击杀者获得击杀奖励后通知；常规战死时早于死者进入 die。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.newKillAction))]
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
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            MethodInfo apply = AccessTools.Method(typeof(AccessoryStatInjector), nameof(AccessoryStatInjector.Apply));
            MethodInfo hasStatus = AccessTools.Method(typeof(BaseSimObject), "hasStatus", new[] { typeof(string) });
            // 0.51.2 有两处 possessed 检查；特质合并后接条件跳转，后面的状态缓存写入不能替代它。
            for (int i = 0; apply != null && hasStatus != null && i + 4 < codes.Count; i++)
            {
                if (codes[i].opcode != OpCodes.Ldarg_0 || codes[i + 1].opcode != OpCodes.Ldarg_0
                    || codes[i + 2].opcode != OpCodes.Ldstr || (codes[i + 2].operand as string) != "possessed"
                    || !codes[i + 3].Calls(hasStatus)
                    || (codes[i + 4].opcode != OpCodes.Brfalse_S && codes[i + 4].opcode != OpCodes.Brfalse)) continue;

                // 特质枚举后的 leave 指向此处，注入后仍须从加成逻辑开始执行。
                var loadActor = new CodeInstruction(OpCodes.Ldarg_0);
                codes[i].MoveLabelsTo(loadActor);
                codes.Insert(i, loadActor);
                codes.Insert(i + 1, new CodeInstruction(OpCodes.Call, apply));
                ModLog.Info("Actor.updateStats: 已在特质合并后注入饰品 base_stats，指令索引 " + i);
                return codes;
            }

            ModLog.Warning("Actor.updateStats: 未找到特质合并后的注入点，饰品 base_stats 不会生效，请检查游戏版本及其他补丁。");
            return codes;
        }
    }

    /// <summary>仅在 die 首次提交死亡时通知，原版正常返回后再转交饰品。</summary>
    [HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    internal static class ActorDieDropPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Actor __instance, out AccessoryComponent __state)
        {
            __state = null;
            if (__instance?.data == null || !__instance.isAlive()) return;

            AccessoryComponent comp = AccessoryRuntime.GetComponent(__instance);
            if (comp == null || comp.death != null) return;

            // die 内可能清空 attackedBy。只有最外层调用持有转交和清理权限。
            comp.death = new AccessoryComponent.DeathContext
            {
                actorId = __instance.data.id,
                killer = __instance.attackedBy
            };
            __state = comp;
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            MethodInfo alive = typeof(NanoObject).GetMethod(nameof(NanoObject.isAlive), Type.EmptyTypes);
            MethodInfo setAlive = typeof(NanoObject).GetMethod(nameof(NanoObject.setAlive), new[] { typeof(bool) });
            int match = -1;
            // 0.51.2 的调用目标是 NanoObject 的虚方法。已死对象会直接跳过整个分支。
            for (int i = 0; alive != null && setAlive != null && i + 5 < codes.Count; i++)
            {
                if (codes[i].opcode != OpCodes.Ldarg_0 || !codes[i + 1].Calls(alive)
                    || (codes[i + 2].opcode != OpCodes.Brfalse && codes[i + 2].opcode != OpCodes.Brfalse_S)
                    || codes[i + 3].opcode != OpCodes.Ldarg_0 || !codes[i + 4].LoadsConstant(0L)
                    || !codes[i + 5].Calls(setAlive)) continue;

                if (match >= 0)
                {
                    match = -1;
                    break;
                }
                match = i;
            }

            if (match < 0)
            {
                ModLog.Warning("Actor.die: 无法唯一定位活体分支的 setAlive(false)，已停用饰品死亡通知与掉落，请检查游戏版本及其他补丁。");
                return codes;
            }

            // 原版短跳转跨 123 字节，插入 6 字节后会越界。保留原跳转目标，不移动后续标签。
            codes[match + 2].opcode = OpCodes.Brfalse;
            codes.Insert(match + 6, new CodeInstruction(OpCodes.Ldarg_0));
            codes.Insert(match + 7, new CodeInstruction(OpCodes.Call,
                typeof(ActorDieDropPatch).GetMethod(nameof(ConfirmDeath), BindingFlags.Static | BindingFlags.NonPublic)));
            return codes;
        }

        private static void ConfirmDeath(Actor actor)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponentRaw(actor, false);
            var death = comp?.death;
            if (death == null || death.confirmed || actor.data?.id != death.actorId || actor.isAlive()) return;

            death.confirmed = true;
            AccessoryDispatch.DispatchDeath(comp);
        }

        [HarmonyPostfix]
        private static void Postfix(Actor __instance, AccessoryComponent __state)
        {
            var death = __state?.death;
            if (death == null || !death.confirmed || __instance.data?.id != death.actorId || __instance.isAlive()
                || !ReferenceEquals(AccessoryRuntime.GetComponentRaw(__instance, false), __state)) return;

            AccessoryDropService.DropOnDeath(__instance, death.killer);
        }

        [HarmonyFinalizer]
        private static void Finalizer(AccessoryComponent __state)
        {
            // 原方法异常退出时后缀不执行，也要释放攻击者引用，不吞掉原异常。
            if (__state != null) __state.death = null;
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

    // 此时原版已完成存档转换和清图，城市与人物列表尚未被逐项加载、清空。
    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.loadCities))]
    internal static class AccessoryLoadCitiesPatch
    {
        [HarmonyPrefix]
        private static void Prefix(SavedMap ___data)
        {
            AccessoryUidMigration.Prepare(___data);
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

    // SavedMap.create 在此方法返回后才收集 ActorData。
    [HarmonyPatch(typeof(Actor), nameof(Actor.prepareForSave))]
    internal static class ActorPrepareForSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
            AccessoryPersistence.FlushPending(__instance);
        }
    }

    // 原版销毁城市后会把 City 放回对象池。
    [HarmonyPatch(typeof(City), nameof(City.Dispose))]
    internal static class CityAccessoryDisposePatch
    {
        [HarmonyPostfix]
        private static void Postfix(City __instance)
        {
            CityAccessoryStorage.Forget(__instance);
        }
    }

    // CityManager.save 在 City.save 返回后收集 CityData，未访问过的城市无需加载仓库。
    [HarmonyPatch(typeof(City), nameof(City.save))]
    internal static class CityAccessorySavePatch
    {
        [HarmonyPostfix]
        private static void Postfix(City __instance)
        {
            CityAccessoryStorage.FlushPending(__instance);
        }
    }

    // 0.51.2 的 updateAge 只在跨年时调用；计时任务在非暂停的串行 Post 阶段逐人物执行。
    [HarmonyPatch(typeof(Actor), nameof(Actor.u8_checkUpdateTimers))]
    internal static class ActorUpdateTimersPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Actor __instance)
        {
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
            AccessoryRuntime.ClearUidReservations();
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
