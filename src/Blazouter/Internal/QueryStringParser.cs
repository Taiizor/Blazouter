namespace Blazouter.Internal
{
    /// <summary>
    /// Parses URL query strings.
    /// </summary>
    internal static class QueryStringParser
    {
        /// <summary>
        /// Parses a query string into the values of each key, in the order in which they appear.
        /// </summary>
        /// <param name="queryString">The query string without its leading question mark.</param>
        public static Dictionary<string, string[]> Parse(string queryString)
        {
            Dictionary<string, List<string>> values = [];

            foreach (string pair in queryString.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                // Only the first '=' separates: values may contain more of them (e.g. Base64)
                int separator = pair.IndexOf('=');
                string key = Decode(separator < 0 ? pair : pair[..separator]);
                string value = separator < 0 ? string.Empty : Decode(pair[(separator + 1)..]);

                if (key.Length == 0)
                {
                    continue;
                }

                if (!values.TryGetValue(key, out List<string>? list))
                {
                    list = [];
                    values[key] = list;
                }

                list.Add(value);
            }

            return values.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
        }

        private static string Decode(string value)
        {
            return Uri.UnescapeDataString(value.Replace('+', ' '));
        }
    }
}
