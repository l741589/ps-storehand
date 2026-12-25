using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Storehand.Core.Fields;
using Storehand.Game;

namespace Storehand.Providers
{
    internal static class JsonProviderFactory
    {
        private sealed class JsonItemProvider : ItemGroupProvider
        {
            public override string ProviderId { get; }
            private readonly string catalog;
            public override string FieldCatalog => catalog ?? base.FieldCatalog;
            protected override string[] SupportedTags { get; }
            public override IReadOnlyList<FieldDefinition> Fields { get; }

            public JsonItemProvider(string id, string[] tags, FieldDefinition[] fields, string fieldCatalog)
            {
                catalog = fieldCatalog;
                ProviderId = id;
                SupportedTags = tags;
                Fields = DefineFields(fields);
            }
        }

        private static readonly JsonLoadSettings Settings = new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
        };

        internal static void Load(FieldRegistry registry, Func<string, string> read)
        {
            string location = "index";
            try
            {
                var index = ObjectOf(JObject.Parse(read(location), Settings), "types providers");
                IEnumerable<JToken> Definitions(string directory)
                {
                    location = "index." + directory;
                    var names = Strings(index[directory]);
                    if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
                        throw new ArgumentException("Duplicate file in " + directory);
                    foreach (var name in names)
                    {
                        location = "index." + directory;
                        var path = directory + "/" + Id(name);
                        location = path;
                        var entries = JArray.Parse(read(path), Settings);
                        if (entries.Count == 0) throw new ArgumentException("Empty file");
                        for (int i = 0; i < entries.Count; i++)
                        {
                            location = path + "[" + i + "]";
                            yield return entries[i];
                        }
                    }
                }

                var types = new Dictionary<string, JObject>();
                if (index["types"] != null)
                    foreach (var entry in Definitions("types")) RegisterType(registry, types, entry);
                foreach (var entry in Definitions("providers"))
                {
                    var group = ObjectOf(entry, "id supports fields fieldCatalog");
                    var id = Id(Text(group["id"]));
                    if (new[] { "tag", "feature", "type", "event" }.Contains(id))
                        throw new ArgumentException(id);
                    var tags = group["supports"] == null ? null : Strings(group["supports"]);
                    var fields = ObjectOf(group["fields"]).Properties().Select(p => Field(p, types)).ToArray();
                    registry.Register(new JsonItemProvider(id, tags, fields,
                        group["fieldCatalog"] == null ? null : Text(group["fieldCatalog"])));
                }
            }
            catch (Exception ex) { throw new ArgumentException("config/" + location + ": " + ex.Message, ex); }
        }

        private static void RegisterType(FieldRegistry registry, Dictionary<string, JObject> types, JToken entry)
        {
            var spec = ObjectOf(entry, "id default members keyCatalog");
            string id = Id(Text(spec["id"]));
            if (id == "enabled" || id == "double") throw new ArgumentException(id);
            var members = ObjectOf(spec["members"]);
            var values = new Dictionary<string, string>();
            var scalars = new Dictionary<string, Provider>();
            foreach (var member in members.Properties())
            {
                var slot = ObjectOf(member.Value, "kind tag valueCatalog args");
                var kind = Text(slot["kind"]);
                if (slot["valueCatalog"] != null)
                {
                    if (ResultKind(kind) != FieldKind.String && ResultKind(kind) != FieldKind.Int)
                        throw new ArgumentException("Invalid member catalog type " + kind);
                    values.Add(member.Name, Text(slot["valueCatalog"]));
                }
                if (kind == "gene_number")
                {
                    if (slot["tag"] == null) throw new ArgumentException("Missing gene_number tag");
                    Expand(Tag(slot["tag"]), _ => "_");
                    ValidateGeneNumberArgs(slot["args"], _ => "_");
                }
                else
                {
                    if (slot["args"] != null) throw new ArgumentException("Unexpected args");
                    Scalar(kind, "_"); // Validate even unused definitions.
                    if (slot["tag"] != null) Expand(Tag(slot["tag"]), _ => "_");
                }
                scalars.Add(Id(member.Name), registry.Kind(ResultKind(kind)));
            }
            var provider = CompositeProvider.Create(id, scalars,
                spec["default"] == null ? null : Text(spec["default"]),
                spec["keyCatalog"] == null ? null : Text(spec["keyCatalog"]), values);
            registry.RegisterKind(provider);
            if (spec["keyCatalog"] == null) registry.RegisterCatalog(provider.KeyCatalog, provider.Members);
            types.Add(id, members);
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

        private static FieldDefinition Field(JProperty prop, Dictionary<string, JObject> types)
        {
            try
            {
                var key = Id(prop.Name);
                var obj = ObjectOf(prop.Value);
                string kind = Text(obj["kind"]);
                bool composite = types.TryGetValue(kind, out var members);
                ObjectOf(obj, composite ? "kind sortable valueCatalog args tags" :
                    kind == "percent" ? "kind sortable valueCatalog amount total" :
                    kind == "set" ? "kind sortable valueCatalog source tags" :
                    kind == "gene_number" ? "kind sortable tag args" :
                    "kind sortable valueCatalog tag");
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
                    case "gene_number":
                        var gene = GeneArgument(obj["args"], null);
                        read = GeneNumberReader.Create(Tag(obj["tag"]), gene);
                        break;
                    case "percent":
                        var amount = Numeric(obj["amount"]);
                        var total = Numeric(obj["total"]);
                        read = item => amount(item) is FieldValue a && total(item) is FieldValue t
                            ? PercentProvider.Create(a.NumberValue, t.NumberValue) : (FieldValue?)null;
                        break;
                    default:
                        read = composite ? Composite(kind, members, obj) : Scalar(kind, Tag(obj["tag"]));
                        break;
                }
                var result = ResultKind(kind);
                return new FieldDefinition(key, result, Flag("sortable"), Optional("valueCatalog"),
                    read: (v, _) => read((GameItem)v.Receiver));
            }
            catch (Exception ex) { throw new ArgumentException(prop.Path + ": " + ex.Message, ex); }
        }

        private static string ResultKind(string kind) =>
            kind == "enabled" ? FieldKind.Bool : kind == "double" ? FieldKind.Float : kind;

        private static string Expand(string template, Func<string, string> resolve)
        {
            var result = Regex.Replace(template, @"\{([A-Za-z_][A-Za-z0-9_]*)\}", m => resolve(m.Groups[1].Value));
            if (result.Contains("{") || result.Contains("}")) throw new ArgumentException("Invalid template " + template);
            return Tag(new JValue(result));
        }

        private static void ValidateGeneNumberArgs(JToken token, Func<string, string> resolve)
        {
            GeneArgument(token, resolve);
        }

        private static string GeneArgument(JToken token, Func<string, string> resolve)
        {
            var args = ObjectOf(token, "gene");
            string template = Tag(args["gene"]);
            if (resolve == null)
            {
                if (template.Contains("{") || template.Contains("}"))
                    throw new ArgumentException("Unexpected placeholder " + template);
                return template;
            }
            return Expand(template, resolve);
        }

        private static Func<GameItem, FieldValue?> Composite(string kind, JObject members, JObject field)
        {
            var args = field["args"] == null ? new JObject() : ObjectOf(field["args"]);
            var tags = field["tags"] == null ? new JObject() : ObjectOf(field["tags"]);
            var used = new HashSet<string>();
            string Resolve(string key)
            {
                if (args[key] == null) throw new ArgumentException("Missing argument " + key);
                used.Add(key);
                return Text(args[key]);
            }
            foreach (var tag in tags.Properties())
                if (members[tag.Name] == null) throw new ArgumentException("Unknown member " + tag.Name);
            var readers = new Dictionary<string, Func<object, FieldValue?>>();
            foreach (var member in members.Properties())
            {
                string name = member.Name;
                string tag = tags[name] != null ? Tag(tags[name]) : Expand(Tag(member.Value["tag"]), Resolve);
                string memberKind = Text(member.Value["kind"]);
                Func<GameItem, FieldValue?> read = memberKind == "gene_number"
                    ? GeneNumberReader.Create(tag, GeneArgument(member.Value["args"], Resolve))
                    : Scalar(memberKind, tag);
                readers.Add(name, source => read((GameItem)source));
            }
            foreach (var arg in args.Properties())
                if (!used.Contains(arg.Name)) throw new ArgumentException("Unused argument " + arg.Name);
            return item => FieldValue.Reference(kind, new CompositeValue(item, readers));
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
