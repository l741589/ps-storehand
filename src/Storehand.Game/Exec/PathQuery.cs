using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Lang;
using Storehand.Core.Fields;
using Storehand.Core.Select;
using Storehand.Providers;
using Storehand.Select;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        private sealed class Hit
        {
            public GameItem Item;
            public AddressPlan Address;
            public Hit Parent;
            public Selector.Panel Panel;
            public List<GameInventory> Spaces;
            public int Depth;
            public int Branch;
            public Relation Tail;
            public CellSpec? Cell;
        }

        private IEnumerable<Hit> Walk(Hit start, Relation link)
        {
            bool direct = (link == Relation.Inherit ? start.Tail : link) == Relation.Direct;
            var queue = new Queue<Hit>();
            var visited = new HashSet<GameInventory>();
            queue.Enqueue(start);
            while (queue.Count != 0)
            {
                var parent = queue.Dequeue();
                foreach (var inv in parent.Spaces)
                {
                    if (!visited.Add(inv) || inv.childItems == null) continue;
                    foreach (var item in inv.childItems)
                    {
                        if (!Selector.Owned(item)) continue;
                        if (parent.Cell is CellSpec cell && !Occupies(item, cell)) continue;
                        var hit = new Hit { Item = item, Parent = parent, Depth = parent.Depth + 1, Branch = parent.Branch,
                            Spaces = Selector.PanesOf(item, null) };
                        yield return hit;
                        if (!direct && hit.Spaces.Count > 0) queue.Enqueue(hit);
                    }
                }
            }
        }

        private static bool Occupies(GameItem item, CellSpec cell) =>
            item?.modifiedShape != null && item.modifiedShape.Intersects(cell.X, cell.Y);

        private bool MatchesFilter(Hit hit, RuntimePredicate cond, Context ctx)
        {
            if (cond == null) return true;
            var inventory = hit.Spaces.Count == 1 ? hit.Spaces[0] : null;
            return cond(QueryTarget.ForSelection(hit.Item, inventory, hit.Depth, ctx.Event, ctx.Totals), ctx, hit);
        }

        // Evaluate the filters on each side of :: against their respective targets.
        private IEnumerable<Hit> SelectPanels(Hit hit, PathStep step, Context ctx)
        {
            if (step.Pane == null)
            {
                if (Check(hit, step, ctx)) yield return hit;
                yield break;
            }
            foreach (var parent in SelectPanels(hit, step.BeforePane, ctx))
            foreach (var panel in Selector.MatchingPanels(parent.Panel?.Children ?? Selector.Panels(parent.Item),
                         step.Pane, _selector.Language, step.TabCaption, step.QuotedPane, step.DeepPane))
            {
                var selected = new Hit { Item = parent.Item, Parent = parent.Parent, Panel = panel,
                    Spaces = panel.Spaces, Depth = parent.Depth, Branch = parent.Branch };
                if (Check(selected, step, ctx)) yield return selected;
            }
        }

        private bool MatchesPath(Hit hit, PathStep path, Context ctx)
        {
            var steps = new List<PathStep>();
            for (var n = path; n != null; n = n.Next) steps.Add(n);
            return MatchAncestor(hit, steps, steps.Count - 1, ctx);
        }

        private bool MatchAncestor(Hit hit, List<PathStep> steps, int index, Context ctx)
        {
            var step = steps[index];
            if (hit.Item == null || !step.Match(_selector, hit.Item) || !SelectPanels(hit, step, ctx).Any()) return false;
            if (index == 0) return true;
            for (var parent = hit.Parent; parent != null; parent = parent.Parent)
            {
                if (MatchAncestor(parent, steps, index - 1, ctx)) return true;
                if (step.Link == Relation.Direct) break;
            }
            return false;
        }

        private bool Check(Hit hit, PathStep n, Context ctx)
        {
            if (n.At.HasValue && !Occupies(hit.Item, n.At.Value)) return false;
            if (n.Pane != null && hit.Spaces.Count == 0) return false;
            if (!MatchesFilter(hit, n.Filter, ctx)) return false;
            if (n.EmptyOnly && (hit.Spaces.Count == 0 || hit.Spaces.Any(i => i.childItems?.Count > 0))) return false;
            if (n.FullOnly && (hit.Spaces.Count == 0 || hit.Spaces.Any(i => InventoryMetrics.FreeSpace(i) > 0))) return false;
            if (n.Exclude != null && n.Exclude.Items.Any(x => MatchesPath(hit, x, ctx))) return false;
            if (n.Has != null)
            {
                if (n.Has.Panels)
                    return n.Has.Accept(SelectPanels(hit, n.Has.What.Items[0], ctx).Count());
                if (hit.Spaces.Count == 0) return false;
                int count = n.Has.What.Items.SelectMany(p => Query(p, new[] {hit}, ctx, false))
                    .Where(h => h.Item != null).Select(h => h.Item.uniqueId).Distinct().Count();
                if (!n.Has.Accept(count)) return false;
            }
            return true;
        }

        private List<Hit> Query(PathStep path, IEnumerable<Hit> scope, Context ctx, bool roots = true)
        {
            var current = scope.ToList();
            for (var n = path; n != null; n = n.Next)
            {
                var hits = new List<Hit>();
                string root = n.Root;
                if (n == path && roots && root != null)
                {
                    var item = root == "backpack" ? _selector.EquippedBag() : _selector.Fixture(root);
                    var spaces = _selector.Root(root);
                    if (n.RootMatch != null && !n.RootMatch(_selector, item)) return new List<Hit>();
                    if (item != null || spaces.Count > 0)
                        hits.Add(new Hit { Item = item, Spaces = spaces });
                }
                else
                {
                    foreach (var parent in current)
                    foreach (var candidate in Walk(parent, n.Link))
                    {
                        if (!n.Match(_selector, candidate.Item)) continue;
                        hits.Add(new Hit { Item = candidate.Item, Parent = candidate.Parent, Depth = candidate.Depth, Branch = candidate.Branch,
                            Spaces = candidate.Spaces });
                    }
                }
                var matching = n.Pane == null ? hits.Where(h => Check(h, n, ctx)) :
                    hits.SelectMany(h => SelectPanels(h, n, ctx));
                current = matching.OrderBy(h => h.Branch).ThenBy(h => h.Depth)
                    .ThenBy(h => h.Item?.modifiedShape?.minY).ThenBy(h => h.Item?.modifiedShape?.minX)
                    .ThenBy(h => h.Item?.uniqueId).ToList();
                if (n.Cell.HasValue && n.Next != null)
                {
                    foreach (var hit in current) hit.Cell = n.Cell;
                    current = current.SelectMany(h => Walk(h, Relation.Direct)).ToList();
                }
            }
            foreach (var hit in current) hit.Tail = path.Tail;
            return current;
        }

        private List<Hit> Expand(AddressGroup addresses, List<Hit> scope, Context ctx)
        {
            var result = new List<Hit>();
            int branch = 0;
            foreach (var addr in addresses.Paths)
            {
                int previous = -1;
                foreach (var hit in Query(addr.Name, scope, ctx))
                {
                    if (!MatchesFilter(hit, addr.With, ctx)) continue;
                    if (addr.CellSpecified) { hit.Cell = addr.Cell; hit.Tail = Relation.Direct; }
                    if (previous != hit.Branch) { previous = hit.Branch; branch++; }
                    hit.Branch = branch;
                    hit.Address = addr;
                    result.Add(hit);
                }
            }
            var ranking = addresses.Ranking;
            if (ranking.Sort != null || ranking.Limit.HasValue)
            {
                // Repeated paths share a slot, but distinct cells and search relations do not.
                result = result.GroupBy(h => (h.Item, Root: h.Item == null ? h.Address.Name.Root : null,
                    Panel: PanelKey(h.Panel), h.Tail, h.Cell, h.Address.Machine)).Select(g => g.First()).ToList();
                ranking.Apply(result, h => ranking.Sort.Read(h.Item, QueryTarget.ForSelection(h.Item,
                    h.Spaces.Count == 1 ? h.Spaces[0] : null, h.Depth, ctx.Event, ctx.Totals)));
                // Subsequent path traversal orders by branch before depth.
                for (int i = 0; i < result.Count; i++) result[i].Branch = i;
            }
            return result;
        }

        private static string PanelKey(Selector.Panel panel)
        {
            string key = "";
            for (; panel?.Parent != null; panel = panel.Parent) key = "/" + panel.Index + key;
            return key;
        }

        private List<Hit> Scope(Context ctx)
        {
            return ctx.Scopes.Count > 0 ? ctx.Scopes[ctx.Scopes.Count - 1] :
                new List<Hit> { new Hit { Spaces = _selector.DefaultRoots() } };
        }

        private List<GameItem> Collect(AddressGroup addresses, SelectionPlan what, RuntimePredicate where, Context ctx)
        {
            var scope = Scope(ctx);
            if (addresses.Paths.Length > 0 && addresses.Paths[0].Memory)
                return ctx.Memory.Where(i =>
                {
                    var hit = new Hit { Item = i, Spaces = Selector.PanesOf(i, null) };
                    return what == null ? MatchesFilter(hit, where, ctx) :
                        what.Items.Any(n => n.Match(_selector, i) &&
                            SelectPanels(hit, n, ctx).Any(h => MatchesFilter(h, where, ctx)));
                }).ToList();
            if (addresses.Paths.Length > 0) scope = Expand(addresses, scope, ctx);
            return SelectItems(scope, what, where, ctx);
        }

        private List<GameItem> SelectItems(List<Hit> scope, SelectionPlan what, RuntimePredicate where, Context ctx)
        {
            var result = new List<GameItem>();
            var seen = new HashSet<int>();
            foreach (var path in what?.Items ?? AnyPath)
            foreach (var hit in Query(path, scope, ctx))
                if (hit.Item != null && MatchesFilter(hit, where, ctx) && seen.Add(hit.Item.uniqueId))
                {
                    ctx.Depths[hit.Item] = hit.Depth;
                    result.Add(hit.Item);
                }
            return result;
        }
    }
}
