using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace WorldboxAccessories
{
    /// <summary>读图时预留人物、封存和仓库编号。只暂存需要改号的扩展串，不创建运行期组件。</summary>
    internal static class AccessoryUidMigration
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            DateParseHandling = DateParseHandling.None
        };

        internal static void Prepare(SavedMap map)
        {
            if (map == null) return;

            var used = new HashSet<long>();
            var repairs = new List<Action>();
            if (map.actors_data != null)
            {
                foreach (var actor in map.actors_data) Scan(actor, false, used, repairs);
            }
            if (map.cities != null)
            {
                foreach (var city in map.cities) Scan(city, true, used, repairs);
            }

            // 必须先扫描完所有持有者，不能占用后面尚未读到的合法编号。
            foreach (var repair in repairs) repair();
        }

        private static void Scan(BaseSystemData owner, bool city, HashSet<long> used, List<Action> repairs)
        {
            if (owner == null) return;
            string key = city ? CityAccessoryStorage.DATA_KEY : AccessoryPersistence.DATA_KEY;
            owner.get(key, out string json, "");
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                var root = JsonConvert.DeserializeObject<JObject>(json, Settings);
                int version = root.Value<int?>("version") ?? 0;
                if (version > (city ? CityAccessoryStorage.CURRENT_VERSION : AccessoryPersistence.CURRENT_VERSION)) return;
                if (!city) AccessoryRuntime.EnsureUidCounter(root.Value<long?>("next_uid") ?? 1);

                var seen = city ? null : new HashSet<JToken>(JToken.EqualityComparer);
                List<JObject> conflicts = null;
                List<JObject> copies = null;
                foreach (var entry in Entries(root, city))
                {
                    if (!long.TryParse((string)entry["uid"], out long uid) || uid <= 0 ||
                        string.IsNullOrEmpty((string)entry["asset"])) continue;

                    AccessoryRuntime.ReserveUid(uid);
                    // 只有佩戴中的槽位是独占的。封存槽号只是原位置，不能据此合并两件饰品。
                    if (seen != null && ReferenceEquals(entry.Parent, root["accessories"]) && !seen.Add(entry))
                    {
                        (copies ??= new List<JObject>()).Add(entry);
                    }
                    else if (!used.Add(uid))
                    {
                        (conflicts ??= new List<JObject>()).Add(entry);
                    }
                }

                if (conflicts == null) return;
                // 只迁移原恢复逻辑能读取的数据；损坏串仍由原路径备份。
                if (city) root.ToObject<CityAccessorySaveData>();
                else root.ToObject<AccessorySaveData>();
                repairs.Add(() => Repair(owner, key, json, root, conflicts, copies));
            }
            catch (Exception e)
            {
                ModLog.Warning("跳过无法读取的饰品编号数据 (" + key + ")：" + e.Message);
            }
        }

        private static IEnumerable<JObject> Entries(JObject root, bool city)
        {
            if (root["accessories"] is JArray active)
            {
                foreach (var entry in active) if (entry is JObject item) yield return item;
            }
            if (!city && root["sealed"] is JArray sealedEntries)
            {
                foreach (var entry in sealedEntries) if (entry is JObject item) yield return item;
            }
        }

        private static void Repair(BaseSystemData owner, string key, string json, JObject root,
            List<JObject> conflicts, List<JObject> copies)
        {
            try
            {
                string backupKey = key + ".uid_backup";
                owner.get(backupKey, out string backup, "");
                if (string.IsNullOrEmpty(backup)) owner.set(backupKey, json);

                if (copies != null) foreach (var copy in copies) copy.Remove();
                foreach (var entry in conflicts) entry["uid"] = AccessoryRuntime.NextUid();
                owner.set(key, root.ToString(Formatting.None));
                ModLog.Warning("已修复饰品编号冲突 " + conflicts.Count + " 件，原始数据保留在 " + backupKey);
            }
            catch (Exception e)
            {
                ModLog.Error("饰品编号迁移失败 (" + key + ")：" + e);
            }
        }
    }
}
