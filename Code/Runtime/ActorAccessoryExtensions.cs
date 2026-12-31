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

        private static AccessoryEquipResult TryAddInternal(Actor actor, string assetId, int? explicitSlot, out Accessory result)
        {
            result = null;

            AccessoryAsset asset = AccessoryAssetLibrary.instance.get(assetId);
            if (asset == null)
            {
                return AccessoryEquipResult.InvalidAsset;
            }

            if (actor == null || !actor.isAlive())
            {
                return AccessoryEquipResult.InvalidActor;
            }

            AccessoryTypeAsset typeAsset = AccessoryTypeAssetLibrary.instance.get(asset.type);
            if (typeAsset == null)
            {
                return AccessoryEquipResult.InvalidType;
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

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor, true);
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

            Accessory accessory = new Accessory(asset, AccessoryRuntime.NextUid(), actor, slot);
            if (!comp.Place(accessory))
            {
                return AccessoryEquipResult.SlotOccupied;
            }

            actor.setStatsDirty();
            result = accessory;
            VanillaActorState vanillaState = AccessoryUi.CaptureVanillaState(actor);
            AccessoryDispatch.DispatchOnEquip(accessory, actor);
            AccessoryAPI.RaiseEquipped(accessory);
            AccessoryUi.RefreshVanillaContainers(actor, vanillaState);
            AccessoryPersistence.Save(actor);
            return AccessoryEquipResult.Success;
        }

        // ---------- 卸下 ----------

        public static bool removeAccessory(this Actor actor, Accessory accessory)
        {
            if (actor == null || accessory == null)
            {
                return false;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null || !comp.Contains(accessory))
            {
                return false;
            }

            VanillaActorState vanillaState = AccessoryUi.CaptureVanillaState(actor);

            // 卸下回调执行时实例与槽位仍可读
            AccessoryDispatch.DispatchOnUnequip(accessory, actor);

            comp.Remove(accessory);
            actor.setStatsDirty();
            accessory.is_equipped = false;

            AccessoryAPI.RaiseUnequipped(accessory);
            AccessoryUi.RefreshVanillaContainers(actor, vanillaState);
            accessory.wearer = null;
            AccessoryPersistence.Save(actor);
            return true;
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
            if (comp != null)
            {
                return comp.GetMaxSlots(typeId);
            }

            // 尚无组件（未佩戴且无槽位加成）时按种类默认槽位数计算
            AccessoryTypeAsset typeAsset = AccessoryTypeAssetLibrary.instance.get(typeId);
            if (typeAsset == null || typeAsset.default_slots <= 0)
            {
                return 0;
            }

            return typeAsset.default_slots;
        }

        public static int getAccessoryUsedSlots(this Actor actor, string typeId)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return comp != null ? comp.GetUsedSlots(typeId) : 0;
        }

        public static int getAccessoryFreeSlots(this Actor actor, string typeId)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return actor.getAccessoryMaxSlots(typeId);
            }

            int free = comp.GetMaxSlots(typeId) - comp.GetUsedSlots(typeId);
            return free < 0 ? 0 : free;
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
            return true;
        }
    }
}
