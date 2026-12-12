using System;
using System.Collections.Generic;
using Storehand.Core.Exec;
using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Tests
{
    internal sealed class FakeItem : IItemHandle
    {
        public int Uid;
        public string Id;
        public string Name;
        public bool Alive = true;

        public int UidValue
        {
            get { return Uid; }
        }

        int IItemHandle.Uid
        {
            get { return Uid; }
        }

        public bool IsAlive
        {
            get { return Alive; }
        }
    }

    internal sealed class FakeContainer : IContainerHandle
    {
        public string Key;
        public readonly List<IItemHandle> Items = new List<IItemHandle>();
        public int Capacity = 9999;

        public string KeyValue
        {
            get { return Key; }
        }

        string IContainerHandle.Key
        {
            get { return Key; }
        }

        IReadOnlyList<IItemHandle> IContainerHandle.Items
        {
            get { return Items; }
        }
    }

    /// <summary>Fake world: containers of items, a capacity-limited mover and a move log.</summary>
    internal sealed class FakeWorld : IExecutorWorld
    {
        public readonly Dictionary<string, FakeContainer> Containers = new Dictionary<string, FakeContainer>(StringComparer.Ordinal);
        public readonly List<int> MoveOrder = new List<int>();
        public readonly List<string> Logs = new List<string>();
        public bool WhenValue = true;
        public bool ThrowOnResolveTargets;
        public Action OnBeforePut;
        public readonly Dictionary<string, FakeItem> Items = new Dictionary<string, FakeItem>(StringComparer.Ordinal);

        public FakeContainer Container(string key)
        {
            FakeContainer container;
            if (!Containers.TryGetValue(key, out container))
            {
                container = new FakeContainer { Key = key };
                Containers[key] = container;
            }
            return container;
        }

        public FakeItem Item(int uid, string id, string name, string containerKey)
        {
            var item = new FakeItem { Uid = uid, Id = id, Name = name };
            Container(containerKey).Items.Add(item);
            Items[uid.ToString()] = item;
            return item;
        }

        public List<IItemHandle> ResolveSourceItems(AddressSpec address, Cond with)
        {
            var result = new List<IItemHandle>();
            string key = address != null && address.Name != null ? address.Name.Text : null;
            FakeContainer container;
            if (key == null || !Containers.TryGetValue(key, out container)) return result;
            result.AddRange(container.Items);
            return result;
        }

        public List<IContainerHandle> ResolveTargets(AddressSpec[] addresses, Cond with)
        {
            if (ThrowOnResolveTargets) throw new InvalidOperationException("boom");
            if (addresses != null && addresses.Length == 1 && addresses[0].Name != null &&
                string.Equals(addresses[0].Name.Text, "BOOM", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("target resolve failed");
            }
            if (OnBeforePut != null) OnBeforePut();

            var result = new List<IContainerHandle>();
            if (addresses == null) return result;
            for (int i = 0; i < addresses.Length; i++)
            {
                string key = addresses[i].Name != null ? addresses[i].Name.Text : null;
                FakeContainer container;
                if (key != null && Containers.TryGetValue(key, out container)) result.Add(container);
            }
            return result;
        }

        public List<IItemHandle> ResolveLiquidItems(AddressSpec[] addresses, Cond cond)
        {
            return new List<IItemHandle>();
        }

        public List<IItemHandle> Pick(List<IItemHandle> candidates, NameSpec[] names, SortSpec sort)
        {
            var result = new List<IItemHandle>();
            for (int i = 0; i < candidates.Count; i++)
            {
                IItemHandle handle = candidates[i];
                if (handle == null) continue;
                if (names != null && names.Length > 0 && !MatchesNames(handle, names)) continue;
                result.Add(handle);
            }
            result.Sort((a, b) => a.Uid.CompareTo(b.Uid));
            return result;
        }

        private bool MatchesNames(IItemHandle handle, NameSpec[] names)
        {
            var item = handle as FakeItem;
            if (item == null) return false;
            for (int i = 0; i < names.Length; i++)
            {
                NameSpec spec = names[i];
                if (spec == null) continue;
                if (spec.Kind == NameKind.Any) return true;
                if (spec.Kind == NameKind.Backtick)
                {
                    if (string.Equals(spec.Text, item.Uid.ToString(), StringComparison.Ordinal)) return true;
                    continue;
                }
                if (spec.Kind == NameKind.Quoted)
                {
                    if (string.Equals(spec.Text, item.Name, StringComparison.Ordinal)) return true;
                    continue;
                }
                if (string.Equals(spec.Text, item.Id, StringComparison.Ordinal)) return true;
                if (string.Equals(spec.Text, item.Name, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public bool EvalItem(Cond cond, IItemHandle item)
        {
            return true;
        }

        public bool EvalContainer(Cond cond, IContainerHandle container)
        {
            return true;
        }

        public bool EvalWorld(Cond cond)
        {
            return WhenValue;
        }

        public bool TryMove(IItemHandle item, IContainerHandle target, out string reason)
        {
            var fake = item as FakeItem;
            if (fake == null || !fake.Alive)
            {
                reason = "dead";
                return false;
            }
            var container = target as FakeContainer;
            if (container == null)
            {
                reason = "bad target";
                return false;
            }
            if (container.Items.Count >= container.Capacity)
            {
                reason = "full";
                return false;
            }
            Remove(fake);
            container.Items.Add(fake);
            MoveOrder.Add(fake.Uid);
            reason = null;
            return true;
        }

        private void Remove(FakeItem item)
        {
            foreach (var pair in Containers)
            {
                if (pair.Value.Items.Remove(item)) return;
            }
        }

        public long Pour(IItemHandle source, IItemHandle target)
        {
            return 0;
        }

        public long Drain(IItemHandle source)
        {
            return 0;
        }

        public long FillFromFaucet(IItemHandle target)
        {
            return 0;
        }

        public void Log(string message)
        {
            Logs.Add(message);
        }
    }

    internal static class ExecutorTests
    {
        public static IEnumerable<TestCase> Cases()
        {
            return new[]
            {
                Case("E01", "take 只入队不搬运", "take from A", (ctx, world) =>
                {
                    var item = world.Item(1, "apple", "苹果", "A");
                    world.Container("A").Items.Add(world.Item(2, "pear", "梨", "A"));
                    var stats = Run(world, "take from A");
                    ctx.Equal(2, stats.Taken, "入队数量");
                    ctx.Equal(0, stats.Moved, "移动数量");
                    ctx.Equal(2, stats.Remaining, "块结束时剩余");
                    ctx.Equal(0, world.MoveOrder.Count, "世界未变化");
                    ctx.True(item.Alive, "样本仍存在");
                }),

                Case("E02", "put FIFO 消费", "take from A / put to B", (ctx, world) =>
                {
                    world.Container("B");
                    world.Item(3, "c", "丙", "A");
                    world.Item(1, "a", "甲", "A");
                    world.Item(2, "b", "乙", "A");
                    var stats = Run(world, "take from A\nput to B");
                    ctx.Equal(3, stats.Moved, "全部移动");
                    ctx.Equal("1,2,3", string.Join(",", world.MoveOrder.ToArray()), "FIFO 顺序");
                }),

                Case("E03", "overflow skip 保留队列", "装满后下一个 put 还能试", (ctx, world) =>
                {
                    world.Container("B").Capacity = 1;
                    world.Item(1, "a", "甲", "A");
                    world.Item(2, "b", "乙", "A");
                    world.Item(3, "c", "丙", "A");
                    var stats = Run(world, "take 3 from A\nput to B\nput to B");
                    ctx.Equal(1, stats.Moved, "只搬进一件");
                    ctx.Equal(2, stats.Remaining, "剩余两件");
                    ctx.Equal(1, world.MoveOrder.Count, "世界只移动一次");
                }),

                Case("E04", "overflow stop 中止整块", "后续语句不执行", (ctx, world) =>
                {
                    world.Container("B").Capacity = 1;
                    world.Item(1, "a", "甲", "A");
                    world.Item(2, "b", "乙", "A");
                    var stats = Run(world, "take 2 from A\nput to B overflow stop\nput to C");
                    ctx.Equal(1, stats.Moved, "只搬一件");
                    ctx.Equal(0, world.Container("C").Items.Count, "第三条语句未执行");
                }),

                Case("E05", "forget 清空队列", "take 后 forget", (ctx, world) =>
                {
                    world.Item(1, "a", "甲", "A");
                    var stats = Run(world, "take from A\nforget\nput to B");
                    ctx.Equal(0, stats.Moved, "没有移动");
                    ctx.Equal(0, stats.Remaining, "队列为空");
                }),

                Case("E06", "块结束清空并记日志", "剩余件数写日志", (ctx, world) =>
                {
                    world.Item(1, "a", "甲", "A");
                    var stats = Run(world, "take from A");
                    ctx.Equal(1, stats.Remaining, "剩余 1 件");
                    ctx.True(world.Logs.Exists(l => l.Contains("剩余")), "日志包含剩余件数");
                }),

                Case("E07", "per 每个地址各取 N", "2 per 两个地址 = 4", (ctx, world) =>
                {
                    world.Item(1, "a", "甲", "A");
                    world.Item(2, "b", "乙", "A");
                    world.Item(3, "c", "丙", "A");
                    world.Item(11, "d", "丁", "B");
                    world.Item(12, "e", "戊", "B");
                    world.Item(13, "f", "己", "B");
                    var stats = Run(world, "take 2 per from A, B");
                    ctx.Equal(4, stats.Taken, "各取 2 件");
                }),

                Case("E08", "预算 50：100 件跨帧完成", "顺序不变", (ctx, world) =>
                {
                    world.Container("B");
                    for (int i = 1; i <= 100; i++) world.Item(i, "i" + i, "物品" + i, "A");
                    var block = Parse("take from A\nput to B");
                    var executor = new Executor(world);
                    executor.Begin(block);
                    ctx.Equal(Executor.StepStatus.Running, executor.Step(50), "第一帧未完成");
                    ctx.Equal(Executor.StepStatus.Done, executor.Step(50), "第二帧完成");
                    ctx.Equal(100, executor.Stats.Moved, "全部移动");
                    for (int i = 0; i < 100; i++) ctx.Equal(i + 1, world.MoveOrder[i], "顺序 " + i);
                }),

                Case("E09", "确定性：两次同样输入", "顺序完全一致", (ctx, world) =>
                {
                    world.Item(5, "e", "戊", "A");
                    world.Item(2, "b", "乙", "A");
                    world.Item(9, "i", "壬", "A");
                    Run(world, "take from A\nput to B");
                    var first = new List<int>(world.MoveOrder);
                    world.MoveOrder.Clear();
                    foreach (var pair in world.Containers) pair.Value.Items.Clear();
                    world.Item(5, "e", "戊", "A");
                    world.Item(2, "b", "乙", "A");
                    world.Item(9, "i", "壬", "A");
                    Run(world, "take from A\nput to B");
                    ctx.Equal(string.Join(",", first.ToArray()), string.Join(",", world.MoveOrder.ToArray()), "两次顺序一致");
                }),

                Case("E10", "语句异常只跳过该语句", "后续语句继续", (ctx, world) =>
                {
                    world.Container("B");
                    world.Item(1, "a", "甲", "A");
                    var stats = Run(world, "take from A\nput to BOOM\nput to B");
                    ctx.Equal(1, stats.Moved, "后续 put 仍执行");
                    ctx.True(stats.Failed >= 1, "记录了失败");
                }),

                Case("E11", "take 命中 0 不报错", "记日志", (ctx, world) =>
                {
                    var stats = Run(world, "take from A");
                    ctx.Equal(0, stats.Taken, "没有入队");
                    ctx.True(world.Logs.Exists(l => l.Contains("没有命中")), "日志记录未命中");
                }),

                Case("E12", "排队后物品失效", "跳过并计数", (ctx, world) =>
                {
                    world.Container("B");
                    world.Item(1, "a", "甲", "A");
                    world.Item(2, "b", "乙", "A");
                    var first = (FakeItem)world.Container("A").Items[0];
                    world.OnBeforePut = () => first.Alive = false;
                    var stats = Run(world, "take from A\nput to B");
                    ctx.Equal(1, stats.Moved, "只搬活着的");
                    ctx.Equal(1, stats.Skipped, "失效件被跳过");
                })
            };
        }

        private static TestCase Case(string id, string description, string input, Action<Ctx, FakeWorld> body)
        {
            return new TestCase
            {
                Id = id,
                Description = description,
                Input = input,
                Body = ctx =>
                {
                    var world = new FakeWorld();
                    body(ctx, world);
                }
            };
        }

        private static Block Parse(string source)
        {
            ScriptFile file = Parser.Parse("after shutter_closed do\n" + source + "\nend", "exec.pssh");
            if (file.Blocks.Count == 0) throw new AssertFailed("解析没有产出块: " + source);
            return file.Blocks[0];
        }

        private static ExecStats Run(FakeWorld world, string source)
        {
            Block block = Parse(source);
            var executor = new Executor(world);
            return executor.Run(block);
        }
    }
}
