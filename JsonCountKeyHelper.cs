using System.Text.Json;
using System.Text.Json.Nodes;

namespace XmlToJsonApi.Helpers
{
    public static class JsonCountKeyHelper
    {
        private const string CountMetaKey = "CountMeta";
        private static readonly JsonSerializerOptions _writeOptions = new() { WriteIndented = true };

        public static string WithCountKeysAsString(
            object data,
            Dictionary<string, string>? labelOverrides = null)
        {
            var json = JsonSerializer.Serialize(data);
            var node = JsonNode.Parse(json)!.AsObject();
            var result = RenameArrayKeys(node, labelOverrides);

            return result.ToJsonString(_writeOptions);
        }

        private static JsonObject RenameArrayKeys(
            JsonObject obj,
            Dictionary<string, string>? labelOverrides)
        {
            var result = new JsonObject();
            var countMeta = ExtractCountMeta(obj);

            foreach (var property in obj)
            {
                if (property.Key == CountMetaKey)
                    continue;

                if (property.Value is JsonArray array)
                {
                    var newKey = BuildArrayKey(property.Key, array, countMeta, labelOverrides);

                    var processedArray = new JsonArray();
                    foreach (var item in array)
                    {
                        if (item is JsonObject nestedObj)
                            processedArray.Add(RenameArrayKeys(nestedObj, labelOverrides));
                        else
                            processedArray.Add(item?.DeepClone());
                    }

                    result[newKey] = processedArray;
                }
                else if (property.Value is JsonObject nestedObject)
                {
                    result[property.Key] = RenameArrayKeys(nestedObject, labelOverrides);
                }
                else
                {
                    result[property.Key] = property.Value?.DeepClone();
                }
            }

            return result;
        }

        private static string BuildArrayKey(
            string propertyKey,
            JsonArray array,
            Dictionary<string, Dictionary<string, int>> countMeta,
            Dictionary<string, string>? labelOverrides)
        {
            if (!countMeta.TryGetValue(propertyKey, out var counts) || counts.Count == 0)
                return $"{propertyKey} ({array.Count})";

            int primaryCount = counts.TryGetValue("COUNT", out int c) ? c : array.Count;

            var additionalParts = counts
                .Where(kv => !kv.Key.Equals("COUNT", StringComparison.OrdinalIgnoreCase) && kv.Value > 0)
                .Select(kv => $"{GetLabel(kv.Key, labelOverrides)}: {kv.Value}")
                .ToList();

            return additionalParts.Count > 0
                ? $"{propertyKey} ({primaryCount}, {string.Join(", ", additionalParts)})"
                : $"{propertyKey} ({primaryCount})";
        }

        private static string GetLabel(string xmlAttrName, Dictionary<string, string>? labelOverrides)
        {
            if (labelOverrides?.TryGetValue(xmlAttrName, out var custom) == true)
                return custom;

            // ✅ Fixed: replaced word[1..] with word.Substring(1) for .NET Framework compatibility
            return string.Join(" ", xmlAttrName
                .Split('_')
                .Select(word => char.ToUpper(word[0]) + word.Substring(1).ToLower()));
        }

        private static Dictionary<string, Dictionary<string, int>> ExtractCountMeta(JsonObject obj)
        {
            var meta = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);

            if (!obj.TryGetPropertyValue(CountMetaKey, out var metaNode) || metaNode is not JsonObject metaObj)
                return meta;

            foreach (var collection in metaObj)
            {
                if (collection.Value is not JsonObject countsObj)
                    continue;

                var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in countsObj)
                {
                    if (entry.Value is JsonValue val && int.TryParse(val.ToString(), out int count))
                        counts[entry.Key] = count;
                }

                meta[collection.Key] = counts;
            }

            return meta;
        }
    }
}