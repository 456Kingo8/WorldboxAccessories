using UnityEngine;

namespace WorldboxAccessories
{
    /// <summary>
    /// 统一日志输出，所有消息带 [WorldboxAccessories] 前缀。
    /// </summary>
    internal static class ModLog
    {
        public const string Prefix = "[WorldboxAccessories]";

        public static void Info(string message)
        {
            Debug.Log(Prefix + " " + message);
        }

        public static void Warning(string message)
        {
            Debug.LogWarning(Prefix + " " + message);
        }

        public static void Error(string message)
        {
            Debug.LogError(Prefix + " " + message);
        }
    }
}
