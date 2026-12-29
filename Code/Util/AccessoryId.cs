namespace WorldboxAccessories
{
    internal static class AccessoryId
    {
        /// <summary>id 非空、无空白字符；大小写敏感的比较由字符串本身完成。</summary>
        public static bool IsValid(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            for (int i = 0; i < id.Length; i++)
            {
                if (char.IsWhiteSpace(id[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
