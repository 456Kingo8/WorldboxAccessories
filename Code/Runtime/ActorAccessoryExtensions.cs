using System;
using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>
    /// Actor 饰品扩展方法：佩戴、卸下、查询、槽位与槽位调整。
    /// </summary>
    public static class ActorAccessoryExtensions
    {
        // ---------- 佩戴 ----------

        public static Accessory addAccessory(this Actor actor, string assetId)
        {
            actor.tryAddAccessory(assetId, out Accessory result);
            return result;
        }

        public static Accessory addAccessory(this Actor actor, AccessoryAsset asset)
        {
            actor.tryAddAccessory(asset != null ? asset.id : null, out Accessory result);
            return result;
        }

        public static Accessory addAccessory(this Actor actor, string assetId, int slot)
        {
            actor.tryAddAccessory(assetId, slot, out Accessory result);
            return result;
        }

        public static AccessoryEquipResult tryAddAccessory(this Actor actor, string assetId, out Accessory result)
        {
            return TryAddInternal(actor, assetId, null, out result);
        }

        public static AccessoryEquipResult tryAddAccessory(this Actor actor, string assetId, int slot, out Accessory result)
        {
            return TryAddInternal(actor, assetId, slot, out result);
        }

        internal static AccessoryEquipResult TryAddInternal(Actor actor, string assetId, int? explicitSlot,
            out Accessory result, StoredAccessory stored = null, Func<Accessory, bool> commitTransfer = null)
        {
            // 回调可能复用调用方的 out 变量。只在本次操作结束后写回，不能用它判断是否提交。
            var status = TryEquipCore(actor, assetId, explicitSlot, stored, commitTransfer, out Accessory committed);
            result = committed;
            return status;
        }

        private static AccessoryEquipResult TryEquipCore(Actor actor, string assetId, int? explicitSlot,
            StoredAccessory stored, Func<Accessory, bool> commitTransfer, out Accessory committed)
        {
            committed = null;

            AccessoryAsset asset = AccessoryAssetLibrary.instance.get(assetId);
            if (asset == null)
            {
                return AccessoryEquipResult.InvalidAsset;
            }

            if (actor == null || !actor.isAlive())
            {
                return AccessoryEquipResult.InvalidActor;
            }

            string placedType = asset.type;
            AccessoryTypeAsset typeAsset = AccessoryTypeAssetLibrary.instance.get(placedType);
            if (typeAsset == null)
            {
                return AccessoryEquipResult.InvalidType;
            }

            if (!AccessoryPersistence.CanReceive(actor))
            {
                return AccessoryEquipResult.SaveLocked;
            }

            if (!AccessoryDispatch.CanWearSafe(actor, asset))
            {
                return AccessoryEquipResult.CannotWear;
            }

            if (asset.max_repeat_count >= 0)
            {
                int currentCount = 0;
                IReadOnlyList<Accessory> existing = actor.getAccessories(asset.type);
                for (int i = 0; i < existing.Count; i++)
                {
                    if (existing[i].asset != null && existing[i].asset.id == asset.id)
                    {
                        currentCount++;
                    }
                }

                if (currentCount >= asset.max_repeat_count)
                {
                    return AccessoryEquipResult.RepeatLimitReached;
                }
            }

            // can_wear 可触发延迟读档。复核后直接使用已恢复的组件，不能在建组件时才发现写锁。
            if (!AccessoryPersistence.CanReceive(actor))
            {
                return AccessoryEquipResult.SaveLocked;
            }

            bool DefinitionsCurrent() => asset.id == assetId && asset.type == placedType
                && ReferenceEquals(AccessoryAssetLibrary.instance.get(assetId), asset)
                && ReferenceEquals(AccessoryTypeAssetLibrary.instance.get(placedType), typeAsset);

            // 条件回调可能撤销或替换定义，不能对已失效的对象触发佩戴动作。
            if (!actor.isAlive() || !DefinitionsCurrent()) return AccessoryEquipResult.EquipInterrupted;

            AccessoryComponent comp = AccessoryRuntime.GetComponentRaw(actor, true);
            int slot;
            if (explicitSlot.HasValue)
            {
                slot = explicitSlot.Value;
                int max = comp.GetMaxSlots(asset.type);
                if (slot < 0 || slot >= max)
                {
                    return AccessoryEquipResult.SlotOutOfRange;
                }

                if (comp.GetAt(asset.type, slot) != null)
                {
                    return AccessoryEquipResult.SlotOccupied;
                }
            }
            else
            {
                slot = comp.FindFreeSlot(asset.type);
                if (slot < 0)
                {
                    return AccessoryEquipResult.NoFreeSlot;
                }
            }

            Accessory accessory = stored == null
                ? new Accessory(asset, AccessoryRuntime.NextUid(), actor, slot)
                : stored.CreateInstance(asset, actor, slot);
            if (!comp.Place(accessory))
            {
                return AccessoryEquipResult.SlotOccupied;
            }

            // 回调可操作其他饰品，甚至移除定义或释放人物。只认当前组件内的原实例。
            bool StillEquipped() => comp.Owns(accessory) && actor.data != null && actor.isAlive() && DefinitionsCurrent();

            accessory.equipping = true;
            try
            {
                actor.setStatsDirty();
                VanillaActorState vanillaState = AccessoryUi.CaptureVanillaState(actor);
                AccessoryDispatch.DispatchOnEquip(accessory, actor);
                if (!StillEquipped()) return AccessoryEquipResult.EquipInterrupted;

                AccessoryAPI.RaiseEquipped(accessory, StillEquipped);
                if (!StillEquipped()) return AccessoryEquipResult.EquipInterrupted;
                AccessoryUi.RefreshVanillaContainers(actor, vanillaState);
                if (!StillEquipped()) return AccessoryEquipResult.EquipInterrupted;

                // 双方写入都成功才结束试戴。失败时沿用下方回滚，只撤销本件。
                bool saved = commitTransfer != null ? commitTransfer(accessory) : AccessoryPersistence.Save(actor, accessory);
                if (!saved) return AccessoryEquipResult.EquipInterrupted;
                committed = accessory;
                return AccessoryEquipResult.Success;
            }
            finally
            {
                accessory.equipping = false;
                if (committed == null)
                {
                    // 临时件不参与嵌套保存，回滚时也只撤销这一件。
                    comp.Remove(accessory, placedType);
                    accessory.is_equipped = false;
                    accessory.wearer = null;
                    if (actor.data != null && ReferenceEquals(AccessoryRuntime.GetComponentRaw(actor, false), comp))
                    {
                        AccessoryPersistence.Save(actor);
                        actor.setStatsDirty();
                        if (actor.isAlive())
                        {
                            AccessoryUi.RefreshStats(actor);
                            AccessoryUi.RefreshForActor(actor);
                        }
                    }
                }
            }
        }

        // ---------- 卸下 ----------

        public static bool removeAccessory(this Actor actor, Accessory accessory)
        {
            if (actor == null || accessory == null || accessory.equipping || accessory.unequipping)
            {
                return false;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null || !comp.Owns(accessory)) return false;

            accessory.unequipping = true;
            try
            {
                VanillaActorState vanillaState = AccessoryUi.CaptureVanillaState(actor);
                // 保留旧槽供回调读取；联动卸下其他饰品不受影响。
                AccessoryDispatch.DispatchOnUnequip(accessory, actor);
                if (!comp.Owns(accessory) || !comp.Remove(accessory)) return false;

                accessory.is_equipped = false;
                actor.setStatsDirty();
                AccessoryAPI.RaiseUnequipped(accessory);
                AccessoryUi.RefreshVanillaContainers(actor, vanillaState);
                AccessoryPersistence.Save(actor);
                return true;
            }
            finally
            {
                if (!accessory.is_equipped) accessory.wearer = null;
                accessory.unequipping = false;
            }
        }

        public static bool removeAccessory(this Actor actor, string assetId)
        {
            if (actor == null || string.IsNullOrEmpty(assetId))
            {
                return false;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return false;
            }

            Accessory accessory = comp.FindByAsset(assetId);
            return accessory != null && actor.removeAccessory(accessory);
        }

        public static bool removeAccessoryAt(this Actor actor, string typeId, int slot)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return false;
            }

            Accessory accessory = comp.GetAt(typeId, slot);
            return accessory != null && actor.removeAccessory(accessory);
        }

        // ---------- 查询 ----------

        public static bool hasAccessory(this Actor actor, string assetId)
        {
            return actor.getAccessory(assetId) != null;
        }

        public static bool hasAccessory(this Actor actor, AccessoryAsset asset)
        {
            return asset != null && actor.hasAccessory(asset.id);
        }

        public static Accessory getAccessory(this Actor actor, string assetId)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return comp != null ? comp.FindByAsset(assetId) : null;
        }

        public static Accessory getAccessoryAt(this Actor actor, string typeId, int slot)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return comp != null ? comp.GetAt(typeId, slot) : null;
        }

        public static IReadOnlyList<Accessory> getAccessories(this Actor actor)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return comp != null ? (IReadOnlyList<Accessory>)comp.AllAccessories() : new List<Accessory>();
        }

        public static IReadOnlyList<Accessory> getAccessories(this Actor actor, string typeId)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return comp != null ? (IReadOnlyList<Accessory>)comp.GetByType(typeId) : new List<Accessory>();
        }

        // ---------- 槽位 ----------

        public static int getAccessoryMaxSlots(this Actor actor, string typeId)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return AccessoryComponent.GetMaxSlots(actor, typeId, comp);
        }

        public static int getAccessoryUsedSlots(this Actor actor, string typeId)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return comp != null ? comp.GetUsedSlots(typeId) : 0;
        }

        public static int getAccessoryFreeSlots(this Actor actor, string typeId)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            int max = AccessoryComponent.GetMaxSlots(actor, typeId, comp);
            SortedDictionary<int, Accessory> slots = comp?.GetSlotMap(typeId);
            if (max == 0 || slots == null)
            {
                return max;
            }

            // 超限实例仍处于佩戴状态，但不占用上限以内的空槽。
            int free = max;
            foreach (int slot in slots.Keys)
            {
                if (slot >= max) break;
                free--;
            }
            return free;
        }

        // ---------- 槽位调整 ----------

        public static bool moveAccessoryToSlot(this Actor actor, Accessory accessory, int targetSlot)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null || !comp.MoveAccessory(accessory, targetSlot))
            {
                return false;
            }

            AccessoryPersistence.Save(actor);
            AccessoryUi.RefreshAll();
            return true;
        }

        public static bool swapAccessorySlots(this Actor actor, string typeId, int slotA, int slotB)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null || !comp.SwapSlots(typeId, slotA, slotB))
            {
                return false;
            }

            AccessoryPersistence.Save(actor);
            AccessoryUi.RefreshAll();
            return true;
        }
    }
}
