using System.Collections.Generic;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品死亡掉落：
    /// 1. 击杀者存活时优先尝试佩戴（遵循 can_wear、槽位与最大佩戴数校验）；
    /// 2. 无法佩戴时参考原版装备掉落逻辑——死亡格所在城市存在时存入城市饰品仓库；
    /// 3. 无击杀者且无城市（或仓库已满）时不保留。
    /// </summary>
    internal static class AccessoryDropService
    {
        internal static StoredAccessory Snapshot(Accessory acc)
        {
            return new StoredAccessory
            {
                uid = acc.uid,
                asset_id = acc.asset != null ? acc.asset.id : "",
                durability = acc.durability,
                data = new Dictionary<string, string>(acc.custom_data)
            };
        }

        /// <summary>
        /// 尝试把一份饰品数据按正常佩戴流程装备给目标生物（保留 uid / 耐久 / custom_data）。
        /// 校验失败不产生任何修改。
        /// </summary>
        internal static bool TryEquipStored(Actor target, StoredAccessory item, string source,
            System.Func<Accessory, bool> commitTransfer = null)
        {
            if (item == null || item.transferring) return false;

            // 回调可能再次触发城市发放；只跳过本件，不阻塞同库的其他件。
            item.transferring = true;
            try
            {
                var result = ActorAccessoryExtensions.TryAddInternal(target, item.asset_id, null, out Accessory acc, item, commitTransfer);
                if (result != AccessoryEquipResult.Success) return false;

                item.uid = acc.uid;
                ModLog.Info("accessory equipped (source=" + source + ", asset=" + item.asset_id + ", uid=" + acc.uid
                    + ", actor=" + target.data.id + ")");
                return true;
            }
            finally
            {
                item.transferring = false;
            }
        }

        internal static void DropOnDeath(Actor actor, BaseSimObject killer)
        {
            if (actor == null)
            {
                return;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return;
            }

            WorldTile tile = actor.current_tile;
            City city = null;
            if (tile != null && tile.zone != null && tile.zone.hasCity())
            {
                city = tile.zone.city;
            }

            Actor killerActor = null;
            if (killer != null && killer.isActor() && killer.a != null && killer.a.isAlive())
            {
                killerActor = killer.a;
            }

            List<Accessory> all = comp.AllAccessories();
            bool changed = false;
            for (int i = 0; i < all.Count; i++)
            {
                Accessory acc = all[i];
                // 正在转交的实例仍归来源所有，不能再生成第二份掉落。
                if (acc.equipping || acc.asset == null || !acc.asset.can_drop || !comp.Owns(acc))
                {
                    continue;
                }

                StoredAccessory item = Snapshot(acc);
                if (!comp.Remove(acc)) continue;
                acc.is_equipped = false;
                acc.wearer = null;
                changed = true;

                ModLog.Info("accessory dropped on death (asset=" + item.asset_id + ", uid=" + item.uid
                    + ", actor=" + (actor.data != null ? actor.data.id.ToString() : "?") + ")");

                // 1. 击杀者优先尝试佩戴
                if (killerActor != null && TryEquipStored(killerActor, item, "killer"))
                {
                    continue;
                }

                // 2. 参考原版装备掉落逻辑：死亡格所在城市存在时存入城市饰品仓库
                if (city != null)
                {
                    if (CityAccessoryStorage.TryStore(city, item))
                    {
                        continue;
                    }

                    ModLog.Info("city accessory warehouse full or unavailable, accessory lost (asset=" + item.asset_id
                        + ", uid=" + item.uid + ", city=" + (city.data != null ? city.data.id.ToString() : "?") + ")");
                    continue;
                }

                // 3. 无击杀者可佩戴、无城市：按原版无主物品逻辑不保留
                ModLog.Info("accessory lost (no killer equip and no city): asset=" + item.asset_id + ", uid=" + item.uid);
            }

            if (changed)
            {
                comp.InvalidateCache();
                actor.setStatsDirty();
                AccessoryPersistence.Save(actor);
            }
        }
    }
}
