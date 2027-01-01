using System;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品种类的运行期只读视图。只能由注册表获得，相等性按 id 判断。
    /// </summary>
    public sealed class AccessoryType : IEquatable<AccessoryType>
    {
        private readonly string _id;

        private AccessoryType(string id)
        {
            _id = id;
        }

        public string id
        {
            get { return _id; }
        }

        /// <summary>对应的注册资产，按 id 实时解析；种类被移除后为 null。</summary>
        public AccessoryTypeAsset asset
        {
            get { return AccessoryTypeAssetLibrary.instance.get(_id); }
        }

        public string slot_stat_id => asset?.slot_stat_id;

        /// <summary>该种类默认提供的槽位数，实时反映注册表当前值。</summary>
        public int default_slots
        {
            get
            {
                AccessoryTypeAsset typeAsset = asset;
                return typeAsset != null ? typeAsset.default_slots : 0;
            }
        }

        /// <summary>按 id 获取种类视图；不存在返回 null。</summary>
        public static AccessoryType of(string id)
        {
            if (!AccessoryTypeAssetLibrary.instance.contains(id))
            {
                return null;
            }

            return new AccessoryType(id);
        }

        public bool Equals(AccessoryType other)
        {
            return other != null && _id == other._id;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as AccessoryType);
        }

        public override int GetHashCode()
        {
            return _id.GetHashCode();
        }

        public override string ToString()
        {
            return _id;
        }

        public static bool operator ==(AccessoryType a, AccessoryType b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a == null || b == null)
            {
                return false;
            }

            return a.Equals(b);
        }

        public static bool operator !=(AccessoryType a, AccessoryType b)
        {
            return !(a == b);
        }
    }
}
