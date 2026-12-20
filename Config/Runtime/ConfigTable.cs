using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GGFramework.GGData.Config
{
    /// <summary>One complete version, with stable row order and case-sensitive keys.
    /// Treat rows as immutable. The index and the ordered list share the same row objects.</summary>
    public sealed class ConfigSnapshot<T> where T : class
    {
        readonly Dictionary<string, T> index;
        public string Version { get; }
        public IReadOnlyList<T> Items { get; }

        internal ConfigSnapshot(string version, List<T> items, Dictionary<string, T> index)
        {
            Version = version;
            Items = items.AsReadOnly();
            this.index = index;
        }

        public bool TryGet(string id, out T item)
        {
            item = null;
            return id != null && index.TryGetValue(id, out item);
        }

        public T Get(string id) => index[id];
    }

    /// <summary>Build and validate an entire candidate before publishing it.
    /// Validators should be side-effect free. Nested and overlapping updates are rejected.</summary>
    public sealed class ConfigTable<T> where T : class
    {
        readonly Func<T, string> key;
        readonly Func<T, string> validate;
        readonly Func<T, IEnumerable<string>> references;
        ConfigSnapshot<T> current;
        int updating;

        public ConfigSnapshot<T> Current => Volatile.Read(ref current);

        /// <param name="key">Select a nonblank ID without leading or trailing whitespace.</param>
        /// <param name="validate">Return null or empty for a valid row, otherwise an error message.</param>
        /// <param name="references">IDs that must exist in this same candidate, including forward references.</param>
        public ConfigTable(Func<T, string> key, Func<T, string> validate = null,
            Func<T, IEnumerable<string>> references = null)
        {
            this.key = key ?? throw new ArgumentNullException(nameof(key));
            this.validate = validate;
            this.references = references;
        }

        public bool TryReplace(string json, out string error)
        {
            if (Interlocked.CompareExchange(ref updating, 1, 0) != 0)
            {
                error = "An update is already in progress.";
                return false;
            }
            try
            {
                var candidate = Parse(json);
                Volatile.Write(ref current, candidate);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally { Volatile.Write(ref updating, 0); }
        }

        ConfigSnapshot<T> Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("Empty JSON.");
            using var input = new StringReader(json);
            using var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None, MaxDepth = 64 };
            var doc = JObject.Load(reader, new JsonLoadSettings
            {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
            });
            if (reader.Read()) throw new InvalidDataException("Unexpected content after table.");
            if (doc["version"]?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)doc["version"]))
                throw new InvalidDataException("Required string: version.");
            if (!(doc["items"] is JArray rows) || rows.Count == 0)
                throw new InvalidDataException("Expected a non-empty items array.");

            var serializer = JsonSerializer.Create(new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
                MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                TypeNameHandling = TypeNameHandling.None
            });
            var items = new List<T>(rows.Count);
            var index = new Dictionary<string, T>(rows.Count, StringComparer.Ordinal);
            for (int i = 0; i < rows.Count; i++)
            {
                try
                {
                    if (!(rows[i] is JObject row)) throw new InvalidDataException("Expected object.");
                    var item = row.ToObject<T>(serializer) ?? throw new InvalidDataException("Null row.");
                    string id = key(item);
                    if (string.IsNullOrWhiteSpace(id) || id.Trim() != id)
                        throw new InvalidDataException("Missing or invalid ID.");
                    if (index.ContainsKey(id)) throw new InvalidDataException($"Duplicate ID '{id}'.");
                    string problem = validate?.Invoke(item);
                    if (!string.IsNullOrEmpty(problem)) throw new InvalidDataException($"{id}: {problem}");
                    index.Add(id, item);
                    items.Add(item);
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException($"items[{i}]: {ex.Message}", ex);
                }
            }

            if (references != null)
            {
                foreach (var pair in index)
                {
                    var ids = references(pair.Value);
                    if (ids == null) continue;
                    foreach (string target in ids)
                        if (target == null || !index.ContainsKey(target))
                            throw new InvalidDataException($"ID '{pair.Key}' references missing ID '{target}'.");
                }
            }
            return new ConfigSnapshot<T>((string)doc["version"], items, index);
        }
    }
}
