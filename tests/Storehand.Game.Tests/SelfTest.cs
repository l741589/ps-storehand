#if STOREHAND_DEV_BUILD
using System;
using System.Collections.Generic;
using Storehand.Scripts;
using System.Text;
using Storehand.Core.Fields;
using Storehand.Core.Select;
using Storehand.Providers;
using UnityEngine;
// Assembly-CSharp ships global types named Directory/File/Path; alias the BCL ones.
using Directory = System.IO.Directory;
using File = System.IO.File;
using Path = System.IO.Path;

namespace Storehand.Game
{
    /// <summary>
    /// In-game self test harness. Suites are named and run from a request file written by
    /// tools/deploy.ps1; results land in the development workspace, never in the MOD folder.
    /// </summary>
    internal static partial class SelfTest
    {
        internal sealed class Check
        {
            public string Id;
            public bool Ok;
            public bool Skipped;
            public string Detail;
        }

        internal sealed class SuiteResult
        {
            public string Name;
            public readonly List<Check> Cases = new List<Check>();
            public int Passed;
            public int Failed;
            public int Skipped;
        }

        public static string RunRequested()
        {
            string requested = "s0";
            try
            {
                if (System.IO.File.Exists(Paths.RequestPath))
                    requested = JsonText.GetString(System.IO.File.ReadAllText(Paths.RequestPath), "suite") ?? "s0";
            }
            catch (Exception e)
            {
                ShLog.Warn("read request failed: " + e.Message);
            }
            return Run(string.IsNullOrWhiteSpace(requested) ? "s0" : requested);
        }

        public static string Run(string requested)
        {
            var suites = new List<SuiteResult>();
            bool all = string.IsNullOrEmpty(requested) || requested == "all";

            if (requested == "roots") suites.Add(RunRoots());
            if (all || requested == "aggregate")
            {
                var suite = new SuiteResult { Name = "aggregate" };
                AggregateSmoke.Run((id, ok, detail) => Add(suite, new Check { Id = id, Ok = ok, Detail = detail }));
                suites.Add(suite);
            }
            if (requested.StartsWith("rootmove:", StringComparison.Ordinal) &&
                int.TryParse(requested.Substring(9), out int expected) && expected >= 0)
                suites.Add(RunRootMove(expected));
            if (all || requested == "detach") suites.Add(RunDetached());
            if (all || requested == "diff") suites.Add(RunDifferential());
            if (requested == "diff-old" || requested == "diff-new")
                suites.Add(RunWriteComparison(requested == "diff-old"));
            if (all || requested == "s0") suites.Add(RunS0());
            if (all || requested == "i18n") suites.Add(RunLocalization());
            if (requested.StartsWith("catalog-", StringComparison.Ordinal)) suites.Add(RunCatalogProbe(requested));
            if (all || requested == "provider" || requested == "i18n") suites.Add(RunProvider());
            if (all || requested == "selector" || requested == "i18n") suites.Add(RunSelector());
            if (all || requested == "mover") suites.Add(RunMover());
            if (all || requested == "events") suites.Add(RunEvents());
            if (all || requested == "scripts") suites.Add(RunScripts());
            if (all || requested == "exec") suites.Add(RunExec());
            if (all || requested == "e2e") suites.Add(RunE2E());
            if (all || requested == "pour") suites.Add(RunPour());
            if (all || requested == "perf") suites.Add(RunPerf());
            if (all || requested == "diag") suites.Add(RunDiag());
            if (all || requested == "soak") suites.Add(RunSoak());
            if (all || requested == "menu") suites.Add(RunMenu());
            if (!all && requested == "days") suites.Add(RunDays());
            if (!all && requested == "r") suites.Add(RunR());
            if (!all && requested == "i") suites.Add(RunI());

            return WriteReport(suites);
        }

        // ---------------------------------------------------------------- S0

        private static SuiteResult RunS0()
        {
            var suite = new SuiteResult { Name = "s0" };

            string gameItemAssembly = "?";
            try
            {
                gameItemAssembly = typeof(GameItem).Assembly.GetName().Name;
                Add(suite, Ok("S0-1", "GameItem 可引用，程序集=" + gameItemAssembly));
            }
            catch (Exception e)
            {
                Add(suite, No("S0-1", "GameItem 引用失败: " + e.Message));
            }

            string core = "?";
            try
            {
                core = Storehand.Core.BuildInfo.Describe();
                Add(suite, Storehand.Core.BuildInfo.Version == "0.0.1"
                    ? Ok("S0-2", "Core 已加载: " + core)
                    : No("S0-2", "Core 版本不符: " + core));
            }
            catch (Exception e)
            {
                Add(suite, No("S0-2", "Core 加载失败: " + e.Message));
            }

            Add(suite, System.IO.Directory.Exists(Paths.ModDir)
                ? Ok("S0-3", "Mod 目录存在: " + Paths.ModDir)
                : No("S0-3", "Mod 目录不存在: " + Paths.ModDir));

            Add(suite, WorldReady()
                ? Ok("S0-5", "世界已就绪（EmporiumEntry.Instance != null）")
                : No("S0-5", "世界未就绪"));

            Add(suite, Ok("S0-4", "报告可写入: " + Paths.ResolveReportDir()));
            return suite;
        }

        // ----------------------------------------------------------- Provider

        private static SuiteResult RunProvider()
        {
            var suite = new SuiteResult { Name = "provider" };
            FieldRegistry registry = FieldRegistryFactory.Registry;

            // F01 world fields
            {
                QueryTarget ctx = QueryTarget.World();
                FieldValue day = default(FieldValue), cash = default(FieldValue), open = default(FieldValue);
                bool ok = registry.TryGet(in ctx, "day", out day)
                          && registry.TryGet(in ctx, "cash", out cash)
                          && registry.TryGet(in ctx, "open", out open);
                Add(suite, ok
                    ? Ok("F01", "world: day=" + day.NumberValue.Integer + " cash=" + cash.NumberValue.Integer + " open=" + (open.NumberValue.Integer != 0))
                    : No("F01", "world 字段读取失败: " + Missing(registry, ctx, "day", "cash", "open")));
            }

            GameItem item = FindItem();
            if (item == null)
            {
                Add(suite, Skip("F02", "没有可取样物品"));
                Add(suite, Skip("F03", "没有可取样物品"));
                Add(suite, Skip("F04", "没有可取样物品"));
                Add(suite, Skip("F05", "没有可取样物品"));
            }
            else
            {
                QueryTarget ctx = QueryTarget.ForItem(item, 0);

                // F02 scalars
                {
                    FieldValue id = default(FieldValue), name = default(FieldValue), uid = default(FieldValue), value = default(FieldValue), baseValue = default(FieldValue), size = default(FieldValue), depth = default(FieldValue);
                    bool ok = registry.TryGet(in ctx, "id", out id)
                              && registry.TryGet(in ctx, "name", out name)
                              && registry.TryGet(in ctx, "uid", out uid)
                              && registry.TryGet(in ctx, "value", out value)
                              && registry.TryGet(in ctx, "base_value", out baseValue)
                              && registry.TryGet(in ctx, "size", out size)
                              && registry.TryGet(in ctx, "depth", out depth);
                    Add(suite, ok
                        ? Ok("F02", (id.Receiver as string) + " | name=" + (name.Receiver as string) + " uid=" + uid.NumberValue.Integer
                              + " value=" + value.NumberValue.Integer + " base=" + baseValue.NumberValue.Integer
                              + " size=" + size.NumberValue.Integer + " depth=" + depth.NumberValue.Integer)
                        : No("F02", "标量字段读取失败: " + Missing(registry, ctx, "id", "name", "uid", "value", "base_value", "size", "depth")));
                }

                // F03 sets
                {
                    FieldValue tags = default(FieldValue), types = default(FieldValue), features = default(FieldValue);
                    bool ok = registry.TryGet(in ctx, "tag", out tags)
                              && registry.TryGet(in ctx, "type", out types)
                              && registry.TryGet(in ctx, "feature", out features);
                    int typeCount = item.itemTypes != null ? item.itemTypes.Count : 0;
                    bool typeOk = ok && tags.Receiver == item && features.Receiver == item && types.Kind == FieldKind.Set && Count(types) == typeCount;
                    Add(suite, ok && typeOk
                        ? Ok("F03", "tag/feature receivers and type count=" + Count(types))
                        : No("F03", "集合字段不匹配（itemTypes=" + typeCount + "）"));
                }

                // F04 booleans
                {
                    FieldValue stolen = default(FieldValue), contraband = default(FieldValue), owned = default(FieldValue), container = default(FieldValue), machine = default(FieldValue), broken = default(FieldValue), powered = default(FieldValue);
                    bool ok = registry.TryGet(in ctx, "stolen", out stolen)
                              && registry.TryGet(in ctx, "contraband", out contraband)
                              && registry.TryGet(in ctx, "owned", out owned)
                              && registry.TryGet(in ctx, "is_container", out container)
                              && registry.TryGet(in ctx, "is_machine", out machine)
                              && registry.TryGet(in ctx, "broken", out broken)
                              && registry.TryGet(in ctx, "powered", out powered);
                    Add(suite, ok
                        ? Ok("F04", "stolen=" + (stolen.NumberValue.Integer != 0) + " contraband=" + (contraband.NumberValue.Integer != 0)
                              + " owned=" + (owned.NumberValue.Integer != 0) + " container=" + (container.NumberValue.Integer != 0)
                              + " machine=" + (machine.NumberValue.Integer != 0))
                        : No("F04", "布尔字段读取失败"));
                }

                // F05 contraband level
                {
                    FieldValue level;
                    bool ok = registry.TryGet(in ctx, "contraband_level", out level);
                    Add(suite, ok && level.NumberValue.Integer >= 0 && level.NumberValue.Integer <= 4
                        ? Ok("F05", "contraband_level=" + level.NumberValue.Integer)
                        : No("F05", "contraband_level 非法: " + (ok ? level.NumberValue.Integer.ToString() : "unreadable")));
                }
            }

            // F06 container (only if a container item is around)
            GameItem containerItem = FindContainerItem();
            {
                if (containerItem == null)
                {
                    Add(suite, Skip("F06", "附近没有容器物品"));
                }
                else
                {
                    QueryTarget cctx = QueryTarget.ForItem(containerItem, 0);
                    FieldValue kind = default(FieldValue), locked = default(FieldValue), depth = default(FieldValue);
                    bool ok = registry.TryGet(in cctx, "kind", out kind)
                              && registry.TryGet(in cctx, "locked", out locked)
                              && registry.TryGet(in cctx, "depth", out depth);
                    Add(suite, ok
                        ? Ok("F06", containerItem.identifier + " kind=" + (kind.Receiver as string) + " locked=" + (locked.NumberValue.Integer != 0))
                        : No("F06", "容器字段读取失败"));

                    FieldValue free;
                    bool freeOk = registry.TryGet(in cctx, "free", out free);
                    Add(suite, freeOk && free.NumberValue.Integer >= 0
                        ? Ok("F12", containerItem.identifier + " free=" + free.NumberValue.Integer)
                        : No("F12", "容器 free 读取失败"));
                }
            }

            // F07 item and inventory coexist
            {
                if (containerItem == null)
                {
                    Add(suite, Skip("F07", "附近没有容器物品"));
                }
                else
                {
                    QueryTarget cctx = QueryTarget.ForItem(containerItem, 0);
                    FieldValue id;
                    bool ok = registry.TryGet(in cctx, "id", out id);
                    Add(suite, ok && !string.IsNullOrEmpty((id.Receiver as string))
                        ? Ok("F07", "读取所属物品字段: id=" + (id.Receiver as string))
                        : No("F07", "所属物品读取失败"));
                }
            }

            // F08 liquid
            {
                GameItem bottle = FindLiquidItem();
                if (bottle == null)
                {
                    Add(suite, Skip("F08", "附近没有液体容器"));
                }
                else
                {
                    QueryTarget lctx = QueryTarget.ForItem(bottle, 0);
                    var container = QueryTarget.ForItem(bottle, 0);
                    FieldValue liquid = default(FieldValue), capacity = default(FieldValue);
                    bool ok = registry.TryGet(in lctx, "liquid", out liquid)
                              && registry.TryGet(in lctx, "capacity", out capacity)
                              && registry.TryGet(in container, "item:liquid", out var fallback)
                              && fallback.NumberValue.Integer == liquid.NumberValue.Integer
                              && liquid.Kind == FieldKind.Long && capacity.Kind == FieldKind.Long;
                    Add(suite, ok && capacity.NumberValue.Integer > 0 && liquid.NumberValue.Integer > 0 && liquid.NumberValue.Integer <= capacity.NumberValue.Integer
                        ? Ok("F08", bottle.identifier + " liquid=" + liquid.NumberValue.Integer + "/" + capacity.NumberValue.Integer)
                        : No("F08", "液体字段读取失败或越界"));
                }
            }

            // F09 unknown field + candidates
            {
                QueryTarget ctx = QueryTarget.World();
                FieldValue ignored;
                bool known = registry.TryGet(in ctx, "mana", out ignored);
                var candidates = registry.Candidates(FieldKind.World);
                Add(suite, !known && candidates.Count > 0
                    ? Ok("F09", "未知字段被拒绝，候选=" + string.Join(",", candidates.ToArray()))
                    : No("F09", "未知字段处理异常"));
            }

            // F10 value kinds
            {
                GameItem probe = item;
                if (probe == null)
                {
                    Add(suite, Skip("F10", "没有可取样物品"));
                }
                else
                {
                    QueryTarget ctx = QueryTarget.ForItem(probe, 0);
                    FieldValue id = default(FieldValue), value = default(FieldValue),
                               tags = default(FieldValue), stolen = default(FieldValue);
                    bool ok = registry.TryGet(in ctx, "id", out id)
                              && registry.TryGet(in ctx, "value", out value)
                              && registry.TryGet(in ctx, "tag", out tags)
                              && registry.TryGet(in ctx, "stolen", out stolen);
                    bool kinds = ok
                                 && id.Kind == FieldKind.String
                                 && (value.Kind == FieldKind.Int || value.Kind == FieldKind.Long)
                                 && tags.Kind == FieldKind.TagMap
                                 && stolen.Kind == FieldKind.Bool;
                    Add(suite, kinds
                        ? Ok("F10", "kind: id=String value=Numeric tag=TagMap stolen=Bool")
                        : No("F10", "字段类型不符合预期"));
                }
            }

            Add(suite, registry.Has(FieldKind.World, "world:day") && registry.Has(FieldKind.Item, "item:value") &&
                registry.Has(FieldKind.Inventory, "inventory:free") && registry.Has(FieldKind.Item, "part:WATER") &&
                registry.Has(FieldKind.Item, "animal:statuses") && registry.Has(FieldKind.Item, "recipe:ingredients")
                ? Ok("F13", "World / Item / Inventory / Part") : No("F13", "内置字段提供器注册异常"));

            // F11 direct registry lookup has no compiled dispatch plan.
            {
                var probeRegistry = new FieldRegistry();
                probeRegistry.RegisterKind(new WorldFieldProvider());
                probeRegistry.Register(new ConflictingWorldProvider());
                probeRegistry.Register(new ConflictingWorldProvider("extra"));
                bool rejected = false;
                try { probeRegistry.Register(new ConflictingWorldProvider()); }
                catch (ArgumentException) { rejected = true; }
                QueryTarget ctx = QueryTarget.World();
                FieldValue day = default(FieldValue);
                Add(suite, probeRegistry.TryGet(in ctx, "other:extra", out var extra) && extra.NumberValue.Integer == 999
                    ? Ok("Kind02", "shared provider namespace") : No("Kind02", "shared namespace failed"));
                bool ok = probeRegistry.TryGet(in ctx, "day", out day);
                bool qualified = probeRegistry.TryGet(in ctx, "other:day", out var other) && other.NumberValue.Integer == 999;
                Add(suite, !ok && rejected && qualified && probeRegistry.Matches(FieldKind.World, "day").Count == 2
                    ? Ok("F11", "原始索引保留两个候选: day=" + day.NumberValue.Integer)
                    : No("F11", "注册冲突处理异常: day=" + day.NumberValue.Integer));
            }

            return suite;
        }

        private sealed class ConflictingWorldProvider : Provider<object>
        {
            public override string ProviderId => "other";
            public override string Kind => FieldKind.World;
            public override IReadOnlyList<FieldDefinition> Fields { get; }
            public ConflictingWorldProvider(string key = "day")
            {
                Fields = new[] { Field(key, FieldKind.Int, (world, ctx) => FieldValue.Int(999)) };
            }

        }

        // ----------------------------------------------------------- selector

        private static SuiteResult RunSelector()
        {
            var suite = new SuiteResult { Name = "selector" };
            var selector = new Storehand.Select.Selector();

            var binding = new ScriptBinder(FieldRegistryFactory.Registry).Compile(
                "-- lang: zh, en\non test do forget end", "selector.pssh");
            selector.Language = binding.Blocks[0].Language;
            var localized = NameSpec.AnyName().With(new Modifier(ModifierKind.Type, "医疗品"),
                new Modifier(ModifierKind.Tag, "赃物"));
            var raw = NameSpec.AnyName().With(new Modifier(ModifierKind.Type, "MEDICAL"),
                new Modifier(ModifierKind.Tag, "STOLEN_TAG"));
            int expected = 0, actual = 0;
            bool same = true;
            foreach (var item in selector.AllLiveItemsGraph(int.MaxValue, int.MaxValue))
            {
                bool byId = selector.Matches(item, raw);
                bool byName = selector.Matches(item, localized);
                if (byId) expected++;
                if (byName) actual++;
                same &= byId == byName;
            }
            bool namesOk = selector.Language.Resolve("items/type", "麻醉品") == "NARCOTIC"
                && selector.Language.Resolve("items/type", "烟酒类") == "SUBSTANCE"
                && selector.Language.Resolve("items/type", "Medical") == "MEDICAL"
                && selector.Language.Resolve("items/type", "医疗品") == "MEDICAL"
                && selector.Language.Resolve("items/tag", "医疗品") == "MEDICAL"
                && selector.Language.Resolve("items/tag", "赃物") == "STOLEN_TAG"
                && selector.Language.Resolve("items/type", "赃物") == "赃物";
            Add(suite, same && namesOk
                ? Ok("S-LOC", "@医疗品#赃物 与原始 ID 匹配一致，件数=" + actual)
                : No("S-LOC", "名称解析=" + namesOk + " 中文=" + actual + " ID=" + expected));

            selector.Language = null;
            // S01 roots
            Add(suite, selector.Active && selector.DefaultRoots().Count > 0
                ? Ok("S01", "roots=" + selector.Roots.Count)
                : No("S01", "只解析到 " + selector.Roots.Count + " 个根"));

            GameInventory inv = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.invElement : null;
            GameItem sample = FindItem();
            if (sample == null || inv == null)
            {
                Add(suite, Skip("S02", "没有可取样物品"));
                Add(suite, Skip("S03", "没有可取样物品"));
                Add(suite, Skip("S04", "没有可取样物品"));
                Add(suite, Skip("S09", "没有可取样物品"));
            }
            else
            {
                var scope = new List<GameInventory> { inv };

                // S02 id / quoted display / backtick uid
                {
                    var byId = selector.Pick(scope, new[] { NameSpec.Bare(sample.identifier) }, SortSpec.Default, null);
                    var byName = selector.Pick(scope, new[] { NameSpec.Quoted(Storehand.Select.Selector.DisplayName(sample)) }, SortSpec.Default, null);
                    var byUid = selector.Pick(scope, new[] { NameSpec.Backtick(sample.uniqueId.ToString(), true) }, SortSpec.Default, null);
                    bool ok = Contains(byId, sample) && Contains(byName, sample)
                              && byUid.Count == 1 && byUid[0].uniqueId == sample.uniqueId;
                    Add(suite, ok
                        ? Ok("S02", sample.identifier + " id/显示名/uid 三种寻址都命中")
                        : No("S02", "寻址失败 id=" + Contains(byId, sample) + " name=" + Contains(byName, sample) + " uid=" + byUid.Count));
                }

                // S03 tag modifier
                {
                    var roots = new List<GameInventory>(selector.Roots.Values);
                    var tagged = selector.Pick(roots,
                        new[] { NameSpec.AnyName().With(new Modifier(ModifierKind.Tag, "CONTAINER_TAG")) },
                        SortSpec.Default, null);
                    bool ok = tagged.Count > 0;
                    for (int i = 0; i < tagged.Count; i++) if (!tagged[i].IsTag("CONTAINER_TAG")) ok = false;
                    Add(suite, ok ? Ok("S03", "#CONTAINER_TAG 命中 " + tagged.Count + " 件，全部带标签") : No("S03", "标签修饰失败"));
                }

                // S04 comma OR
                {
                    GameItem second = inv.childItems.Count > 1 ? inv.childItems[1] : null;
                    if (second == null || second.uniqueId == sample.uniqueId)
                    {
                        Add(suite, Skip("S04", "库存不足两件"));
                    }
                    else
                    {
                        var both = selector.Pick(scope,
                            new[] { NameSpec.Bare(sample.identifier), NameSpec.Bare(second.identifier) },
                            SortSpec.Default, null);
                        Add(suite, Contains(both, sample) && Contains(both, second)
                            ? Ok("S04", "两个选择器合并命中 " + both.Count + " 件")
                            : No("S04", "OR 合并失败"));
                    }
                }

                // S09 sort + count
                {
                    var top = selector.Pick(scope, new[] { NameSpec.AnyName() }, new SortSpec(SortKey.Value, true), 3);
                    bool ok = top.Count <= 3;
                    for (int i = 1; i < top.Count; i++)
                    {
                        long prev = top[i - 1].GetCurrentValue(false, false, false, false, 0L);
                        long cur = top[i].GetCurrentValue(false, false, false, false, 0L);
                        if (prev < cur) ok = false;
                    }
                    Add(suite, ok && top.Count > 0
                        ? Ok("S09", "按 value desc 取前 " + top.Count + " 件，顺序正确")
                        : No("S09", "排序/截断失败"));
                }
            }

            // S08 multi-address order
            {
                var unresolved = new List<string>();
                var addrs = new[]
                {
                    AddressSpec.Of(NameSpec.Bare("inv")),
                    AddressSpec.Of(NameSpec.Bare("back"))
                };
                var list = selector.Resolve(addrs, unresolved);
                bool ok = list.Count == 2 && list[0] == inv && list[1] == EmporiumEntry.Instance.backInvinvElement && unresolved.Count == 0;
                Add(suite, ok
                    ? Ok("S08", "inv/back 解析为 " + list.Count + " 个容器")
                    : No("S08", "多地址解析失败 unresolved=" + string.Join(",", unresolved.ToArray())));
            }

            // S13 unknown address
            {
                var unresolved = new List<string>();
                var list = selector.Resolve(new[] { AddressSpec.Of(NameSpec.Bare("no_such_container_xyz")) }, unresolved);
                Add(suite, list.Count == 0 && unresolved.Count == 1
                    ? Ok("S13", "未知地址返回空并记录 " + unresolved[0])
                    : No("S13", "未知地址处理异常 list=" + list.Count + " unresolved=" + unresolved.Count));
            }

            // S14 performance: full store scan
            {
                var roots = new List<GameInventory>(selector.Roots.Values);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var all = selector.Pick(roots, new[] { NameSpec.AnyName() }, SortSpec.Default, null);
                watch.Stop();
                Add(suite, watch.ElapsedMilliseconds < 100
                    ? Ok("S14", "全店扫描 " + all.Count + " 件，耗时 " + watch.ElapsedMilliseconds + "ms")
                    : No("S14", "全店扫描过慢: " + watch.ElapsedMilliseconds + "ms"));
            }

            // S05/S06: priority collision / locale alias need dedicated fixtures
            RunS05(suite, selector);
            RunS06(suite, selector);
            RunPaneCases(suite, selector);
            RunLocalizedRoots(suite, selector);

            return suite;
        }

        private static void RunS05(SuiteResult suite, Storehand.Select.Selector selector)
        {
            List<GameItem> items = selector.AllLiveItemsGraph();
            GameItem a = null;
            GameItem b = null;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || Storehand.Select.Selector.InventoryOf(item) == null) continue;
                if (a == null) { a = item; continue; }
                if (item.uniqueId == a.uniqueId) continue;
                if (GeneralHelper.HasCustomName(item)) continue;
                b = item;
                break;
            }

            if (a == null || b == null)
            {
                Add(suite, Skip("S05", "没有两个可作容器的样本"));
                return;
            }

            bool ok = false;
            string detail;
            try
            {
                GeneralHelper.SetCustomName(b, a.identifier);
                string display = Storehand.Select.Selector.DisplayName(b);
                var bare = new Storehand.Core.Select.NameSpec
                {
                    Kind = Storehand.Core.Select.NameKind.Bare,
                    Text = a.identifier
                };
                List<GameInventory> resolved = selector.ResolveName(bare);
                GameInventory inventoryA = Storehand.Select.Selector.InventoryOf(a);
                GameInventory inventoryB = Storehand.Select.Selector.InventoryOf(b);
                bool hitA = inventoryA != null && resolved.Contains(inventoryA);
                bool hitB = inventoryB != null && resolved.Contains(inventoryB);
                ok = display == a.identifier && hitA && !hitB;
                detail = a.identifier + " 撞名 " + b.identifier + "（显示名→" + display + "）hitA=" + hitA + " hitB=" + hitB;
            }
            catch (Exception e)
            {
                detail = "撞名夹具异常: " + e.Message;
            }
            finally
            {
                try { GeneralHelper.RemoveCustomName(b); }
                catch (Exception) { /* tag may not exist on this version */ }
            }

            Add(suite, ok ? Ok("S05", "id 优先于显示名：" + detail) : No("S05", "优先级不符：" + detail));
        }

        private static void RunS06(SuiteResult suite, Storehand.Select.Selector selector)
        {
            List<GameItem> items = selector.AllLiveItemsGraph();
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || Storehand.Select.Selector.InventoryOf(item) == null) continue;

                List<string> aliases = Storehand.Select.AliasIndex.Instance.AliasesOf(item.uniqueId);
                if (aliases.Count == 0) continue;

                var quoted = new Storehand.Core.Select.NameSpec
                {
                    Kind = Storehand.Core.Select.NameKind.Quoted,
                    Text = aliases[0]
                };
                List<GameInventory> resolved = selector.ResolveName(quoted);
                GameInventory inventory = Storehand.Select.Selector.InventoryOf(item);
                bool hit = inventory != null && resolved.Contains(inventory);
                Add(suite, hit
                    ? Ok("S06", item.identifier + " 英文别名「" + aliases[0] + "」命中")
                    : No("S06", item.identifier + " 英文别名「" + aliases[0] + "」未命中"));
                return;
            }

            Add(suite, Skip("S06", "英文别名索引为空（本地化表不可读或没有 en locale）"));
        }
        private static void RunLocalizedRoots(SuiteResult suite, Storehand.Select.Selector selector)
        {
            var chinese = new Storehand.Core.Select.NameSpec
            {
                Kind = Storehand.Core.Select.NameKind.Bare,
                Text = "后仓"
            };
            var english = new Storehand.Core.Select.NameSpec
            {
                Kind = Storehand.Core.Select.NameKind.Bare,
                Text = "back"
            };
            List<GameInventory> zh = selector.ResolveName(chinese);
            List<GameInventory> en = selector.ResolveName(english);
            bool ok = zh.Count > 0 && en.Count > 0 && ReferenceEquals(zh[0], en[0]);
            Add(suite, ok
                ? Ok("S15", "中文根名「后仓」解析到 back 同一库存")
                : No("S15", "中文根名解析失败: zh=" + zh.Count + " en=" + en.Count));
        }

        private static void RunPaneCases(SuiteResult suite, Storehand.Select.Selector selector)
        {
            var spec = new Storehand.Core.Select.NameSpec
            {
                Kind = Storehand.Core.Select.NameKind.Bare,
                Text = "fridge"
            };
            List<GameItem> fridges = selector.ResolveItems(spec);
            GameItem fridge = null;
            for (int i = 0; i < fridges.Count; i++)
            {
                if (fridges[i] != null && fridges[i].identifier == "fridge") { fridge = fridges[i]; break; }
            }
            if (fridge == null)
            {
                Add(suite, Skip("S07", "没有可达的冰箱样本"));
                return;
            }

            List<string> roles = PanelRoles(fridge);
            int ok = 0;
            var detail = new List<string>();
            for (int i = 0; i < roles.Count; i++)
            {
                var address = new Storehand.Core.Select.AddressSpec
                {
                    Name = spec,
                    Pane = roles[i]
                };
                List<GameInventory> panes = selector.Resolve(new[] { address }, null);
                if (panes.Count > 0) ok++;
                detail.Add(roles[i] + "=" + panes.Count);
            }

            var byIndex = new Storehand.Core.Select.AddressSpec
            {
                Name = spec,
                Pane = "0"
            };
            int indexHit = selector.Resolve(new[] { byIndex }, null).Count;

            bool pass = roles.Count > 0 && ok == roles.Count && indexHit > 0;
            Add(suite, pass
                ? Ok("S07", "fridge 栏寻址 " + string.Join(", ", detail.ToArray()) + "，index0=" + indexHit)
                : No("S07", "栏寻址失败: roles=" + string.Join(",", roles.ToArray()) + " " + string.Join(",", detail.ToArray())
                              + " index0=" + indexHit));
        }

        private static List<string> PanelRoles(GameItem item)
        {
            var roles = new List<string>();
            PixelWindow window = item.contentWindow;
            var row = window != null ? window.childElement as MachineryPanelRow : null;
            if (row == null) return roles;
            try
            {
                List<MachineryPanel> panels = ModReflect.Get<List<MachineryPanel>>(row, "panels");
                if (panels == null) return roles;
                for (int i = 0; i < panels.Count; i++)
                {
                    if (panels[i] != null && !string.IsNullOrEmpty(panels[i].role)) roles.Add(panels[i].role);
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("panel roles: " + e.Message);
            }
            return roles;
        }

        private static bool Contains(List<GameItem> items, GameItem item)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].uniqueId == item.uniqueId) return true;
            return false;
        }

        // -------------------------------------------------------------- mover

        /// <summary>Moves a few small items back into the player inventory so tests are state independent.</summary>
        private static void EnsureInventoryItems(int count)
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return;
            GameInventory inv = entry.invElement;
            GameInventory back = entry.backInvinvElement;
            if (inv == null || back == null || inv.childItems == null || back.childItems == null) return;

            int have = 0;
            for (int i = 0; i < inv.childItems.Count; i++)
            {
                GameItem item = inv.childItems[i];
                if (item != null && item.GetItemSize() <= 4) have++;
            }
            if (have >= count) return;

            var mover = new Storehand.Select.Mover();
            for (int i = 0; i < back.childItems.Count && have < count; i++)
            {
                GameItem item = back.childItems[i];
                if (item == null || item.GetItemSize() > 4 || !item.MayRemove()) continue;
                string reason;
                if (mover.TryMove(item, inv, out reason)) have++;
            }
        }

        private static SuiteResult RunMover()
        {
            EnsureInventoryItems(6);
            var suite = new SuiteResult { Name = "mover" };
            var mover = new Storehand.Select.Mover();
            EmporiumEntry entry = EmporiumEntry.Instance;
            GameInventory inv = entry != null ? entry.invElement : null;
            GameInventory back = entry != null ? entry.backInvinvElement : null;
            GameItem item = FindMovableItem(inv);

            if (item == null || back == null)
            {
                Add(suite, Skip("M01", "没有可移动的样本或后仓不可用"));
                Add(suite, Skip("M02", "没有可移动的样本或后仓不可用"));
            }
            else
            {
                string reason;
                bool moved = mover.TryMove(item, back, out reason);
                bool atBack = moved && ReferenceEquals(item.parentInventory, back);
                string restoreReason = null;
                bool restored = atBack && mover.TryMove(item, inv, out restoreReason);
                Add(suite, atBack && restored
                    ? Ok("M01", item.identifier + " 前台↔后仓往返成功")
                    : No("M01", "移动失败: " + reason + " / 回滚: " + restoreReason));
            }

            if (inv != null)
            {
                // A machine bay (size 16) does not fit into a backpack: pick a small item.
                GameItem small = FindMovableItem(inv, 4);
                GameItem container = small != null ? FindContainerExcluding(inv, small) : null;
                GameInventory containerInv = container != null ? Storehand.Select.Mover.InventoryOf(container) : null;
                if (small == null || containerInv == null)
                {
                    Add(suite, Skip("M02", "没有适合放进去的小件或容器"));
                }
                else
                {
                    string reason;
                    bool moved = mover.TryMove(small, containerInv, out reason);
                    bool inside = moved && ReferenceEquals(small.parentInventory, containerInv);
                    string restoreReason = null;
                    bool restored = inside && mover.TryMove(small, inv, out restoreReason);
                    Add(suite, inside && restored
                        ? Ok("M02", small.identifier + " 移入 " + container.identifier + " 再取出成功")
                        : No("M02", "容器移动失败: " + reason + " / 回滚: " + restoreReason));
                }
            }
            else
            {
                Add(suite, Skip("M02", "没有可移动的样本"));
            }

            // M05: a queued item that refuses removal must be skipped with a reason
            GameItem locked = FindNotRemovable();
            if (locked == null || back == null)
            {
                Add(suite, Skip("M05", "没有 MayRemove=false 的样本"));
            }
            else
            {
                GameInventory home = locked.parentInventory;
                string reason;
                bool moved = mover.TryMove(locked, back, out reason);
                bool stayed = ReferenceEquals(locked.parentInventory, home);
                Add(suite, !moved && stayed && !string.IsNullOrEmpty(reason)
                    ? Ok("M05", locked.identifier + " 被拒绝: " + reason)
                    : No("M05", "不可移除物品被移动了: " + moved + " / " + reason));
            }

            // M06: a target with no free cells must reject the move with a reason
            GameInventory fullTarget;
            GameItem fullOwner = FindFullContainer(out fullTarget);
            GameItem sampleForFull = FindMovableItem(inv, 4);
            if (fullOwner == null || sampleForFull == null || inv == null)
            {
                Add(suite, Skip("M06", "没有满的目标容器或没有小件样本"));
            }
            else
            {
                GameInventory home = sampleForFull.parentInventory;
                string reason;
                bool moved = mover.TryMove(sampleForFull, fullTarget, out reason);
                bool stayed = ReferenceEquals(sampleForFull.parentInventory, home);
                Add(suite, !moved && stayed && !string.IsNullOrEmpty(reason)
                    ? Ok("M06", fullOwner.identifier + " 已满，拒绝: " + reason)
                    : No("M06", "满容器仍接受: moved=" + moved + " / " + reason));
            }
            // Occupy a previously available target with the first item before moving the second.
            Add(suite, CheckOccupiedCell(mover, inv, back));
            return suite;
        }

        private static Check CheckOccupiedCell(Storehand.Select.Mover mover, GameInventory inv, GameInventory back)
        {
            var items = new Storehand.Select.Selector().AllLiveItemsGraph(32, 10000);
            foreach (var target in new[] { inv, back })
            {
                if (!(target is GameGridInventory)) continue;
                GameItem first = null;
                foreach (var sample in items)
                {
                    if (!Storehand.Select.Mover.CanTake(sample) || sample.unitCount != 1 ||
                        sample.GetItemSize() != 1 || sample.modifiedShape == null ||
                        !Storehand.Select.Mover.CanPut(sample, target)) continue;
                    if (first == null)
                    {
                        if (sample.parentInventory is GameGridInventory && !sample.parentInventory.IsInsertLocked() &&
                            target.TryFindOneValidInventorySlot(sample)?.inventory == target) first = sample;
                        continue;
                    }
                    var origin = first.modifiedShape;
                    var home = first.parentInventory;
                    var otherHome = sample.parentInventory;
                    try
                    {
                        if (!mover.TryMove(first, target, out _)) { first = null; continue; }
                        var occupied = first.modifiedShape;
                        bool rejected = !mover.TryMoveToCell(sample, target, occupied.minX, occupied.minY, 0, false, out var reason);
                        return rejected && sample.parentInventory == otherHome && first.parentInventory == target
                            ? Ok("M07", "occupied cell rejected: " + reason) : No("M07", "occupied cell accepted");
                    }
                    finally
                    {
                        if (first != null && first.parentInventory != home &&
                            !mover.TryMoveToCell(first, home, origin.minX, origin.minY, 0, false, out _) &&
                            !mover.TryMove(first, home, out var reason))
                            throw new InvalidOperationException("M07 restore: " + reason);
                    }
                }
            }
            return Skip("M07", "缺少可独立搬运的单格物品或目标没有空位");
        }

        private static GameItem FindMovableItem(GameInventory inv)
        {
            return FindMovableItem(inv, int.MaxValue);
        }

        private static GameItem FindMovableItem(GameInventory inv, int maxSize)
        {
            if (inv == null || inv.childItems == null) return null;
            for (int i = 0; i < inv.childItems.Count && i < 300; i++)
            {
                GameItem item = inv.childItems[i];
                if (item == null) continue;
                if (!ReferenceEquals(item.parentInventory, inv)) continue;
                if (!item.MayRemove()) continue;
                if (item.GetItemSize() > maxSize) continue;
                return item;
            }
            return null;
        }

        private static GameItem FindContainerExcluding(GameInventory inv, GameItem exclude)
        {
            if (inv == null || inv.childItems == null) return null;
            for (int i = 0; i < inv.childItems.Count && i < 300; i++)
            {
                GameItem candidate = inv.childItems[i];
                if (candidate == null || ReferenceEquals(candidate, exclude)) continue;
                if (Storehand.Select.Mover.InventoryOf(candidate) != null) return candidate;
            }
            return null;
        }

        // ------------------------------------------------------------- events

        private static SuiteResult RunEvents()
        {
            var suite = new SuiteResult { Name = "events" };
            int before = CountHooked();
            var bridge = new Storehand.Events.EventBridge();
            int added = bridge.Subscribe(delegate(string name, string locationId) { });
            int during = CountHooked();
            int removed = bridge.Unsubscribe();
            int after = CountHooked();

            bool ok = added > 0 && before >= 0 && during == before + added && removed == added && after == before;
            Add(suite, ok
                ? Ok("E01", "hooks " + before + "→" + during + "→" + after + "（订阅/退订对称）")
                : No("E01", "hooks " + before + "→" + during + "→" + after + " added=" + added + " removed=" + removed
                            + " | " + Storehand.Events.EventBridge.Probe()));

            int named = Storehand.Events.EventBridge.HookNames.Length;
            int scriptHooks = Storehand.Events.EventBridge.ScriptHookNames.Length;
            int internalHooks = Storehand.Events.EventBridge.InternalHookNames.Length;
            Add(suite, named == 13 && added == 13 && scriptHooks == 10 && internalHooks == 3
                ? Ok("E02", "13 个钩子全部订阅（脚本 10 + 内部 3）: " + named)
                : No("E02", "钩子订阅不全: names=" + named + " added=" + added
                            + " script=" + scriptHooks + " internal=" + internalHooks));

            // E03: event.location reads this run's GameEvent snapshot; a missing location or
            // no event context leaves the condition false (old Run(block) overload).
            {
                var compiler = new Storehand.Core.Lang.Compiler();
                var compiled = compiler.Compile(
                    "after travel when event.location = \"dr_jackson\" do\n    forget\nend", "eventloc.pssh");
                bool compiledOk = compiled.Success && compiled.ValidBlocks().Count == 1
                                  && compiled.ValidBlocks()[0].Hooks.Contains("OnAfterhourArriveLate");
                bool checkedOk = false;
                if (compiledOk)
                {
                    var conds = new Storehand.Game.CondEvaluator(FieldRegistryFactory.Registry);
                    Storehand.Core.Lang.Cond when = compiled.ValidBlocks()[0].When;
                    bool matches = conds.EvalWorld(when,
                        new Storehand.Events.GameEvent("OnAfterhourArriveLate", "dr_jackson"));
                    bool mismatch = conds.EvalWorld(when,
                        new Storehand.Events.GameEvent("OnAfterhourArriveLate", "commissary"));
                    bool noLocation = conds.EvalWorld(when,
                        new Storehand.Events.GameEvent("OnAfterhourArriveLate", null));
                    bool noEvent = conds.EvalWorld(when);
                    bool noLocationEmpty = false;
                    var emptyLoc = compiler.Compile(
                        "after close_store when event.location = \"\" do\n    forget\nend", "eventloc3.pssh");
                    if (emptyLoc.Success && emptyLoc.ValidBlocks().Count == 1)
                    {
                        noLocationEmpty = conds.EvalWorld(emptyLoc.ValidBlocks()[0].When,
                            new Storehand.Events.GameEvent("OnShutterClosedLate", null));
                    }
                    bool unknownField = false;
                    var other = compiler.Compile(
                        "after travel when event.other = \"x\" do\n    forget\nend", "eventloc2.pssh");
                    if (other.Success && other.ValidBlocks().Count == 1)
                    {
                        unknownField = conds.EvalWorld(other.ValidBlocks()[0].When,
                            new Storehand.Events.GameEvent("OnAfterhourArriveLate", "dr_jackson"));
                    }
                    checkedOk = matches && !mismatch && !noLocation && !noEvent && !noLocationEmpty && !unknownField;
                }
                Add(suite, compiledOk && checkedOk
                    ? Ok("E03", "event.location 取当次快照: 命中/错地点/无地点/无事件/无该字段均正确")
                    : No("E03", "event.location 语义异常: compiled=" + compiledOk + " checked=" + checkedOk));
            }
            return suite;
        }

        private static int CountHooked()
        {
            ModHook hook = Storehand.Events.EventBridge.ResolveHook();
            if (hook == null) return -1;
            int count = 0;
            foreach (string name in Storehand.Events.EventBridge.HookNames)
            {
                try
                {
                    Delegate handler = ModReflect.Get<Delegate>(hook, name);
                    if (handler != null) count += handler.GetInvocationList().Length;
                }
                catch (Exception)
                {
                    // missing member on this game version
                }
            }
            return count;
        }

        // ------------------------------------------------------------ scripts

        private static SuiteResult RunScripts()
        {
            var suite = new SuiteResult { Name = "scripts" };
            var results = Storehand.Scripts.ScriptLoader.CheckAll();
            int ok = 0;
            for (int i = 0; i < results.Count; i++) if (results[i].Success) ok++;
            Add(suite, results.Count > 0 && ok == results.Count
                ? Ok("P20", "scripts/*.pssh 全部编译通过: " + ok + "/" + results.Count)
                : No("P20", "脚本编译有错误: " + ok + "/" + results.Count + "（目录 " + Storehand.Scripts.ScriptLoader.ScriptDir + "）"));

            var bad = new Storehand.Core.Lang.Compiler().Compile("after close_store do\n    take * from front\n", "inline.pssh");
            Add(suite, !bad.Success && bad.Diagnostics.Count > 0
                ? Ok("P21", "坏的输入被拒绝，诊断数=" + bad.Diagnostics.Count + " 首条=" + bad.Diagnostics[0])
                : No("P21", "坏输入没有被拒绝"));

            return suite;
        }

        // --------------------------------------------------------------- exec

        private static Check CheckNestedInventory(GameInventory inv, GameInventory back, SuiteResult suite)
        {
            foreach (var root in new[] { inv, back })
            foreach (var outer in root.childItems)
            {
                if (!Storehand.Select.Selector.Owned(outer)) continue;
                foreach (var pane in Storehand.Select.Selector.PanesOf(outer, null))
                foreach (var inner in pane.childItems)
                {
                    if (!Storehand.Select.Mover.CanTake(inner)) continue;
                    string name = root == inv ? "inv" : "back";
                    string parent = "`" + outer.uniqueId + "`";
                    string child = "`" + inner.uniqueId + "`";
                    var direct = RunInline("on test do take " + name + " > " + child + " end", "direct.pssh");
                    var deep = RunInline("on test do take " + name + " " + parent +
                        ":has(> " + child + " >= 1) > " + child + " end", "deep.pssh");
                    if (direct.Stats.Taken != 0 || deep.Stats.Taken != 1)
                        return No("X07", direct.Stats.Summary + " / " + deep.Stats.Summary);
                    var destination = root == inv ? back : inv;
                    string target = root == inv ? "back" : "inv";
                    if (inner.unitCount == 1 && destination.TryFindOneValidInventorySlot(inner)?.inventory == destination)
                    {
                        try
                        {
                            var moved = RunInline("on test do take " + name + " " + parent + " " + child +
                                " to " + target + " end", "nested-out.pssh");
                            if (moved.Stats.Moved != 1 || inner.parentInventory != destination)
                                return No("X08", "nested to root " + moved.Stats.Summary);
                            var restored = RunInline("on test do take " + target + " > " + child +
                                " to " + name + " " + parent + " end", "nested-in.pssh");
                            Add(suite, restored.Stats.Moved == 1 && inner.parentInventory == pane
                                ? Ok("X08", "nested round trip " + parent + " > " + child)
                                : No("X08", "restore " + restored.Stats.Summary));
                        }
                        finally
                        {
                            if (inner.parentInventory != pane && !new Storehand.Select.Mover().TryMove(inner, pane, out var reason))
                                Add(suite, No("X09", "restore: " + reason));
                        }
                    }
                    else Add(suite, Skip("X08", "no suitable destination"));
                    return Ok("X07", "nested UID and direct has " + parent + " > " + child);
                }
            }
            return Skip("X07", "no nested movable item");
        }

        private static SuiteResult RunExec()
        {
            EnsureInventoryItems(4);
            var suite = new SuiteResult { Name = "exec" };
            var compiler = new Storehand.Core.Lang.Compiler();
            EmporiumEntry entry = EmporiumEntry.Instance;
            GameInventory inv = entry != null ? entry.invElement : null;
            GameInventory back = entry != null ? entry.backInvinvElement : null;

            if (inv == null || back == null)
            {
                Add(suite, Skip("X01", "没有库存或后仓"));
                Add(suite, Skip("X02", "没有库存或后仓"));
                Add(suite, Skip("X03", "没有库存或后仓"));
                return suite;
            }

            // Cross-check the path query against a real direct child, without moving it.
            foreach (var probe in inv.childItems)
            {
                if (!Storehand.Select.Mover.CanTake(probe)) continue;
                string uid = "`" + probe.uniqueId + "`";
                var query = RunInline("on test do within inv > do take " + uid +
                    " take :root >> " + uid + " end end", "paths.pssh");
                Add(suite, query.Stats.Taken == 1 && query.Error == null
                    ? Ok("X04", "direct + global UID dedup")
                    : No("X04", query.Error ?? query.Stats.Summary));
                var empty = RunInline("on test do take " + uid +
                    " from inv to `__absent_destination__` overflow stop take " + uid + " from inv end", "empty.pssh");
                Add(suite, empty.Stats.Failed == 1 && empty.Stats.Taken == 0
                    ? Ok("X05", "empty destination stops block") : No("X05", empty.Stats.Summary));
                var blocked = RunInline("on test do take " + uid +
                    " from inv to `__absent_destination__` overflow repeat take " + uid + " from inv end", "blocked.pssh");
                Add(suite, blocked.Error == null && blocked.Stats.Failed == 1 && blocked.Stats.Taken == 1
                    ? Ok("RepeatBlocked", "stop on no progress and continue block")
                    : No("RepeatBlocked", blocked.Error ?? blocked.Stats.Summary));
                var relative = RunInline("on test do within back > do take " + uid +
                    " end take " + uid + " from inv > end", "relative.pssh");
                Add(suite, relative.Stats.Taken == 1 && relative.Error == null
                    ? Ok("X06", "scope exit") : No("X06", relative.Error ?? relative.Stats.Summary));
                break;
            }

            // Items already in inv drain memory one by one without a physical move.
            foreach (var cap in new[] { " 1", " 2", "" })
            {
                var repeat = RunInline("on test do take 3 * from inv > put 1 to inv overflow repeat" +
                    cap + " take 3 * from inv > end", "repeat.pssh");
                string id = "RepeatPut" + cap.Trim();
                int expected = cap == " 1" ? 4 : cap == " 2" ? 5 : 6;
                Add(suite, repeat.Error == null && repeat.Stats.Taken == expected && repeat.Stats.Moved == 0
                    ? Ok(id, repeat.Stats.Summary) : No(id, repeat.Error ?? repeat.Stats.Summary));
            }

            Add(suite, CheckNestedInventory(inv, back, suite));

            // X01: take 1 + put to back actually moves one small item
            var before = Uids(inv, 4);
            var result = compiler.Compile("after close_store do\n take 1 * where size <= 4 from inv\n put to back\nend", "exec.pssh");
            if (!result.Success)
            {
                Add(suite, No("X01", "脚本编译失败: " + result.Diagnostics[0]));
                Add(suite, Skip("X02", "脚本编译失败"));
                Add(suite, Skip("X03", "脚本编译失败"));
                return suite;
            }

            var block = result.ValidBlocks()[0];
            var selector = new Storehand.Select.Selector();
            var mover = new Storehand.Select.Mover();
            var executor = new Storehand.Game.BlockExecutor.TestRunner(selector, mover, FieldRegistryFactory.Registry);
            var run = executor.Run(block);
            GameItem moved = null;
            foreach (int uid in before)
            {
                GameItem item = FindByUid(inv, uid);
                if (item == null) { moved = FindAnyByUid(back, uid); if (moved != null) break; }
            }
            bool movedOk = run.Stats.Moved > 0 && moved != null && ReferenceEquals(moved.parentInventory, back);
            Add(suite, movedOk
                ? Ok("X01", "take 1 + put to back: " + run.Stats.Summary)
                : No("X01", "执行结果异常: " + run.Stats.Summary));
            if (moved != null) { string r; mover.TryMove(moved, inv, out r); }

            // X02: forget clears the queue
            var forget = compiler.Compile("after close_store do\n take 1 * where size <= 4 from inv\n forget\n put to back\nend", "forget.pssh");
            if (!forget.Success)
            {
                Add(suite, No("X02", "编译失败: " + forget.Diagnostics[0]));
            }
            else
            {
                var f = executor.Run(forget.ValidBlocks()[0]);
                Add(suite, f.Stats.Moved == 0
                    ? Ok("X02", "forget 清空队列，未移动: " + f.Stats.Summary)
                    : No("X02", "forget 后仍移动了 " + f.Stats.Moved + " 件"));
            }

            // X03: when false skips the block
            var guarded = compiler.Compile("after close_store when day < 0 do\n take 1 * from inv\n put to back\nend", "guard.pssh");
            if (!guarded.Success)
            {
                Add(suite, No("X03", "编译失败: " + guarded.Diagnostics[0]));
            }
            else
            {
                var g = executor.Run(guarded.ValidBlocks()[0]);
                Add(suite, g.Skipped
                    ? Ok("X03", "when day < 0 跳过整块")
                    : No("X03", "when 未生效"));
            }

            return suite;
        }

        private static HashSet<int> Uids(GameInventory inventory, int maxSize)
        {
            var set = new HashSet<int>();
            if (inventory == null || inventory.childItems == null) return set;
            for (int i = 0; i < inventory.childItems.Count; i++)
            {
                GameItem item = inventory.childItems[i];
                if (item != null && item.GetItemSize() <= maxSize) set.Add(item.uniqueId);
            }
            return set;
        }

        private static GameItem FindByUid(GameInventory inventory, int uid)
        {
            if (inventory == null || inventory.childItems == null) return null;
            for (int i = 0; i < inventory.childItems.Count; i++)
            {
                GameItem item = inventory.childItems[i];
                if (item != null && item.uniqueId == uid) return item;
            }
            return null;
        }

        private static GameItem FindAnyByUid(GameInventory inventory, int uid)
        {
            return FindByUid(inventory, uid);
        }

        private static Storehand.Game.BlockExecutor.RunResult RunInline(string script, string path)
        {
            var compiled = new Storehand.Core.Lang.Compiler().Compile(script, path);
            var result = new Storehand.Game.BlockExecutor.RunResult();
            if (!compiled.Success)
            {
                result.Stats.SkippedStatements = 1;
                result.Stats.Notes.Add("inline 编译失败: " + compiled.Diagnostics[0]);
                return result;
            }
            var executor = new Storehand.Game.BlockExecutor.TestRunner(
                new Storehand.Select.Selector(), new Storehand.Select.Mover(), FieldRegistryFactory.Registry);
            Storehand.Game.BlockExecutor.RunResult run = executor.Run(compiled.ValidBlocks()[0]);
            return run;
        }

        private static GameItem FindFirstItem(Predicate<GameItem> predicate, out string rootName)
        {
            rootName = null;
            var selector = new Storehand.Select.Selector();
            List<GameItem> items = selector.AllLiveItemsGraph();
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || !predicate(item)) continue;
                string root = RootName(selector, item);
                if (root == null) continue;
                rootName = root;
                return item;
            }
            return null;
        }

        private static string RootName(Storehand.Select.Selector selector, GameItem item)
        {
            if (selector == null || item == null) return null;
            foreach (var pair in selector.Roots)
            {
                GameInventory inventory = pair.Value;
                if (inventory == null || inventory.childItems == null) continue;
                for (int i = 0; i < inventory.childItems.Count; i++)
                {
                    if (ReferenceEquals(inventory.childItems[i], item)) return pair.Key;
                }
            }
            return null;
        }

        private static bool HasChildren(GameItem item)
        {
            GameInventory inventory = Storehand.Select.Selector.InventoryOf(item);
            return inventory != null && inventory.childItems != null && inventory.childItems.Count > 0;
        }

        private static bool FindUsePair(out GameItem source, out string sourceRoot, out GameItem target, out string targetRoot)
        {
            source = null;
            sourceRoot = null;
            target = null;
            targetRoot = null;
            var selector = new Storehand.Select.Selector();
            List<GameItem> items = selector.AllLiveItemsGraph();
            for (int a = 0; a < items.Count; a++)
            {
                GameItem candidate = items[a];
                if (candidate == null) continue;
                string candidateRoot = RootName(selector, candidate);
                if (candidateRoot == null) continue;
                for (int b = 0; b < items.Count; b++)
                {
                    GameItem other = items[b];
                    if (other == null || ReferenceEquals(candidate, other)) continue;
                    if (!candidate.CanTarget(other) || !candidate.MayTarget(other)) continue;
                    string otherRoot = RootName(selector, other);
                    if (otherRoot == null) continue;
                    source = candidate;
                    sourceRoot = candidateRoot;
                    target = other;
                    targetRoot = otherRoot;
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- e2e

        private static SuiteResult RunE2E()
        {
            EnsureInventoryItems(4);
            var suite = new SuiteResult { Name = "e2e" };
            EmporiumEntry entry = EmporiumEntry.Instance;
            GameInventory inv = entry != null ? entry.invElement : null;
            GameInventory back = entry != null ? entry.backInvinvElement : null;
            if (inv == null || back == null)
            {
                Add(suite, Skip("E2E-1", "没有库存或后仓"));
                return suite;
            }

            int blocks = Storehand.Scripts.ScriptRuntime.Load();
            List<string> descriptions = Storehand.Scripts.ScriptRuntime.DescribeBlocks();
            int index = -1;
            for (int i = 0; i < blocks && i < descriptions.Count; i++)
            {
                if (descriptions[i].Contains("selftest.pssh")) { index = i; break; }
            }
            if (index < 0)
            {
                Add(suite, Skip("E2E-1", "没有 selftest.pssh 块（scripts 目录=" + Storehand.Scripts.ScriptLoader.ScriptDir + "）"));
                return suite;
            }

            var before = Uids(inv, 4);
            string summary;
            bool ran = Storehand.Scripts.ScriptRuntime.RunBlock(index, out summary);
            GameItem moved = null;
            foreach (int uid in before)
            {
                if (FindByUid(inv, uid) == null)
                {
                    moved = FindByUid(back, uid);
                    if (moved != null) break;
                }
            }
            bool ok = ran && moved != null;
            Add(suite, ok
                ? Ok("E2E-1", "手动执行块 #" + index + ": " + summary)
                : No("E2E-1", "端到端失败: " + summary));
            if (moved != null)
            {
                string reason;
                new Storehand.Select.Mover().TryMove(moved, inv, out reason);
            }

            // E2E-2: fire the real ModHook event and let the dispatch path run the block.
            var beforeEvent = Uids(inv, 4);
            string fireError;
            bool fired = Storehand.Scripts.ScriptRuntime.FireEvent("going_sleep_early", out fireError);
            GameItem eventMoved = null;
            foreach (int uid in beforeEvent)
            {
                if (FindByUid(inv, uid) == null)
                {
                    eventMoved = FindByUid(back, uid);
                    if (eventMoved != null) break;
                }
            }
            Add(suite, fired && eventMoved != null
                ? Ok("E2E-2", "真实事件 going_sleep_early 触发成功")
                : No("E2E-2", "事件触发失败: fired=" + fired + " error=" + fireError
                              + " moved=" + (eventMoved != null ? eventMoved.identifier : "null")));
            if (eventMoved != null)
            {
                string reason;
                new Storehand.Select.Mover().TryMove(eventMoved, inv, out reason);
            }
            return suite;
        }

        // --------------------------------------------------------------- pour

        private static SuiteResult RunPour()
        {
            var suite = new SuiteResult { Name = "pour" };
            GameItem source;
            GameItem target;
            if (!FindLiquidPair(out source, out target))
            {
                Add(suite, Skip("P30", "没有「有水的瓶 + 空瓶」这一对样本"));
                return suite;
            }

            long sourceBefore = LiquidTotal(source);
            long targetBefore = LiquidTotal(target);
            string script = "after close_store do\n    pour `" + source.uniqueId + "` into `" + target.uniqueId + "`\nend";
            var compiled = new Storehand.Core.Lang.Compiler().Compile(script, "pour.pssh");
            if (!compiled.Success)
            {
                Add(suite, No("P30", "脚本编译失败: " + compiled.Diagnostics[0]));
                return suite;
            }

            var executor = new Storehand.Game.BlockExecutor.TestRunner(
                new Storehand.Select.Selector(),
                new Storehand.Select.Mover(),
                FieldRegistryFactory.Registry);
            var run = executor.Run(compiled.ValidBlocks()[0]);

            long sourceAfter = LiquidTotal(source);
            long targetAfter = LiquidTotal(target);
            bool ok = sourceAfter < sourceBefore && targetAfter > targetBefore;
            Add(suite, ok
                ? Ok("P30", "pour " + source.identifier + "(" + sourceBefore + "→" + sourceAfter + ") → "
                            + target.identifier + "(" + targetBefore + "→" + targetAfter + ")")
                : No("P30", "pour 无效: " + run.Stats.Summary + " 源 " + sourceBefore + "→" + sourceAfter
                            + " 目标 " + targetBefore + "→" + targetAfter
                            + " notes=" + string.Join("; ", run.Stats.Notes.ToArray())));

            if (targetAfter > targetBefore)
            {
                try { LiquidContainerHelper.TransferLiquid(source, target); }
                catch (Exception e) { ShLog.Warn("pour 还原失败: " + e.Message); }
            }
            return suite;
        }

        private static bool FindLiquidPair(out GameItem source, out GameItem target)
        {
            source = null;
            target = null;
            var selector = new Storehand.Select.Selector();
            List<GameItem> items = selector.AllLiveItemsGraph();
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG")) continue;
                long volume = LiquidTotal(item);
                long capacity = TagLong(item, "LIQUID_CONTAINER_CAPACITY");
                if (volume > 0 && source == null) source = item;
                else if (capacity > 0 && volume < capacity && target == null && !ReferenceEquals(item, source)) target = item;
                if (source != null && target != null && !ReferenceEquals(source, target)) return true;
            }
            return source != null && target != null && !ReferenceEquals(source, target);
        }

        private static long TagLong(GameItem item, string key)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null) return 0;
            TagState tag;
            if (!state.TryGetTag(key, out tag) || tag == null) return 0;
            return tag.valueInt;
        }

        private static long LiquidTotal(GameItem item)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null || state.dict == null) return 0;
            long total = 0;
            foreach (var pair in state.dict)
            {
                if (pair.Key != null && pair.Key.StartsWith("CURRENT_PART_") && pair.Value != null)
                    total += pair.Value.valueInt;
            }
            return total;
        }

        // --------------------------------------------------------------- perf

        private static SuiteResult RunPerf()
        {
            var suite = new SuiteResult { Name = "perf" };
            var selector = new Storehand.Select.Selector();

            // warm up caches once, then measure 20 full scans
            selector.AllLiveItems();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int count = 0;
            for (int i = 0; i < 20; i++) count = selector.AllLiveItems().Count;
            watch.Stop();
            double perScan = watch.Elapsed.TotalMilliseconds / 20.0;
            Add(suite, perScan < 100.0
                ? Ok("PF1", "全店扫描 " + count + " 件，平均 " + perScan.ToString("0.00") + "ms")
                : No("PF1", "全店扫描过慢: " + perScan.ToString("0.00") + "ms"));

            watch = System.Diagnostics.Stopwatch.StartNew();
            int resolved = 0;
            for (int i = 0; i < 20; i++)
            {
                var scope = selector.ResolveName(new Storehand.Core.Select.NameSpec
                {
                    Kind = Storehand.Core.Select.NameKind.Bare,
                    Text = "front"
                });
                resolved += scope.Count;
            }
            watch.Stop();
            double resolveMs = watch.Elapsed.TotalMilliseconds / 20.0;
            Add(suite, resolveMs < 100.0
                ? Ok("PF2", "front 解析平均 " + resolveMs.ToString("0.00") + "ms（" + resolved / 20 + " 个库存）")
                : No("PF2", "front 解析过慢: " + resolveMs.ToString("0.00") + "ms"));

            return suite;
        }

        // --------------------------------------------------------------- diag

        private static SuiteResult RunDiag()
        {
            var suite = new SuiteResult { Name = "diag" };
            var selector = new Storehand.Select.Selector();
            List<GameItem> items = selector.AllLiveItemsGraph();

            int notRemovable = 0;
            string sampleNotRemovable = "-";
            int liquid = 0;
            int liquidFull = 0;
            int liquidEmpty = 0;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null) continue;
                if (!item.MayRemove())
                {
                    notRemovable++;
                    if (notRemovable == 1) sampleNotRemovable = item.identifier + "#" + item.uniqueId;
                }
                if (item.IsTag("LIQUID_CONTAINER_TAG"))
                {
                    liquid++;
                    long total = LiquidTotal(item);
                    long capacity = TagLong(item, "LIQUID_CONTAINER_CAPACITY");
                    if (total > 0) liquidFull++;
                    else if (capacity > 0) liquidEmpty++;
                }
            }

            Add(suite, Ok("D1", "物品 " + items.Count + " 件；不可移除 " + notRemovable + "（例 " + sampleNotRemovable + "）"));

            int fullSlots = 0;
            string sampleFullSlot = "-";
            foreach (var pair in selector.Roots)
            {
                CollectFullSlot(pair.Value, ref fullSlots, ref sampleFullSlot, 0);
            }
            Add(suite, Ok("D2", "满的 slot 容器 " + fullSlots + " 个（例 " + sampleFullSlot + "）"));
            Add(suite, Ok("D3", "液体容器 " + liquid + " 个：有液体 " + liquidFull + "，空 " + liquidEmpty));
            Add(suite, Ok("D4", ProbeFridge()));
            return suite;
        }

        private static string ProbeFridge()
        {
            var selector = new Storehand.Select.Selector();
            List<GameItem> items = selector.AllLiveItemsGraph();
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || item.identifier != "fridge") continue;
                PixelWindow window = item.contentWindow;
                if (window == null) return "fridge#" + item.uniqueId + " contentWindow=null";
                object child = window.childElement;
                if (child == null) return "fridge#" + item.uniqueId + " child=null";
                string text = "fridge#" + item.uniqueId + " child=" + child.GetType().Name;
                GraphNodeStorage node = child as GraphNodeStorage;
                if (node != null && node.children != null)
                {
                    text += " children=" + node.children.Count;
                    for (int c = 0; c < node.children.Count && c < 6; c++)
                    {
                        GraphNodeStorage sub = node.children[c];
                        text += " [" + c + ":" + (sub == null ? "null" : sub.GetType().Name) + "]";
                    }
                }
                text += " roles=" + string.Join(",", PanelRoles(item).ToArray());
                return text;
            }
            return "no fridge";
        }

        private static void CollectFullSlot(GameInventory inventory, ref int count, ref string sample, int depth)
        {
            if (inventory == null || inventory.childItems == null || depth > 6) return;
            for (int i = 0; i < inventory.childItems.Count; i++)
            {
                GameItem item = inventory.childItems[i];
                if (item == null) continue;
                GameInventory inner = Storehand.Select.Selector.InventoryOf(item);
                if (inner != null)
                {
                    if (!(inner is GameGridInventory) && inner.childItems != null && inner.childItems.Count > 0)
                    {
                        count++;
                        if (count == 1) sample = item.identifier + "#" + item.uniqueId;
                    }
                    if (inner.childItems != null) CollectFullSlot(inner, ref count, ref sample, depth + 1);
                }
            }
        }

        private static GameItem FindNotRemovable()
        {
            var selector = new Storehand.Select.Selector();
            List<GameItem> items = selector.AllLiveItemsGraph(32, 10000);
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || item.MayRemove()) continue;
                if (item.parentInventory == null) continue;
                return item;
            }
            return null;
        }

        // --------------------------------------------------------------- days

        private static SuiteResult RunDays()
        {
            var suite = new SuiteResult { Name = "days" };
            int before = StoreStation.GetDayCounter();
            int advanced = 0;
            string lastError = null;
            for (int i = 0; i < 3; i++)
            {
                string fireError;
                Scripts.ScriptRuntime.FireEvent("going_sleep_early", out fireError);
                string dayError;
                if (!Scripts.ScriptRuntime.AdvanceDay(out dayError))
                {
                    lastError = dayError;
                    break;
                }
                advanced++;
            }
            int after = StoreStation.GetDayCounter();
            Add(suite, advanced == 3 && after >= before + 3
                ? Ok("DAY1", "连续推进 3 个游戏日: " + before + " → " + after + "（每晚触发一次睡前事件）")
                : No("DAY1", "推进失败 advanced=" + advanced + " 天 " + before + "→" + after + " err=" + lastError));
            return suite;
        }

        // --------------------------------------------------------------- soak

        // ---------------------------------------------------------------- pour R

        private static SuiteResult RunR()
        {
            var suite = new SuiteResult { Name = "r" };
            var selector = new Storehand.Select.Selector();
            var mover = new Storehand.Select.Mover();
            var executor = new Storehand.Game.BlockExecutor.TestRunner(selector, mover, FieldRegistryFactory.Registry);
            List<GameItem> items = selector.AllLiveItemsGraph();

            GameItem source = null;
            GameItem empty = null;
            GameItem full = null;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG")) continue;
                long volume = LiquidTotal(item);
                long capacity = TagLong(item, "LIQUID_CONTAINER_CAPACITY");
                if (volume > 0 && source == null) source = item;
                if (capacity > 0 && volume == 0 && empty == null) empty = item;
                if (capacity > 0 && volume >= capacity && full == null) full = item;
            }

            if (source == null || empty == null)
            {
                Add(suite, Skip("R01", "没有「有液体 + 空容器」样本"));
                Add(suite, Skip("R03", "没有满容器样本"));
                Add(suite, Skip("R04", "没有空源样本"));
                Add(suite, Skip("R05", "没有水龙头目标"));
                Add(suite, Skip("R07", "没有可放空的容器"));
                Add(suite, Skip("R12", "没有样本"));
                return suite;
            }

            long sourceBefore = LiquidTotal(source);
            long emptyBefore = LiquidTotal(empty);
            long room = TagLong(empty, "LIQUID_CONTAINER_CAPACITY") - emptyBefore;
            long expected = Math.Min(sourceBefore, room);

            string script = "pour `" + source.uniqueId + "` into `" + empty.uniqueId + "`";
            string summary;
            bool ran = RunPourScript(executor, script, out summary);
            long sourceAfter = LiquidTotal(source);
            long emptyAfter = LiquidTotal(empty);
            Add(suite, ran && sourceAfter == sourceBefore - expected && emptyAfter == emptyBefore + expected
                ? Ok("R01", "转移 " + expected + "（min(源, 目标剩余)），" + summary)
                : No("R01", "转移量不符: " + summary + " 源 " + sourceBefore + "→" + sourceAfter
                           + " 目标 " + emptyBefore + "→" + emptyAfter + " 期望 " + expected));

            // restore
            RunPourScript(executor, "pour `" + empty.uniqueId + "` into `" + source.uniqueId + "`", out summary);

            // R03: full target refuses
            if (full != null && !ReferenceEquals(full, source))
            {
                long before = LiquidTotal(source);
                long fullBefore = LiquidTotal(full);
                RunPourScript(executor, "pour `" + source.uniqueId + "` into `" + full.uniqueId + "`", out summary);
                bool ok = LiquidTotal(source) == before && LiquidTotal(full) == fullBefore;
                Add(suite, ok ? Ok("R03", "满容器被跳过") : No("R03", "满容器仍接收: " + summary));
            }
            else
            {
                Add(suite, Skip("R03", "没有满容器样本"));
            }

            // R04: empty source refuses
            long emptySourceBefore = LiquidTotal(empty);
            RunPourScript(executor, "pour `" + empty.uniqueId + "` into `" + source.uniqueId + "`", out summary);
            Add(suite, LiquidTotal(empty) == emptySourceBefore
                ? Ok("R04", "空源被跳过")
                : No("R04", "空源发生转移: " + summary));

            // R07: to drain empties the source
            RunPourScript(executor, "pour `" + source.uniqueId + "` into drain", out summary);
            bool drained = LiquidTotal(source) == 0;
            Add(suite, drained ? Ok("R07", "to drain 清空源") : No("R07", "drain 未清空: " + summary));

            // R05: faucet fills an empty container
            RunPourScript(executor, "pour faucet into `" + source.uniqueId + "`", out summary);
            long refilled = LiquidTotal(source);
            Add(suite, refilled > 0
                ? Ok("R05", "faucet 灌装 " + refilled + " 单位")
                : No("R05", "faucet 未灌装: " + summary));

            // R12: pour does not enter the queue; forget does not undo it
            long beforePour = LiquidTotal(source);
            string block = "after close_store do\n"
                           + "    pour `" + source.uniqueId + "` into `" + empty.uniqueId + "`\n"
                           + "    forget\n"
                           + "    put to back\n"
                           + "end";
            var compiled = new Storehand.Core.Lang.Compiler().Compile(block, "r12.pssh");
            if (!compiled.Success)
            {
                Add(suite, No("R12", "脚本编译失败: " + compiled.Diagnostics[0]));
            }
            else
            {
                var result = executor.Run(compiled.ValidBlocks()[0]);
                bool moved = result.Stats.Moved >= 1;
                bool poured = LiquidTotal(source) < beforePour;
                Add(suite, moved && poured
                    ? Ok("R12", "pour 独立于队列，forget 后仍生效: " + result.Stats.Summary)
                    : No("R12", "pour/队列交互异常: " + result.Stats.Summary + " poured=" + poured));
            }

            // restore what is left back to the original source
            RunPourScript(executor, "pour `" + empty.uniqueId + "` into `" + source.uniqueId + "`", out summary);

            // R02: target already holds liquid — totals stay within capacity and source shrinks
            GameItem smallFull = null;
            GameItem bigEmpty = null;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG")) continue;
                long volume = LiquidTotal(item);
                long capacity = TagLong(item, "LIQUID_CONTAINER_CAPACITY");
                if (volume > 0 && (smallFull == null || capacity < TagLong(smallFull, "LIQUID_CONTAINER_CAPACITY")))
                    smallFull = item;
                if (volume == 0 && capacity > 0 && (bigEmpty == null || capacity > TagLong(bigEmpty, "LIQUID_CONTAINER_CAPACITY")))
                    bigEmpty = item;
            }

            if (smallFull != null && bigEmpty != null && !ReferenceEquals(smallFull, bigEmpty)
                && LiquidTotal(source) > 0)
            {
                RunPourScript(executor, "pour `" + smallFull.uniqueId + "` into `" + bigEmpty.uniqueId + "`", out summary);
                long bigCapacity = TagLong(bigEmpty, "LIQUID_CONTAINER_CAPACITY");
                long bigBefore = LiquidTotal(bigEmpty);
                long sourceBeforeR02 = LiquidTotal(source);
                RunPourScript(executor, "pour `" + source.uniqueId + "` into `" + bigEmpty.uniqueId + "`", out summary);
                long bigAfter = LiquidTotal(bigEmpty);
                bool ok = bigAfter <= bigCapacity && bigAfter >= bigBefore
                          && LiquidTotal(source) <= sourceBeforeR02;
                Add(suite, ok
                    ? Ok("R02", "目标已有液体时叠加: " + bigBefore + "→" + bigAfter + "/" + bigCapacity)
                    : No("R02", "叠加异常: " + bigBefore + "→" + bigAfter + "/" + bigCapacity + " " + summary));
                RunPourScript(executor, "pour `" + bigEmpty.uniqueId + "` into `" + smallFull.uniqueId + "`", out summary);
            }
            else
            {
                Add(suite, Skip("R02", "没有可用的满/空液体容器对"));
            }

            // R08: illegal faucet/drain combinations must fail at compile time
            string[] illegal =
            {
                "pour faucet into drain",
                "pour drain into `" + source.uniqueId + "`",
                "pour `" + source.uniqueId + "` into faucet",
                "pour `" + source.uniqueId + "` into `" + source.uniqueId + "`"
            };
            int rejected = 0;
            for (int i = 0; i < illegal.Length; i++)
            {
                string scriptBody = "after close_store do\n    " + illegal[i] + "\nend";
                if (!new Storehand.Core.Lang.Compiler().Compile(scriptBody, "illegal.pssh").Success) rejected++;
            }
            Add(suite, rejected == illegal.Length
                ? Ok("R08", "4 种非法 pour 组合都被加载期拒绝")
                : No("R08", "有 " + (illegal.Length - rejected) + " 种非法组合未被拒绝"));

            // R09: a non-liquid container as target is skipped
            if (LiquidTotal(source) == 0) RunPourScript(executor, "pour faucet into `" + source.uniqueId + "`", out summary);
            GameItem nonLiquid = null;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item != null && !item.IsTag("LIQUID_CONTAINER_TAG") && !string.IsNullOrEmpty(item.identifier))
                {
                    nonLiquid = item;
                    break;
                }
            }
            if (nonLiquid != null && LiquidTotal(source) > 0)
            {
                long before = LiquidTotal(source);
                RunPourScript(executor, "pour `" + source.uniqueId + "` into `" + nonLiquid.uniqueId + "`", out summary);
                Add(suite, LiquidTotal(source) == before
                    ? Ok("R09", "非液体容器被跳过: " + nonLiquid.identifier)
                    : No("R09", "非液体容器发生了转移: " + summary));
            }
            else
            {
                Add(suite, Skip("R09", "没有非液体容器样本"));
            }

            // R10: volume literals in `with` conditions (2L = 2,000,000 units)
            if (LiquidTotal(source) == 0) RunPourScript(executor, "pour faucet into `" + source.uniqueId + "`", out summary);
            if (LiquidTotal(source) > 0)
            {
                long before = LiquidTotal(source);
                string body = "pour `" + source.uniqueId + "` where liquid >= 2L into `" + empty.uniqueId + "`";
                RunPourScript(executor, body, out summary);
                bool moved = LiquidTotal(source) < before;
                Add(suite, moved
                    ? Ok("R10", "2L 条件命中并转移: " + summary)
                    : No("R10", "2L 条件未命中: " + summary + " 源 " + before + "→" + LiquidTotal(source)));
                RunPourScript(executor, "pour `" + empty.uniqueId + "` into `" + source.uniqueId + "`", out summary);
            }
            else
            {
                Add(suite, Skip("R10", "源没有液体"));
            }

            Add(suite, Skip("R06", "需要升级未解锁状态，当前存档已解锁水龙头"));
            return suite;
        }

        private static bool RunPourScript(Storehand.Game.BlockExecutor.TestRunner executor, string body, out string summary)
        {
            summary = "";
            string source = "after close_store do\n    " + body + "\nend";
            var compiled = new Storehand.Core.Lang.Compiler().Compile(source, "r.pssh");
            if (!compiled.Success)
            {
                summary = "编译失败: " + compiled.Diagnostics[0];
                return false;
            }
            var result = executor.Run(compiled.ValidBlocks()[0]);
            summary = result.Stats.Summary;
            return !result.Skipped;
        }

        // ---------------------------------------------------------------- menu

        private static SuiteResult RunMenu()
        {
            var suite = new SuiteResult { Name = "menu" };

            // MENU1: name validation
            int validOk = 0;
            validOk += ScriptStore.IsValidName("日常", out _) ? 1 : 0;
            validOk += ScriptStore.IsValidName("a.b", out _) ? 1 : 0;
            int rejected = 0;
            rejected += !ScriptStore.IsValidName("a/b", out _) ? 1 : 0;
            rejected += !ScriptStore.IsValidName("..", out _) ? 1 : 0;
            rejected += !ScriptStore.IsValidName(".hidden", out _) ? 1 : 0;
            rejected += !ScriptStore.IsValidName("con", out _) ? 1 : 0;
            rejected += !ScriptStore.IsValidName("", out _) ? 1 : 0;
            Add(suite, validOk == 2 && rejected == 5
                ? Ok("MENU1", "名称校验: 接受 2，拒绝 5")
                : No("MENU1", "名称校验异常: 接受 " + validOk + "，拒绝 " + rejected));

            // MENU2: key binding is registered and has a display name
            Storehand.Menu.KeyBindHook.EnsureRegistered();
            KeyBindHelper.Binding binding = KeyBindHelper.Find(Storehand.Menu.KeyBindHook.Id);
            string keyName = Storehand.Menu.KeyBindHook.CurrentKeyName();
            Add(suite, binding != null && !string.IsNullOrEmpty(keyName)
                ? Ok("MENU2", "快捷键已注册: " + keyName)
                : No("MENU2", "快捷键未注册"));

            int slot = ScriptStore.CurrentSlot();
            if (slot < 0)
            {
                Add(suite, Skip("MENU3", "没有存档，无法测试存档侧存储"));
                Add(suite, Skip("MENU4", "没有存档"));
                Add(suite, Skip("MENU5", "没有存档"));
                return suite;
            }

            string nameA = "_menu_selftest_a";
            string nameB = "_menu_selftest_b";
            string nameC = nameA + "b";
            try
            {
                ScriptStore.Delete(nameA);
                ScriptStore.Delete(nameB);
                ScriptStore.Delete(nameC);

                // MENU3: write/read/list/delete with BOM stripping
                string contentA = "\uFEFFafter test do\n    forget\nend\n";
                bool wrote = ScriptStore.Write(nameA, contentA);
                bool exists = ScriptStore.Exists(nameA);
                string read = ScriptStore.Read(nameA);
                bool listed = ScriptStore.ListScriptNames().Contains(nameA);
                bool bomStripped = read != null && read.Length > 0 && read[0] != '\uFEFF' && read.Contains("after test");
                bool deleted = ScriptStore.Delete(nameA) && !ScriptStore.Exists(nameA);
                Add(suite, wrote && exists && listed && bomStripped && deleted
                    ? Ok("MENU3", "存档侧写入/读取/删除 + BOM 剥离")
                    : No("MENU3", "存储异常: wrote=" + wrote + " exists=" + exists + " listed=" + listed
                                  + " bom=" + bomStripped + " deleted=" + deleted));

                // MENU4: test event is scoped to the named script and runs every test block once
                ScriptStore.Write(nameA, "before test do\n    forget\nend\nafter test do\n    forget\nend\n");
                ScriptStore.Write(nameB, "on test do\n    forget\nend\n");
                ScriptRuntime.Reload(out _);
                int movedA = ScriptRuntime.TriggerTestEvent(nameA);
                int blocksA = ScriptRuntime.LastTestBlockCount;
                int movedB = ScriptRuntime.TriggerTestEvent(nameB);
                int blocksB = ScriptRuntime.LastTestBlockCount;
                Add(suite, blocksA == 2 && blocksB == 1
                    ? Ok("MENU4", "test 按脚本过滤: A=" + blocksA + " 块, B=" + blocksB + " 块")
                    : No("MENU4", "test 过滤异常: A=" + blocksA + " 块 (moved " + movedA + "), B="
                                  + blocksB + " 块 (moved " + movedB + ")"));

                // MENU5: compile error blocks the test and is reported
                ScriptStore.Write(nameC, "after test do\n    take * from\nend\n");
                ScriptRuntime.Reload(out List<Storehand.Core.Lang.CompileResult> results);
                bool hasError = false;
                for (int i = 0; i < results.Count; i++)
                {
                    if (results[i].File == null || results[i].File.Path == null) continue;
                    if (!ScriptRuntime.MatchesFile(results[i], nameC)) continue;
                    if (!results[i].Success) hasError = true;
                }
                ScriptRuntime.TriggerTestEvent(nameA);
                Add(suite, !results.Exists(r => ScriptRuntime.MatchesFile(r, nameA) && !r.Success) &&
                    ScriptRuntime.LastTestBlockCount == 2 ? Ok("MENU_PREFIX", "a / ab.pssh") : No("MENU_PREFIX", "prefix"));
                int movedC = ScriptRuntime.TriggerTestEvent(nameC);
                int blocksC = ScriptRuntime.LastTestBlockCount;
                Add(suite, hasError && blocksC == 0
                    ? Ok("MENU5", "编译错误被识别且不触发测试")
                    : No("MENU5", "错误处理异常: error=" + hasError + " blocks=" + blocksC + " moved=" + movedC));

                // MENU6: window placement roundtrip + off-screen clamping
                float oldX;
                float oldY;
                bool hadPlacement = Storehand.Menu.WindowPlacement.TryLoad(out oldX, out oldY);
                Storehand.Menu.WindowPlacement.Save(-5000f, -5000f);
                float newX;
                float newY;
                bool reloaded = Storehand.Menu.WindowPlacement.TryLoad(out newX, out newY);
                Vector2 clamped = Storehand.Menu.WindowPlacement.Clamp(newX, newY, 600f, 30f);
                bool visible = reloaded
                               && clamped.x > -600f && clamped.x <= Screen.width
                               && clamped.y >= 0f && clamped.y <= Screen.height;
                if (hadPlacement) Storehand.Menu.WindowPlacement.Save(oldX, oldY);
                else Storehand.Menu.WindowPlacement.Save((Screen.width - 600f) * 0.5f, (Screen.height - 400f) * 0.5f);
                Add(suite, visible
                    ? Ok("MENU6", "位置持久化 + 越界夹回: (" + clamped.x + "," + clamped.y + ")")
                    : No("MENU6", "位置异常: reloaded=" + reloaded + " (" + newX + "," + newY + ")"));

                // MENU7: window state machine opens/closes without GUI
                var probe = new Storehand.Menu.ScriptMenuWindow();
                probe.Open();
                bool opened = probe.IsOpen;
                Add(suite, probe.ProbeDialogs(nameA, nameC)
                    ? Ok("MENU_DIALOG", "test filter, error, create, delete, diagnostics and escape")
                    : No("MENU_DIALOG", "dialog state"));
                ScriptStore.Write(nameC, "on test do forget end\non test do take 1 per from memory end");
                ScriptRuntime.Reload(out var perResults);
                ScriptRuntime.TriggerTestEvent(nameC);
                Add(suite, ScriptRuntime.LastTestBlockCount == 0 &&
                    perResults.Exists(r => ScriptRuntime.MatchesFile(r, nameC) && !r.Success)
                    ? Ok("MENU_PER", "per blocks the whole file") : No("MENU_PER", "per loaded"));
                probe.AttemptClose();
                bool closed = !probe.IsOpen;
                Add(suite, opened && closed
                    ? Ok("MENU7", "窗口打开/关闭状态机")
                    : No("MENU7", "状态机异常: opened=" + opened + " closed=" + closed));
            }
            finally
            {
                ScriptStore.Delete(nameA);
                ScriptStore.Delete(nameB);
                ScriptStore.Delete(nameC);
                ScriptRuntime.Reload(out _);
            }
            return suite;
        }

        // ---------------------------------------------------------------- I

        private static SuiteResult RunI()
        {
            EnsureInventoryItems(4);
            var suite = new SuiteResult { Name = "i" };

            // I01: every example script loads with 0 errors
            List<Storehand.Core.Lang.CompileResult> results = Storehand.Scripts.ScriptLoader.CheckAll();
            int okScripts = 0;
            for (int i = 0; i < results.Count; i++) if (results[i].Success) okScripts++;
            Add(suite, results.Count > 0 && okScripts == results.Count
                ? Ok("I01", "示例脚本全部加载: " + okScripts + "/" + results.Count)
                : No("I01", "脚本加载失败: " + okScripts + "/" + results.Count));

            // I03: a put that lands nowhere keeps the queue for the next put
            EmporiumEntry entry = EmporiumEntry.Instance;
            GameInventory inv = entry != null ? entry.invElement : null;
            GameInventory back = entry != null ? entry.backInvinvElement : null;
            GameItem sample = inv != null ? FindMovableItem(inv, 4) : null;
            GameItem nonContainer = null;
            List<GameItem> all = new Storehand.Select.Selector().AllLiveItemsGraph();
            for (int i = 0; i < all.Count; i++)
            {
                GameItem item = all[i];
                if (item != null && Storehand.Select.Selector.InventoryOf(item) == null) { nonContainer = item; break; }
            }

            if (sample == null || back == null || nonContainer == null)
            {
                Add(suite, Skip("I03", "缺少小件/后仓/非容器目标"));
            }
            else
            {
                var selector = new Storehand.Select.Selector();
                var executor = new Storehand.Game.BlockExecutor.TestRunner(selector, new Storehand.Select.Mover(), FieldRegistryFactory.Registry);
                int sampleUid = sample.uniqueId;
                string script = "after close_store do\n"
                                + "    take 1 * where size <= 4 from inv\n"
                                + "    put to `" + nonContainer.uniqueId + "`\n"
                                + "    put to back\n"
                                + "end";
                var compiled = new Storehand.Core.Lang.Compiler().Compile(script, "i03.pssh");
                if (!compiled.Success)
                {
                    Add(suite, No("I03", "脚本编译失败: " + compiled.Diagnostics[0]));
                }
                else
                {
                    var result = executor.Run(compiled.ValidBlocks()[0]);
                    GameItem moved = FindByUid(back, sampleUid);
                    Add(suite, result.Stats.Moved >= 1 && moved != null
                        ? Ok("I03", "落空 put 保留队列、下一次 put 兜底: " + result.Stats.Summary)
                        : No("I03", "队列陷阱未按预期: " + result.Stats.Summary));
                    if (moved != null) { string reason; new Storehand.Select.Mover().TryMove(moved, inv, out reason); }
                }
            }
            // I06: one broken block does not take down the good one
            const string mixed = "after close_store do\n take 1 * from inv\nend\n"
                                 + "after close_store do\n totally bogus tokens\nend";
            var mixedResult = new Storehand.Core.Lang.Compiler().Compile(mixed, "mixed.pssh");
            Add(suite, !mixedResult.Success && mixedResult.ValidBlocks().Count == 1
                ? Ok("I06", "坏块隔离: 1 个有效块 + " + mixedResult.Diagnostics.Count + " 条诊断")
                : No("I06", "坏块隔离失败: success=" + mixedResult.Success + " valid=" + mixedResult.ValidBlocks().Count));

            // I08: hot reload keeps a stable block set
            int first = Storehand.Scripts.ScriptRuntime.Load();
            int second = Storehand.Scripts.ScriptRuntime.Load();
            Add(suite, first > 0 && first == second
                ? Ok("I08", "reload 稳定: " + first + " 块")
                : No("I08", "reload 不稳定: " + first + " → " + second));

            // I05: within one file, blocks are dispatched in line order
            List<string> descriptions = Storehand.Scripts.ScriptRuntime.DescribeBlocks();
            int dailyBlocks = 0;
            int lastLine = -1;
            bool ordered = true;
            const string marker = "daily.pssh:";
            for (int i = 0; i < descriptions.Count; i++)
            {
                string text = descriptions[i];
                int idx = text.IndexOf(marker, StringComparison.Ordinal);
                if (idx < 0) continue;
                string rest = text.Substring(idx + marker.Length);
                int digits = 0;
                while (digits < rest.Length && char.IsDigit(rest[digits])) digits++;
                int line;
                if (digits == 0 || !int.TryParse(rest.Substring(0, digits), out line)) continue;
                if (line < lastLine) ordered = false;
                lastLine = line;
                dailyBlocks++;
            }
            Add(suite, dailyBlocks >= 5 && ordered
                ? Ok("I05", "daily.pssh 块按行号顺序: " + dailyBlocks + " 块")
                : No("I05", "块顺序异常: daily=" + dailyBlocks + " ordered=" + ordered));

            // I10: take … to moves directly, without touching memory
            GameItem sample10 = inv != null ? FindMovableItem(inv, 4) : null;
            if (sample10 != null && back != null)
            {
                int uid10 = sample10.uniqueId;
                var compiled10 = new Storehand.Core.Lang.Compiler().Compile(
                    "on test do\n take `" + uid10 + "` from inv to back\nend", "i10.pssh");
                var ex10 = new Storehand.Game.BlockExecutor.TestRunner(
                    new Storehand.Select.Selector(), new Storehand.Select.Mover(), FieldRegistryFactory.Registry);
                var run10 = ex10.Run(compiled10.ValidBlocks()[0]);
                GameItem moved10 = FindByUid(back, uid10);
                Add(suite, run10.Stats.Moved >= 1 && moved10 != null
                    ? Ok("I10", "take … to 直搬: " + run10.Stats.Summary)
                    : No("I10", "直搬失败: " + run10.Stats.Summary));
                if (moved10 != null) { string reason; new Storehand.Select.Mover().TryMove(moved10, inv, out reason); }
            }
            else
            {
                Add(suite, Skip("I10", "没有随身小件"));
            }

            // I11: within supplies the default source
            if (back != null)
            {
                var compiled11 = new Storehand.Core.Lang.Compiler().Compile(
                    "on test do\n within back do\n take 1 * where size <= 4\n end\nend", "i11.pssh");
                var ex11 = new Storehand.Game.BlockExecutor.TestRunner(
                    new Storehand.Select.Selector(), new Storehand.Select.Mover(), FieldRegistryFactory.Registry);
                var run11 = ex11.Run(compiled11.ValidBlocks()[0]);
                Add(suite, run11.Stats.Taken >= 1
                    ? Ok("I11", "within 默认来源命中: " + run11.Stats.Summary)
                    : No("I11", "within 未命中: " + run11.Stats.Summary));
            }
            else
            {
                Add(suite, Skip("I11", "没有后仓"));
            }

            // I12: pin on/off flips the native pinned state
            GameItem sample12 = inv != null ? FindMovableItem(inv, 4) : null;
            if (sample12 != null)
            {
                int uid12 = sample12.uniqueId;
                var pinOn = new Storehand.Core.Lang.Compiler().Compile(
                    "on test do\n pin `" + uid12 + "` from inv on\nend", "i12on.pssh");
                new Storehand.Game.BlockExecutor.TestRunner(
                    new Storehand.Select.Selector(), new Storehand.Select.Mover(), FieldRegistryFactory.Registry)
                    .Run(pinOn.ValidBlocks()[0]);
                bool pinned = ItemPinHelper.IsPinned(sample12);
                var pinOff = new Storehand.Core.Lang.Compiler().Compile(
                    "on test do\n pin `" + uid12 + "` from inv off\nend", "i12off.pssh");
                new Storehand.Game.BlockExecutor.TestRunner(
                    new Storehand.Select.Selector(), new Storehand.Select.Mover(), FieldRegistryFactory.Registry)
                    .Run(pinOff.ValidBlocks()[0]);
                bool unpinned = !ItemPinHelper.IsPinned(sample12);
                Add(suite, pinned && unpinned
                    ? Ok("I12", "pin on/off 生效")
                    : No("I12", "pin 状态异常: on=" + pinned + " off=" + unpinned));
            }
            else
            {
                Add(suite, Skip("I12", "没有随身小件"));
            }

            // I13: the MOD-dispatched test event reaches its block
            int reloaded = Storehand.Scripts.ScriptRuntime.Load();
            int testMoved = Storehand.Scripts.ScriptRuntime.HandleEvent("test");
            Add(suite, reloaded > 0 && testMoved >= 1
                ? Ok("I13", "test 事件分派: moved=" + testMoved)
                : No("I13", "test 事件未分派: blocked=" + reloaded + " moved=" + testMoved));

            // I14–I17: item verbs reach the native calls (skip when no suitable object exists)
            string verbRoot;
            GameItem toggleItem = FindFirstItem(delegate (GameItem i) { return i.MayToggleSlotItem() && i.CanToggleSlotItem(); }, out verbRoot);
            if (toggleItem != null)
            {
                string toggleScript = "on test do\n toggle `" + toggleItem.uniqueId + "` from " + verbRoot + "\nend";
                var toggleRun = RunInline(toggleScript, "i14.pssh");
                Add(suite, toggleRun.Stats.SkippedStatements == 0
                    ? Ok("I14", "toggle 调用成功: " + toggleItem.identifier)
                    : No("I14", "toggle 被跳过: " + toggleItem.identifier));
                RunInline(toggleScript, "i14b.pssh");
            }
            else
            {
                Add(suite, Skip("I14", "没有可切换的机器"));
            }

            GameItem activateItem = FindFirstItem(delegate (GameItem i) { return i.MayActivateSlotItem() && i.CanActivateSlotItem(); }, out verbRoot);
            if (activateItem != null)
            {
                var activateRun = RunInline("on test do\n activate `" + activateItem.uniqueId + "` from " + verbRoot + "\nend", "i15.pssh");
                Add(suite, activateRun.Stats.SkippedStatements == 0
                    ? Ok("I15", "activate 调用成功: " + activateItem.identifier)
                    : No("I15", "activate 被跳过: " + activateItem.identifier));
            }
            else
            {
                Add(suite, Skip("I15", "没有可激活的物品"));
            }

            GameItem unloadItem = FindFirstItem(delegate (GameItem i) { return HasChildren(i); }, out verbRoot);
            if (unloadItem != null)
            {
                var unloadRun = RunInline("on test do\n unload `" + unloadItem.uniqueId + "` from " + verbRoot + "\nend", "i16.pssh");
                Add(suite, unloadRun.Stats.SkippedStatements == 0
                    ? Ok("I16", "unload 调用成功: " + unloadItem.identifier)
                    : No("I16", "unload 被跳过: " + unloadItem.identifier));
            }
            else
            {
                Add(suite, Skip("I16", "没有带内容的容器"));
            }

            GameItem useSource;
            GameItem useTarget;
            string useSourceRoot;
            string useTargetRoot;
            if (FindUsePair(out useSource, out useSourceRoot, out useTarget, out useTargetRoot))
            {
                string useScript = "on test do\n use `" + useSource.uniqueId + "` from " + useSourceRoot
                                   + " on `" + useTarget.uniqueId + "` from " + useTargetRoot + "\nend";
                var useRun = RunInline(useScript, "i17.pssh");
                Add(suite, useRun.Stats.SkippedStatements == 0
                    ? Ok("I17", "use … on 调用成功: " + useSource.identifier + " → " + useTarget.identifier)
                    : No("I17", "use 被跳过: " + useSource.identifier));
            }
            else
            {
                Add(suite, Skip("I17", "没有可作用的物品对"));
            }

            // I18: `cell X Y` places the item at the requested grid cell
            GameItem cellItem = inv != null ? FindMovableItem(inv, 4) : null;
            if (cellItem == null || back == null)
            {
                Add(suite, Skip("I18", "随身没有小件"));
            }
            else
            {
                int cellUid = cellItem.uniqueId;
                var cellRun = RunInline("on test do\n take `" + cellUid + "` from inv to back:cell(2 0)\nend", "i18.pssh");
                GameItem cellMoved = FindByUid(back, cellUid);
                GridShape cellShape = cellMoved != null ? (cellMoved.modifiedShape ?? cellMoved.shape) : null;
                bool atCell = cellRun.Stats.Moved >= 1 && cellShape != null && cellShape.minX == 2 && cellShape.minY == 0;
                Add(suite, atCell
                    ? Ok("I18", "cell 2 0 落位生效: " + cellRun.Stats.Summary)
                    : No("I18", "cell 落位失败: " + cellRun.Stats.Summary
                                + (cellShape != null ? " at=" + cellShape.minX + "," + cellShape.minY : " no item")));
                if (cellMoved != null)
                {
                    string cellReason;
                    new Storehand.Select.Mover().TryMove(cellMoved, inv, out cellReason);
                }
            }

            // I07: a runtime exception disables only that block
            int activeBefore = Storehand.Scripts.ScriptRuntime.ActiveBlockCount;
            int disabledBefore = Storehand.Scripts.ScriptRuntime.DisabledCount;
            bool disabled = false;
            List<string> faultTargets = Storehand.Scripts.ScriptRuntime.DescribeBlocks();
            for (int i = 0; i < faultTargets.Count; i++)
            {
                if (Storehand.Scripts.ScriptRuntime.SimulateFailure(i)) { disabled = true; break; }
            }
            Add(suite, disabled
                       && Storehand.Scripts.ScriptRuntime.DisabledCount == disabledBefore + 1
                       && Storehand.Scripts.ScriptRuntime.ActiveBlockCount == activeBefore - 1
                ? Ok("I07", "异常块被禁用，其余 " + Storehand.Scripts.ScriptRuntime.ActiveBlockCount + " 块仍在")
                : No("I07", "禁用机制未生效: disabled=" + disabled
                            + " count=" + Storehand.Scripts.ScriptRuntime.DisabledCount
                            + " active=" + Storehand.Scripts.ScriptRuntime.ActiveBlockCount));

            // I09: after a day transition events still dispatch to the remaining blocks
            int day = StoreStation.GetDayCounter();
            string fireError;
            bool fired = Storehand.Scripts.ScriptRuntime.FireEvent("going_sleep_early", out fireError);
            Add(suite, day > 0 && fired && Storehand.Scripts.ScriptRuntime.ActiveBlockCount > 0
                ? Ok("I09", "第 " + day + " 天，日切后事件仍可分派（活跃块 "
                            + Storehand.Scripts.ScriptRuntime.ActiveBlockCount + "）")
                : No("I09", "日切后分派失败: day=" + day + " fired=" + fired + " err=" + fireError));

            return suite;
        }

        private static SuiteResult RunSoak()
        {
            var suite = new SuiteResult { Name = "soak" };
            long memoryBefore = GC.GetTotalMemory(false);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int fired = 0;
            int errors = 0;
            string lastError = null;

            for (int i = 0; i < 100; i++)
            {
                string error;
                if (Scripts.ScriptRuntime.FireEvent("going_sleep_early", out error)) fired++;
                else { errors++; lastError = error; }
            }

            // X07: reload between events; in-flight blocks are synchronous, new triggers use new AST.
            int blocks = Scripts.ScriptRuntime.Load();

            for (int i = 0; i < 100; i++)
            {
                string error;
                if (Scripts.ScriptRuntime.FireEvent("going_sleep_early", out error)) fired++;
                else { errors++; lastError = error; }
            }

            watch.Stop();
            long memoryAfter = GC.GetTotalMemory(false);
            long deltaKb = (memoryAfter - memoryBefore) / 1024;
            Add(suite, errors == 0
                ? Ok("SO1", "200 次事件（中途 reload 为 " + blocks + " 块），耗时 " + watch.ElapsedMilliseconds
                            + "ms，内存 " + deltaKb + "KB")
                : No("SO1", "触发失败 " + errors + " 次，最后错误: " + lastError));
            return suite;
        }

        // ------------------------------------------------------------ helpers
        private static GameItem FindFullContainer(out GameInventory full)
        {
            full = null;
            var selector = new Storehand.Select.Selector();
            List<GameItem> items = selector.AllLiveItemsGraph();
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null) continue;
                GameInventory inventory = Storehand.Select.Selector.InventoryOf(item);
                var grid = inventory as GameGridInventory;
                if (grid == null || grid.inventoryShape == null) continue;
                GridShape shape = grid.inventoryShape;
                int area = shape.width * shape.height;
                if (area <= 0) continue;
                int used = 0;
                if (inventory.childItems != null)
                {
                    for (int c = 0; c < inventory.childItems.Count; c++)
                    {
                        GameItem child = inventory.childItems[c];
                        if (child != null) used += child.GetItemSize();
                    }
                }
                if (used >= area)
                {
                    full = inventory;
                    return item;
                }
            }
            return null;
        }


        private static GameItem FindItem()
        {
            try
            {
                GameInventory inv = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.invElement : null;
                if (inv != null && inv.childItems != null && inv.childItems.Count > 0) return inv.childItems[0];
                GameInventory back = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.backInvinvElement : null;
                if (back != null && back.childItems != null && back.childItems.Count > 0) return back.childItems[0];
            }
            catch (Exception e)
            {
                ShLog.Warn("FindItem: " + e.Message);
            }
            return null;
        }

        private static GameItem FindContainerItem()
        {
            try
            {
                GameInventory inv = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.invElement : null;
                if (inv == null || inv.childItems == null) return null;
                for (int i = 0; i < inv.childItems.Count && i < 200; i++)
                {
                    GameItem candidate = inv.childItems[i];
                    if (candidate != null && Storehand.Select.Selector.PanesOf(candidate, null).Count == 1) return candidate;
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("FindContainerItem: " + e.Message);
            }
            return null;
        }

        private static GameItem FindLiquidItem()
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return null;
            GameInventory[] roots =
            {
                entry.invElement,
                entry.backInvinvElement,
                entry.frontInvinvElement,
                entry.showcaseElement,
                entry.backInvinvElementCounter,
                entry.hiddenElement,
                entry.trashcanInvElement
            };
            foreach (GameInventory inv in roots)
            {
                if (inv == null || inv.childItems == null) continue;
                for (int i = 0; i < inv.childItems.Count && i < 400; i++)
                {
                    GameItem candidate = inv.childItems[i];
                    if (candidate != null && candidate.IsTag("LIQUID_CONTAINER_TAG")) return candidate;
                }
            }
            return null;
        }

        private static int Count(FieldValue value)
        {
            return value.Receiver is IReadOnlyCollection<string> entries ? entries.Count : -1;
        }

        private static string Missing(FieldRegistry registry, QueryTarget ctx, params string[] fields)
        {
            var missing = new List<string>();
            foreach (string field in fields)
            {
                FieldValue ignored;
                if (!registry.TryGet(in ctx, field, out ignored)) missing.Add(field);
            }
            return string.Join(",", missing.ToArray());
        }

        private static Check Ok(string id, string detail)
        {
            return new Check { Id = id, Ok = true, Detail = detail };
        }

        private static Check No(string id, string detail)
        {
            return new Check { Id = id, Ok = false, Detail = detail };
        }

        private static Check Skip(string id, string detail)
        {
            return new Check { Id = id, Ok = false, Skipped = true, Detail = detail };
        }

        private static void Add(SuiteResult suite, Check check)
        {
            suite.Cases.Add(check);
            if (check.Skipped) suite.Skipped++;
            else if (check.Ok) suite.Passed++;
            else suite.Failed++;
        }

        // -------------------------------------------------------------- report

        private static string WriteReport(List<SuiteResult> suites)
        {
            string reportDir = Paths.ResolveReportDir();
            string reportPath = "";
            try
            {
                System.IO.Directory.CreateDirectory(reportDir);
                string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                reportPath = System.IO.Path.Combine(reportDir, "run-" + stamp + ".json");
                string json = BuildJson(suites, reportPath);
                System.IO.File.WriteAllText(reportPath, json, new UTF8Encoding(false));
                System.IO.File.WriteAllText(System.IO.Path.Combine(reportDir, "latest.json"), json, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                ShLog.Error("write report", e);
            }

            ConsumeRequest();
            return reportPath;
        }

        private static string BuildJson(List<SuiteResult> suites, string reportPath)
        {
            int passed = 0, failed = 0, skipped = 0;
            foreach (var s in suites) { passed += s.Passed; failed += s.Failed; skipped += s.Skipped; }

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"schema\": 1,\n");
            sb.Append("  \"mod\": \"storehand\",\n");
            sb.Append("  \"modVersion\": \"").Append(JsonText.Escape(Storehand.Core.BuildInfo.Version)).Append("\",\n");
            sb.Append("  \"gameVersion\": \"").Append(JsonText.Escape(Application.version)).Append("\",\n");
            sb.Append("  \"startedAt\": \"").Append(JsonText.Escape(DateTime.Now.ToString("o"))).Append("\",\n");
            sb.Append("  \"report\": \"").Append(JsonText.Escape(reportPath)).Append("\",\n");
            sb.Append("  \"passed\": ").Append(passed).Append(",\n");
            sb.Append("  \"failed\": ").Append(failed).Append(",\n");
            sb.Append("  \"skipped\": ").Append(skipped).Append(",\n");
            sb.Append("  \"suites\": [\n");
            for (int i = 0; i < suites.Count; i++)
            {
                SuiteResult s = suites[i];
                sb.Append("    {\n");
                sb.Append("      \"name\": \"").Append(JsonText.Escape(s.Name)).Append("\",\n");
                sb.Append("      \"passed\": ").Append(s.Passed).Append(",\n");
                sb.Append("      \"failed\": ").Append(s.Failed).Append(",\n");
                sb.Append("      \"skipped\": ").Append(s.Skipped).Append(",\n");
                sb.Append("      \"cases\": [\n");
                for (int j = 0; j < s.Cases.Count; j++)
                {
                    Check c = s.Cases[j];
                    sb.Append("        { \"id\": \"").Append(JsonText.Escape(c.Id))
                      .Append("\", \"ok\": ").Append(c.Ok ? "true" : "false")
                      .Append(", \"skipped\": ").Append(c.Skipped ? "true" : "false")
                      .Append(", \"detail\": \"").Append(JsonText.Escape(c.Detail)).Append("\" }");
                    if (j < s.Cases.Count - 1) sb.Append(",");
                    sb.Append("\n");
                }
                sb.Append("      ]\n    }");
                if (i < suites.Count - 1) sb.Append(",");
                sb.Append("\n");
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        private static void ConsumeRequest()
        {
            try
            {
                if (!System.IO.File.Exists(Paths.RequestPath)) return;
                if (System.IO.File.Exists(Paths.DonePath)) System.IO.File.Delete(Paths.DonePath);
                System.IO.File.Move(Paths.RequestPath, Paths.DonePath);
            }
            catch (Exception e)
            {
                ShLog.Warn("consume request failed: " + e.Message);
            }
        }

        internal static bool WorldReady()
        {
            try { return EmporiumEntry.Instance != null; } catch { return false; }
        }
    }
}
#endif
