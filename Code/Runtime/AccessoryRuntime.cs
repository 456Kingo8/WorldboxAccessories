using System.Runtime.CompilerServices;

namespace WorldboxAccessories
{
    /// <summary>
    /// 运行期共享状态：佩戴者组件表、实例 uid 分配、定义版本号。
    /// </summary>
    internal static class AccessoryRuntime
    {
        private static readonly ConditionalWeakTable<Actor, AccessoryComponent> _components =
            new ConditionalWeakTable<Actor, AccessoryComponent>();

        private static long _nextUid = 1;
        private static int _definitionVersion;

        /// <summary>定义（资产/种类/分组）变更版本号，用于分发缓存失效。</summary>
        internal static int DefinitionVersion
        {
            get { return _definitionVersion; }
        }

        internal static void NotifyDefinitionsChanged()
        {
            _definitionVersion++;
        }

        internal static long NextUid()
        {
            return _nextUid++;
        }

        internal static long PeekNextUid()
        {
            return _nextUid;
        }

        /// <summary>读档恢复时把 uid 计数器抬到存档值以上。</summary>
        internal static void EnsureUidCounter(long pValue)
        {
            if (pValue > _nextUid)
            {
                _nextUid = pValue;
            }
        }

        /// <summary>获取佩戴者组件；首次访问时自动尝试从存档恢复。</summary>
        internal static AccessoryComponent GetComponent(Actor actor, bool pCreate = false)
        {
            if (actor == null)
            {
                return null;
            }

            AccessoryPersistence.EnsureRestored(actor);
            return GetComponentRaw(actor, pCreate);
        }

        internal static AccessoryComponent GetComponentRaw(Actor actor, bool pCreate)
        {
            if (actor == null)
            {
                return null;
            }

            if (_components.TryGetValue(actor, out AccessoryComponent component))
            {
                return component;
            }

            if (!pCreate)
            {
                return null;
            }

            component = new AccessoryComponent(actor);
            _components.Add(actor, component);
            AccessoryPersistence.MarkInitialized(actor);
            return component;
        }

        internal static void RemoveComponent(Actor actor)
        {
            if (actor == null)
            {
                return;
            }

            try
            {
                _components.Remove(actor);
                AccessoryPersistence.Forget(actor);
            }
            catch
            {
                // 已被回收时忽略
            }
        }
    }
}
