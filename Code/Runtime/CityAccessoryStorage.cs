using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace WorldboxAccessories
{
    internal sealed class CityAccessorySaveEntry
    {
        [JsonProperty("uid")] public long uid;
        [JsonProperty("asset")] public string asset;
        [JsonProperty("durability")] public int durability = -1;
        [JsonProperty("data")] public Dictionary<string, string> data = new Dictionary<string, string>();
    }

    internal sealed class CityAccessorySaveData
    {
        [JsonProperty("version")] public int version = 1;
        [JsonProperty("accessories")] public List<CityAccessorySaveEntry> accessories = new List<CityAccessorySaveEntry>();
    }

    internal sealed class CityAccessoryState
    {
        internal bool restored;
        internal bool locked;
        internal readonly List<StoredAccessory> accessories = new List<StoredAccessory>();
    }

    /// <summary>
    /// 城市饰品仓库：按原版城市装备库的“每种类栏位”思路，为每个饰品种类提供仓库栏位（容量与城市
    /// status.maximum_items 一致），数据随 City.data 模组扩展数据（custom_data_string）以 JSON 保存。
    /// 在城市分配 Item（City.giveItem）时插入饰品分配：尝试把仓库内可佩戴的饰品按正常佩戴流程
    /// 交给该生物（保留 uid / 耐久 / custom_data）。
    /// </summary>
    internal static class CityAccessoryStorage
    {
        internal const string DATA_KEY = "worldboxaccessories.city_accessories";
        internal const string BROKEN_KEY = DATA_KEY + ".broken";
        internal const int CURRENT_VERSION = 1;

        private static ConditionalWeakTable<City, CityAccessoryState> _states =
            new ConditionalWeakTable<City, CityAccessoryState>();

        internal static void OnWorldCleared()
        {
            _states = new ConditionalWeakTable<City, CityAccessoryState>();
        }

        private static CityAccessoryState GetState(City city)
        {
            if (!_states.TryGetValue(city, out CityAccessoryState state))
            {
                state = new CityAccessoryState();
                _states.Add(city, state);
            }

            return state;
        }

        private static void EnsureLoaded(City city)
        {
            if (city == null || city.data == null)
            {
                return;
            }

            CityAccessoryState state = GetState(city);
            if (state.restored || state.locked)
            {
                return;
            }

            try
            {
                city.data.get(DATA_KEY, out string json, "");
                state.restored = true;
                if (string.IsNullOrEmpty(json))
                {
                    return;
                }

                int version;
                try
                {
                    JObject root = JObject.Parse(json);
                    version = root.Value<int?>("version") ?? 0;
                }
                catch (Exception e)
                {
                    ModLog.Warning("corrupted city accessory data on city " + city.data.id + ": " + e.Message);
                    city.data.set(BROKEN_KEY, json);
                    return;
                }

                if (version > CURRENT_VERSION)
                {
                    state.locked = true;
                    ModLog.Warning("unsupported city accessory data version " + version + " on city "
                        + city.data.id + ", data preserved");
                    return;
                }

                CityAccessorySaveData data;
                try
                {
                    data = JsonConvert.DeserializeObject<CityAccessorySaveData>(json);
                }
                catch (Exception e)
                {
                    ModLog.Warning("invalid city accessory data on city " + city.data.id + ": " + e.Message);
                    city.data.set(BROKEN_KEY, json);
                    return;
                }

                if (data == null || data.accessories == null)
                {
                    return;
                }

                for (int i = 0; i < data.accessories.Count; i++)
                {
                    CityAccessorySaveEntry entry = data.accessories[i];
                    if (entry == null || entry.uid <= 0 || string.IsNullOrEmpty(entry.asset))
                    {
                        ModLog.Warning("skip invalid city accessory entry on city " + city.data.id);
                        continue;
                    }

                    AccessoryRuntime.ReserveUid(entry.uid);
                    state.accessories.Add(new StoredAccessory
                    {
                        uid = entry.uid,
                        asset_id = entry.asset,
                        durability = entry.durability,
                        data = entry.data != null
                            ? new Dictionary<string, string>(entry.data)
                            : new Dictionary<string, string>()
                    });
                }
            }
            catch (Exception e)
            {
                ModLog.Error("failed to restore city accessories for city "
                    + (city.data != null ? city.data.id : 0L) + ": " + e);
            }
        }

        private static void Save(City city)
        {
            if (city == null || city.data == null)
            {
                return;
            }

            EnsureLoaded(city);
            CityAccessoryState state = GetState(city);
            if (state.locked)
            {
                // 高版本数据原样保留，不覆盖
                return;
            }

            CityAccessorySaveData data = new CityAccessorySaveData();
            for (int i = 0; i < state.accessories.Count; i++)
            {
                StoredAccessory item = state.accessories[i];
                data.accessories.Add(new CityAccessorySaveEntry
                {
                    uid = item.uid,
                    asset = item.asset_id,
                    durability = item.durability,
                    data = item.data != null
                        ? new Dictionary<string, string>(item.data)
                        : new Dictionary<string, string>()
                });
            }

            try
            {
                city.data.set(DATA_KEY, JsonConvert.SerializeObject(data, Formatting.None));
            }
            catch (Exception e)
            {
                ModLog.Error("failed to save city accessories for city " + city.data.id + ": " + e);
            }
        }

        /// <summary>每种饰品种类的仓库栏位数量（与城市 maximum_items 一致，至少 1）。</summary>
        internal static int GetCapacity(City city)
        {
            int maximum = city != null && city.status != null ? city.status.maximum_items : 0;
            return maximum > 0 ? maximum : 1;
        }

        private static int CountByType(CityAccessoryState state, string typeId)
        {
            int count = 0;
            for (int i = 0; i < state.accessories.Count; i++)
            {
                AccessoryAsset asset = AccessoryAssetLibrary.instance.get(state.accessories[i].asset_id);
                if (asset != null && asset.type == typeId)
                {
                    count++;
                }
            }

            return count;
        }

        internal static int Count(City city)
        {
            if (city == null)
            {
                return 0;
            }

            EnsureLoaded(city);
            return GetState(city).accessories.Count;
        }

        /// <summary>返回城市仓库中饰品数据的副本（供城市 UI 展示）。</summary>
        internal static List<StoredAccessory> GetAccessories(City city)
        {
            List<StoredAccessory> result = new List<StoredAccessory>();
            if (city == null)
            {
                return result;
            }

            EnsureLoaded(city);
            CityAccessoryState state = GetState(city);
            if (!state.locked)
            {
                result.AddRange(state.accessories);
            }

            return result;
        }

        /// <summary>按 UI 凹槽拖拽后的顺序写回指定种类的仓库饰品顺序并保存。</summary>
        internal static void ApplyOrder(City city, string typeId, List<long> orderedUids)
        {
            if (city == null || string.IsNullOrEmpty(typeId) || orderedUids == null || orderedUids.Count <= 1)
            {
                return;
            }

            EnsureLoaded(city);
            CityAccessoryState state = GetState(city);
            if (state.locked)
            {
                return;
            }

            List<int> positions = new List<int>();
            List<StoredAccessory> inType = new List<StoredAccessory>();
            for (int i = 0; i < state.accessories.Count; i++)
            {
                StoredAccessory item = state.accessories[i];
                AccessoryAsset asset = AccessoryAssetLibrary.instance.get(item.asset_id);
                if (asset != null && asset.type == typeId)
                {
                    positions.Add(i);
                    inType.Add(item);
                }
            }

            if (inType.Count <= 1)
            {
                return;
            }

            Dictionary<long, StoredAccessory> byUid = new Dictionary<long, StoredAccessory>();
            for (int i = 0; i < inType.Count; i++)
            {
                byUid[inType[i].uid] = inType[i];
            }

            List<StoredAccessory> reordered = new List<StoredAccessory>();
            HashSet<long> used = new HashSet<long>();
            for (int i = 0; i < orderedUids.Count; i++)
            {
                long uid = orderedUids[i];
                if (!used.Contains(uid) && byUid.TryGetValue(uid, out StoredAccessory item))
                {
                    reordered.Add(item);
                    used.Add(uid);
                }
            }

            for (int i = 0; i < inType.Count; i++)
            {
                if (!used.Contains(inType[i].uid))
                {
                    reordered.Add(inType[i]);
                }
            }

            bool changed = false;
            for (int i = 0; i < reordered.Count; i++)
            {
                if (!ReferenceEquals(reordered[i], inType[i]))
                {
                    changed = true;
                    break;
                }
            }

            if (!changed)
            {
                return;
            }

            for (int i = 0; i < positions.Count; i++)
            {
                state.accessories[positions[i]] = reordered[i];
            }

            Save(city);
        }

        /// <summary>尝试把饰品存入城市仓库对应种类的栏位中；栏位已满或定义缺失时返回 false。</summary>
        internal static bool TryStore(City city, StoredAccessory item)
        {
            if (city == null || item == null || string.IsNullOrEmpty(item.asset_id))
            {
                return false;
            }

            AccessoryAsset asset = AccessoryAssetLibrary.instance.get(item.asset_id);
            if (asset == null || AccessoryTypeAssetLibrary.instance.get(asset.type) == null)
            {
                return false;
            }

            EnsureLoaded(city);
            CityAccessoryState state = GetState(city);
            if (state.locked)
            {
                return false;
            }

            int capacity = GetCapacity(city);
            int used = CountByType(state, asset.type);
            if (used >= capacity)
            {
                return false;
            }

            AccessoryRuntime.ReserveUid(item.uid);
            for (int i = 0; i < state.accessories.Count; i++)
            {
                if (state.accessories[i].uid != item.uid) continue;
                long previous = item.uid;
                item.uid = AccessoryRuntime.NextUid();
                ModLog.Warning("饰品入库时编号冲突，已改号：" + previous + " -> " + item.uid);
                break;
            }

            state.accessories.Add(item);
            Save(city);
            ModLog.Info("accessory stored in city warehouse (city=" + (city.data != null ? city.data.id.ToString() : "?")
                + ", type=" + asset.type + ", asset=" + item.asset_id + ", uid=" + item.uid
                + ", slots=" + (used + 1) + "/" + capacity + ")");
            CityAccessoryWindowUi.RefreshForCity(city);
            return true;
        }

        /// <summary>
        /// 城市分配物品（City.giveItem）时尝试分配一件可佩戴的仓库饰品给该生物，成功返回 true。
        /// </summary>
        internal static bool TryGiveOne(City city, Actor actor)
        {
            if (city == null || actor == null || !actor.isAlive())
            {
                return false;
            }

            if (!actor.understandsHowToUseItems())
            {
                return false;
            }

            EnsureLoaded(city);
            CityAccessoryState state = GetState(city);
            if (state.locked || state.accessories.Count == 0 || !AccessoryPersistence.CanReceive(actor))
            {
                return false;
            }

            for (int i = 0; i < state.accessories.Count; i++)
            {
                int before = state.accessories.Count;
                StoredAccessory item = state.accessories[i];
                if (AccessoryDropService.TryEquipStored(actor, item, "city"))
                {
                    // 回调中其他库存可能已被领取或重排，旧下标不再可靠。
                    state.accessories.Remove(item);
                    Save(city);
                    ModLog.Info("city distributed accessory (city=" + (city.data != null ? city.data.id.ToString() : "?")
                        + ", asset=" + item.asset_id + ", uid=" + item.uid
                        + ", actor=" + (actor.data != null ? actor.data.id.ToString() : "?") + ")");
                    CityAccessoryWindowUi.RefreshForCity(city);
                    return true;
                }

                // 本件在尝试期间不会被嵌套领取，但前面的件可能已出库。仅在库存缩小时重新定位。
                if (state.accessories.Count < before) i = state.accessories.IndexOf(item);
            }

            return false;
        }
    }
}
