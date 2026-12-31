using System;
using System.Collections.Generic;

namespace WorldboxAccessories
{
    internal sealed class DroppedAccessory
    {
        internal string asset_id;
        internal long uid;
        internal int durability;
        internal Dictionary<string, string> data = new Dictionary<string, string>();
    }

    /// <summary>
    /// 饰品死亡掉落：在 Actor.die 完成后触发（Postfix，保证无原版装备的生物也会掉落）。
    /// 掉落物按所在格记录；生物经过时按正常佩戴流程尝试拾取佩戴。
    /// </summary>
    internal static class AccessoryDropService
    {
        private static readonly object _lock = new object();

        private static readonly Dictionary<WorldTile, List<DroppedAccessory>> _drops =
            new Dictionary<WorldTile, List<DroppedAccessory>>();

        internal static void DropOnDeath(Actor actor)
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
            List<Accessory> all = comp.AllAccessories();
            bool changed = false;
            for (int i = 0; i < all.Count; i++)
            {
                Accessory acc = all[i];
                if (acc.asset == null || !acc.asset.can_drop)
                {
                    continue;
                }

                comp.Remove(acc);
                acc.is_equipped = false;
                acc.wearer = null;
                changed = true;

                if (tile == null)
                {
                    continue;
                }

                lock (_lock)
                {
                    if (!_drops.TryGetValue(tile, out List<DroppedAccessory> list))
                    {
                        list = new List<DroppedAccessory>();
                        _drops[tile] = list;
                    }

                    list.Add(new DroppedAccessory
                    {
                        asset_id = acc.asset.id,
                        uid = acc.uid,
                        durability = acc.durability,
                        data = new Dictionary<string, string>(acc.custom_data)
                    });
                }

                ModLog.Info("accessory dropped on death (asset=" + acc.asset.id + ", uid=" + acc.uid
                    + ", actor=" + (actor.data != null ? actor.data.id.ToString() : "?") + ")");
            }

            if (changed)
            {
                comp.InvalidateCache();
                actor.setStatsDirty();
                AccessoryPersistence.Save(actor);
            }
        }

        internal static bool HasDrops
        {
            get
            {
                lock (_lock)
                {
                    return _drops.Count > 0;
                }
            }
        }

        internal static void TryPickup(Actor actor)
        {
            if (actor == null || !HasDrops)
            {
                return;
            }

            WorldTile tile = actor.current_tile;
            if (tile == null || !actor.isAlive())
            {
                return;
            }

            List<DroppedAccessory> list;
            lock (_lock)
            {
                if (!_drops.TryGetValue(tile, out list) || list.Count == 0)
                {
                    return;
                }

                list = new List<DroppedAccessory>(list);
            }


            for (int i = 0; i < list.Count; i++)
            {
                DroppedAccessory drop = list[i];
                AccessoryAsset asset = AccessoryAssetLibrary.instance.get(drop.asset_id);
                if (asset == null || AccessoryTypeAssetLibrary.instance.get(asset.type) == null)
                {
                    continue;
                }

                if (!actor.isAlive())
                {
                    break;
                }

                if (AccessoryDispatch.CanWearSafe(actor, asset) == false)
                {
                    continue;
                }

                AccessoryComponent comp = AccessoryRuntime.GetComponent(actor, true);
                int slot = comp.FindFreeSlot(asset.type);
                if (slot < 0)
                {
                    continue;
                }

                AccessoryRuntime.EnsureUidCounter(drop.uid + 1);
                Accessory acc = new Accessory(asset, drop.uid, actor, slot);
                acc.RestoreDurability(drop.durability);
                if (drop.data != null)
                {
                    foreach (KeyValuePair<string, string> kv in drop.data)
                    {
                        if (kv.Key != null && kv.Value != null)
                        {
                            acc.custom_data[kv.Key] = kv.Value;
                        }
                    }
                }

                comp.Place(acc);
                actor.setStatsDirty();
                AccessoryDispatch.DispatchOnEquip(acc, actor);
                AccessoryAPI.RaiseEquipped(acc);
                AccessoryPersistence.Save(actor);
                ModLog.Info("accessory pickup (asset=" + asset.id + ", uid=" + acc.uid
                    + ", actor=" + (actor.data != null ? actor.data.id.ToString() : "?") + ")");

                lock (_lock)
                {
                    if (_drops.TryGetValue(tile, out List<DroppedAccessory> current))
                    {
                        current.Remove(drop);
                        if (current.Count == 0)
                        {
                            _drops.Remove(tile);
                        }
                    }
                }
            }

        }

        internal static void ClearAllDrops()
        {
            lock (_lock)
            {
                _drops.Clear();
            }
        }
    }
}
