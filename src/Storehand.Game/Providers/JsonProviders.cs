using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Storehand.Core.Fields;
using Storehand.Game;

namespace Storehand.Providers
{
    internal sealed class ItemGroup : Provider<GameItem>
    {
        public override string Kind => FieldKind.Item;
        public override string ProviderId { get; }
        public override IReadOnlyList<FieldDefinition> Fields { get; }
        protected override Func<GameItem, FieldContext, bool> SupportsReceiver { get; }

        public ItemGroup(string id, string[] tags, params FieldDefinition[] fields)
        {
            ProviderId = id;
            Fields = Array.AsReadOnly(fields);
            SupportsReceiver = (item, _) =>
            {
                var state = item.modifiedState ?? item.state;
                if (state?.dict == null) return false;
                if (tags == null) return true;
                foreach (var tag in tags)
                    if (ItemQuery.Enabled(item, tag)) return true;
                return false;
            };
        }
    }

    internal static class JsonProviders
    {
        private static readonly JsonLoadSettings Settings = new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
        };

        internal static void Load(FieldRegistry registry, Func<string, string> read)
        {
            string location = "index";
            try
            {
                var names = Strings(JArray.Parse(read(location), Settings));
                if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
                    throw new ArgumentException("Duplicate provider file");
                foreach (var name in names)
                {
                    location = Id(name);
                    if (name.Equals("index", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(name);
                    var groups = JArray.Parse(read(name), Settings);
                    if (groups.Count == 0) throw new ArgumentException("Empty file");
                    for (int i = 0; i < groups.Count; i++)
                    {
                        location = name + "[" + i + "]";
                        var group = ObjectOf(groups[i], "id supports fields");
                        var id = Id(Text(group["id"]));
                        if (new[] { "tag", "feature", "type", "event" }.Contains(id))
                            throw new ArgumentException(id);
                        var tags = group["supports"] == null ? null : Strings(group["supports"]);
                        var fields = ObjectOf(group["fields"]).Properties().Select(Field).ToArray();
                        registry.Register(new ItemGroup(id, tags, fields));
                    }
                }
            }
            catch (Exception ex) { throw new ArgumentException("providers/" + location + ": " + ex.Message, ex); }
        }

        private static string Id(string s) => Regex.IsMatch(s, @"^[A-Za-z_][A-Za-z0-9_]*\z")
            ? s : throw new ArgumentException("Invalid identifier " + s);

        private static JObject ObjectOf(JToken token, string allowed = null)
        {
            if (!(token is JObject obj) || obj.Count == 0) throw new ArgumentException("Expected nonempty object");
            if (allowed != null)
                foreach (var p in obj.Properties())
                    if (!allowed.Split(' ').Contains(p.Name)) throw new ArgumentException("Unexpected " + p.Path);
            return obj;
        }

        private static string Text(JToken token)
        {
            if (token?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token))
                throw new ArgumentException("Expected nonempty string " + token?.Path);
            return (string)token;
        }

        private static string Tag(JToken token)
        {
            var key = Text(token);
            if (key.IndexOfAny(new[] { '*', '?', '[', ']' }) >= 0) throw new ArgumentException(key);
            return key;
        }

        private static string[] Strings(JToken token)
        {
            if (!(token is JArray array) || array.Count == 0) throw new ArgumentException("Expected nonempty array");
            var result = array.Select(Tag).ToArray();
            if (result.Distinct().Count() != result.Length) throw new ArgumentException("Duplicate entry");
            return result;
        }

        private static FieldDefinition Field(JProperty prop)
        {
            try
            {
                var key = Id(prop.Name);
                var obj = ObjectOf(prop.Value);
                string kind = Text(obj["kind"]);
                ObjectOf(obj, "kind sortable translate labelTable labelKey valueCatalog " +
                    (kind == "percent" ? "amount total" : kind == "set" ? "source tags" : "tag"));
                string Optional(string name) => obj[name] == null ? null : Text(obj[name]);
                bool? Flag(string name)
                {
                    var token = obj[name];
                    if (token == null || (name == "sortable" && token.Type == JTokenType.Null)) return null;
                    if (token.Type != JTokenType.Boolean) throw new ArgumentException(name);
                    return (bool)token;
                }
                Func<GameItem, FieldValue?> read;
                switch (kind)
                {
                    case "set": read = Set(obj); break;
                    case "percent":
                        var amount = Numeric(obj["amount"]);
                        var total = Numeric(obj["total"]);
                        read = item => amount(item) is FieldValue a && total(item) is FieldValue t
                            ? PercentProvider.Create(a.NumberValue, t.NumberValue) : (FieldValue?)null;
                        break;
                    default: read = Scalar(kind, Tag(obj["tag"])); break;
                }
                var result = kind == "enabled" ? FieldKind.Bool : kind == "double" ? FieldKind.Float : kind;
                return new FieldDefinition(key, result, Flag("sortable"), Optional("valueCatalog"),
                    Flag("translate") ?? true, Optional("labelTable"), Optional("labelKey"),
                    (v, _) => read((GameItem)v.Receiver));
            }
            catch (Exception ex) { throw new ArgumentException(prop.Path + ": " + ex.Message, ex); }
        }

        private static Func<GameItem, FieldValue?> Numeric(JToken token)
        {
            var obj = ObjectOf(token, "kind tag");
            var kind = Text(obj["kind"]);
            if (!new[] { "int", "long", "float", "double" }.Contains(kind)) throw new ArgumentException(kind);
            return Scalar(kind, Tag(obj["tag"]));
        }

        private static Func<GameItem, FieldValue?> Scalar(string kind, string key)
        {
            if (kind == "enabled") return item => FieldValue.Bool(ItemQuery.Enabled(item, key));
            Func<TagState, FieldValue?> slot;
            switch (kind)
            {
                case "int": slot = t => FieldValue.Int(t.valueInt); break;
                case "long": slot = t => FieldValue.Long(t.valueLong); break;
                case "float": slot = t => Real(t.valueFloat); break;
                case "double": slot = t => Real(t.valueDouble); break;
                case "bool": slot = t => FieldValue.Bool(t.valueBool); break;
                case "string": slot = t => FieldValue.String(t.valueString ?? ""); break;
                default: throw new ArgumentException("Unknown kind " + kind);
            }
            return item =>
            {
                var tag = ItemQuery.Lookup(item, key);
                return tag?.valueEnabled == true ? slot(tag) : null;
            };
        }

        private static FieldValue? Real(double value) => double.IsInfinity(value) || double.IsNaN(value)
            ? (FieldValue?)null : FieldValue.Float(value);

        private static Func<GameItem, FieldValue?> Set(JObject obj)
        {
            var source = Text(obj["source"]);
            string[] tags, ids = null;
            if (source == "values") tags = Strings(obj["tags"]);
            else if (source == "enabled")
            {
                var pairs = ObjectOf(obj["tags"]).Properties().ToArray();
                ids = pairs.Select(p => Id(p.Name)).ToArray();
                tags = pairs.Select(p => Tag(p.Value)).ToArray();
                if (tags.Distinct().Count() != tags.Length) throw new ArgumentException("Duplicate enabled tag");
            }
            else throw new ArgumentException(source);
            return item =>
            {
                var values = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < tags.Length; i++)
                {
                    var tag = ItemQuery.Lookup(item, tags[i]);
                    if (tag?.valueEnabled != true) continue;
                    var value = ids == null ? tag.valueString : ids[i];
                    if (!string.IsNullOrWhiteSpace(value)) values.Add(value);
                }
                return SetProvider.Create(values);
            };
        }
    }
}
