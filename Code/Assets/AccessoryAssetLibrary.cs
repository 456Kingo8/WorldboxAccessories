using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品定义注册表，结构与原版 ActorTraitLibrary 一致（AssetLibrary&lt;T&gt;）。
    /// </summary>
    public class AccessoryAssetLibrary : AssetLibrary<AccessoryAsset>
    {
        public static AccessoryAssetLibrary instance { get; private set; }

        static AccessoryAssetLibrary()
        {
            instance = new AccessoryAssetLibrary();
        }

        public AccessoryAssetLibrary()
        {
            id = "accessories";
        }

        public override AccessoryAsset add(AccessoryAsset pAsset)
        {
            if (pAsset == null)
            {
                ModLog.Error("AccessoryAssetLibrary.add: asset is null");
                return null;
            }

            if (!AccessoryId.IsValid(pAsset.id))
            {
                ModLog.Error("AccessoryAssetLibrary.add: invalid accessory id");
                return null;
            }

            if (dict.TryGetValue(pAsset.id, out AccessoryAsset existing))
            {
                ModLog.Error("AccessoryAssetLibrary.add: duplicate accessory id '" + pAsset.id + "'");
                return existing;
            }

            if (string.IsNullOrEmpty(pAsset.type) || !AccessoryTypeAssetLibrary.instance.contains(pAsset.type))
            {
                ModLog.Error("AccessoryAssetLibrary.add: accessory '" + pAsset.id + "' references unknown type '" + pAsset.type + "'");
                return null;
            }

            if (string.IsNullOrEmpty(pAsset.group_id) || !AccessoryAssetGroupLibrary.instance.contains(pAsset.group_id))
            {
                if (!string.IsNullOrEmpty(pAsset.group_id))
                {
                    ModLog.Warning("AccessoryAssetLibrary.add: accessory '" + pAsset.id + "' references unknown group '" + pAsset.group_id + "', fallback to default group");
                }

                pAsset.group_id = AccessoryAssetGroupLibrary.DEFAULT_GROUP_ID;
            }

            if (string.IsNullOrEmpty(pAsset.name))
            {
                pAsset.name = pAsset.id;
            }

            if (pAsset.description == null)
            {
                pAsset.description = "";
            }

            if (pAsset.path_icon == null)
            {
                pAsset.path_icon = "";
            }

            if (pAsset.path_on_actor == null)
            {
                pAsset.path_on_actor = "";
            }

            if (pAsset.path_background == null)
            {
                pAsset.path_background = "";
            }

            if (!NormalizeNumbers(pAsset))
            {
                return null;
            }

            if (!NormalizeRecipe(pAsset))
            {
                return null;
            }

            AccessoryAsset result = base.add(pAsset);
            _array = null;
            AccessoryPersistence.OnAssetChanged(pAsset);
            return result;
        }

        private static bool NormalizeNumbers(AccessoryAsset pAsset)
        {
            if (pAsset.gold_cost < 0)
            {
                pAsset.gold_cost = 0;
            }

            if (pAsset.durability <= 0)
            {
                pAsset.durability = -1;
            }

            if (pAsset.max_repeat_count < -1)
            {
                pAsset.max_repeat_count = -1;
            }

            if (float.IsNaN(pAsset.special_effect_interval) || pAsset.special_effect_interval < 0f)
            {
                pAsset.special_effect_interval = 0f;
            }

            float chance = pAsset.special_effect_chance;
            if (float.IsNaN(chance))
            {
                chance = 0f;
            }
            else if (chance < 0f)
            {
                chance = 0f;
            }
            else if (chance > 1f)
            {
                chance = 1f;
            }

            pAsset.special_effect_chance = chance;
            return true;
        }

        private static bool NormalizeRecipe(AccessoryAsset pAsset)
        {
            if (pAsset.recipe == null)
            {
                pAsset.recipe = new List<(string resource_id, int count)>();
                return true;
            }

            for (int i = 0; i < pAsset.recipe.Count; i++)
            {
                (string resource_id, int count) entry = pAsset.recipe[i];
                if (string.IsNullOrWhiteSpace(entry.resource_id) || entry.count <= 0)
                {
                    ModLog.Error("AccessoryAssetLibrary.add: accessory '" + pAsset.id + "' has invalid recipe entry at index " + i);
                    return false;
                }
            }

            return true;
        }

        public new AccessoryAsset get(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            if (dict.TryGetValue(id, out AccessoryAsset asset))
            {
                return asset;
            }

            return null;
        }

        public bool tryGet(string id, out AccessoryAsset asset)
        {
            asset = null;
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            return dict.TryGetValue(id, out asset);
        }

        public override bool has(string pID)
        {
            return contains(pID);
        }

        public bool contains(string id)
        {
            return !string.IsNullOrEmpty(id) && dict.ContainsKey(id);
        }

        public IReadOnlyList<AccessoryAsset> getAll()
        {
            return new ReadOnlyCollection<AccessoryAsset>(list);
        }

        public new AccessoryAsset clone(string newId, string fromId)
        {
            if (!AccessoryId.IsValid(newId))
            {
                ModLog.Error("AccessoryAssetLibrary.clone: invalid new id");
                return null;
            }

            AccessoryAsset source = get(fromId);
            if (source == null)
            {
                ModLog.Error("AccessoryAssetLibrary.clone: source accessory '" + fromId + "' not found");
                return null;
            }

            if (dict.TryGetValue(newId, out AccessoryAsset existing))
            {
                ModLog.Error("AccessoryAssetLibrary.clone: duplicate accessory id '" + newId + "'");
                return existing;
            }

            return add(source.CloneWithId(newId));
        }

        public bool remove(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            if (!dict.TryGetValue(id, out AccessoryAsset asset))
            {
                return false;
            }

            dict.Remove(id);
            list.Remove(asset);
            _array = null;
            AccessoryPersistence.OnAssetChanged(asset);
            return true;
        }
    }
}
