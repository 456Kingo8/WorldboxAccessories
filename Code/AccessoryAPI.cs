using System;
using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>
    /// 面向其他模组的静态入口。
    /// </summary>
    public static class AccessoryAPI
    {
        public const string VERSION = "0.2.1";

        /// <summary>语义化版本号。</summary>
        public static string ApiVersion
        {
            get { return VERSION; }
        }

        /// <summary>注册表与补丁初始化完成后为 true。</summary>
        public static bool IsReady { get; internal set; }

        /// <summary>饰品佩戴成功后触发（按订阅顺序逐个隔离异常）。</summary>
        public static event Action<Accessory> OnAccessoryEquipped;

        /// <summary>饰品卸下完成后触发（wearer 仍可读，随后置 null）。</summary>
        public static event Action<Accessory> OnAccessoryUnequipped;

        // ---------- 注册表快捷方法 ----------

        public static AccessoryTypeAsset RegisterType(AccessoryTypeAsset asset)
        {
            return AccessoryTypeAssetLibrary.instance.add(asset);
        }

        public static AccessoryAssetGroup RegisterGroup(AccessoryAssetGroup asset)
        {
            return AccessoryAssetGroupLibrary.instance.add(asset);
        }

        public static AccessoryAsset RegisterAccessory(AccessoryAsset asset)
        {
            return AccessoryAssetLibrary.instance.add(asset);
        }

        public static AccessoryType GetType(string typeId)
        {
            return AccessoryType.of(typeId);
        }

        public static AccessoryAsset GetAccessory(string assetId)
        {
            return AccessoryAssetLibrary.instance.get(assetId);
        }

        public static AccessoryAssetGroup GetGroup(string groupId)
        {
            return AccessoryAssetGroupLibrary.instance.get(groupId);
        }

        // ---------- 条件与打造查询 ----------

        /// <summary>只判定 can_wear 委托（null 视为 true），不含槽位判定；异常视为不可佩戴。</summary>
        public static bool canWear(Actor actor, string assetId)
        {
            AccessoryAsset asset = AccessoryAssetLibrary.instance.get(assetId);
            if (asset == null || actor == null)
            {
                return false;
            }

            try
            {
                return asset.can_wear == null || asset.can_wear(actor, asset);
            }
            catch (Exception e)
            {
                ModLog.Error("can_wear failed (asset=" + asset.id + ", actor=" + actor.data.id + "): " + e);
                return false;
            }
        }

        /// <summary>资产不存在或 can_craft 为 null 时返回 false；异常视为不可打造。</summary>
        public static bool canCraft(Actor actor, string assetId)
        {
            AccessoryAsset asset = AccessoryAssetLibrary.instance.get(assetId);
            if (asset == null || asset.can_craft == null || actor == null)
            {
                return false;
            }

            try
            {
                return asset.can_craft(actor, asset);
            }
            catch (Exception e)
            {
                ModLog.Error("can_craft failed (asset=" + asset.id + ", actor=" + actor.data.id + "): " + e);
                return false;
            }
        }

        public static IReadOnlyList<AccessoryAsset> getWearableAccessories(Actor actor)
        {
            List<AccessoryAsset> result = new List<AccessoryAsset>();
            if (actor == null)
            {
                return result;
            }

            IReadOnlyList<AccessoryAsset> all = AccessoryAssetLibrary.instance.getAll();
            for (int i = 0; i < all.Count; i++)
            {
                if (canWear(actor, all[i].id))
                {
                    result.Add(all[i]);
                }
            }

            return result;
        }

        public static IReadOnlyList<AccessoryAsset> getCraftableAccessories(Actor actor)
        {
            List<AccessoryAsset> result = new List<AccessoryAsset>();
            if (actor == null)
            {
                return result;
            }

            IReadOnlyList<AccessoryAsset> all = AccessoryAssetLibrary.instance.getAll();
            for (int i = 0; i < all.Count; i++)
            {
                if (canCraft(actor, all[i].id))
                {
                    result.Add(all[i]);
                }
            }

            return result;
        }

        // ---------- 槽位加成 ----------

        public static void addSlotBonus(Actor actor, string typeId, string sourceKey, int delta)
        {
            if (actor == null || string.IsNullOrEmpty(sourceKey))
            {
                ModLog.Warning("addSlotBonus: invalid actor or sourceKey");
                return;
            }

            if (!AccessoryTypeAssetLibrary.instance.contains(typeId))
            {
                ModLog.Warning("addSlotBonus: unknown type '" + typeId + "'");
                return;
            }

            if (delta == 0)
            {
                removeSlotBonus(actor, typeId, sourceKey);
                return;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor, true);
            comp.SetBonus(typeId, sourceKey, delta);
            AccessoryPersistence.Save(actor);
            AccessoryUi.RefreshAll();
        }

        public static void removeSlotBonus(Actor actor, string typeId, string sourceKey)
        {
            if (actor == null || string.IsNullOrEmpty(sourceKey) || !AccessoryTypeAssetLibrary.instance.contains(typeId)) return;

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null || comp.GetBonus(typeId, sourceKey) == 0) return;

            comp.SetBonus(typeId, sourceKey, 0);
            AccessoryPersistence.Save(actor);
            AccessoryUi.RefreshAll();
        }

        public static int getSlotBonus(Actor actor, string typeId, string sourceKey)
        {
            if (actor == null || string.IsNullOrEmpty(sourceKey) || !AccessoryTypeAssetLibrary.instance.contains(typeId)) return 0;
            return AccessoryRuntime.GetComponent(actor)?.GetBonus(typeId, sourceKey) ?? 0;
        }

        public static int getSlotBonusTotal(Actor actor, string typeId)
        {
            if (actor == null || !AccessoryTypeAssetLibrary.instance.contains(typeId)) return 0;
            return AccessoryRuntime.GetComponent(actor)?.GetBonusTotal(typeId) ?? 0;
        }

        // ---------- 封存记录管理 ----------

        /// <summary>丢弃该生物全部封存记录。</summary>
        public static void purgeSealed(Actor actor)
        {
            AccessoryPersistence.PurgeSealed(actor);
        }

        /// <summary>查询指定 uid 是否处于封存状态。</summary>
        public static bool isSealed(Actor actor, long uid)
        {
            return AccessoryPersistence.IsSealed(actor, uid);
        }

        /// <summary>该生物封存记录数量。</summary>
        public static int getSealedCount(Actor actor)
        {
            return AccessoryPersistence.GetSealedCount(actor);
        }

        // ---------- 全局事件派发 ----------

        internal static void RaiseEquipped(Accessory accessory, Func<bool> stillEquipped)
        {
            Action<Accessory> handlers = OnAccessoryEquipped;
            Actor wearer = accessory?.wearer;
            try { AccessoryUi.RefreshStats(wearer); } catch (Exception e) { ModLog.Error("stats refresh failed: " + e); }
            try { AccessoryUi.RefreshForActor(wearer); } catch (Exception e) { ModLog.Error("UI refresh failed: " + e); }
            if (handlers == null)
            {
                return;
            }

            Delegate[] list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                // 刷新或前一个订阅者可能已使本次佩戴失效。
                if (!stillEquipped()) return;
                try
                {
                    ((Action<Accessory>)list[i])(accessory);
                }
                catch (Exception e)
                {
                    ModLog.Error("OnAccessoryEquipped subscriber failed: " + e);
                }
            }
        }

        internal static void RaiseUnequipped(Accessory accessory)
        {
            Action<Accessory> handlers = OnAccessoryUnequipped;
            try { AccessoryUi.RefreshStats(accessory != null ? accessory.wearer : null); } catch (Exception e) { ModLog.Error("stats refresh failed: " + e); }
            try { AccessoryUi.RefreshAll(); } catch (Exception e) { ModLog.Error("UI refresh failed: " + e); }
            if (handlers == null)
            {
                return;
            }

            Delegate[] list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                try
                {
                    ((Action<Accessory>)list[i])(accessory);
                }
                catch (Exception e)
                {
                    ModLog.Error("OnAccessoryUnequipped subscriber failed: " + e);
                }
            }
        }
    }
}
