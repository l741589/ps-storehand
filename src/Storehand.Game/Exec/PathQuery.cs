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
            public Hit Parent;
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

        private bool MatchesFilter(Hit hit, Cond cond, Context ctx)
        {
            if (cond == null) return true;
            if (hit.Spaces.Count == 0)
                return hit.Item != null && _conds.Eval(cond, new CondEvaluator.EvalContext(
                    FieldScope.Item, hit.Item, null, hit.Depth, ctx.Event));
            return hit.Spaces.Any(inv => _conds.Eval(cond, new CondEvaluator.EvalContext(
                FieldScope.Container, hit.Item, hit.Item, hit.Depth, ctx.Event, inv)));
        }

        private bool MatchesPath(Hit hit, NameSpec path, Context ctx)
        {
            var steps = new List<NameSpec>();
            for (var n = path; n != null; n = n.Next) steps.Add(n);
            return MatchAncestor(hit, steps, steps.Count - 1, ctx);
        }

        private bool MatchAncestor(Hit hit, List<NameSpec> steps, int index, Context ctx)
        {
            var step = steps[index];
            if (hit.Item == null || !_selector.Matches(hit.Item, step) || !Check(hit, step, ctx)) return false;
            if (index == 0) return true;
            for (var parent = hit.Parent; parent != null; parent = parent.Parent)
            {
                if (MatchAncestor(parent, steps, index - 1, ctx)) return true;
                if (step.Link == Relation.Direct) break;
            }
            return false;
        }

        private bool Check(Hit hit, NameSpec n, Context ctx)
        {
            if (n.BeforePane != null && hit.Item != null &&
                !Check(new Hit { Item = hit.Item, Parent = hit.Parent, Depth = hit.Depth,
                    Spaces = Selector.PanesOf(hit.Item, null) }, n.BeforePane, ctx)) return false;
            if (n.At.HasValue && !Occupies(hit.Item, n.At.Value)) return false;
            if (n.Pane != null && hit.Spaces.Count == 0) return false;
            if (!MatchesFilter(hit, n.Filter, ctx)) return false;
            if (n.EmptyOnly && (hit.Spaces.Count == 0 || hit.Spaces.Any(i => i.childItems?.Count > 0))) return false;
            if (n.FullOnly && (hit.Spaces.Count == 0 || hit.Spaces.Any(i => ContainerFieldProvider.FreeSpace(i) > 0))) return false;
            if (n.Exclude != null && n.Exclude.Items.Any(x => MatchesPath(hit, x, ctx))) return false;
            if (n.Has != null)
            {
                if (hit.Spaces.Count == 0) return false;
                int count = n.Has.What.Items.SelectMany(p => Query(p, new[] {hit}, ctx, false))
                    .Where(h => h.Item != null).Select(h => h.Item.uniqueId).Distinct().Count();
                if (!CountFits(count, n.Has)) return false;
            }
            return true;
        }

        private List<Hit> Query(NameSpec path, IEnumerable<Hit> scope, Context ctx, bool roots = true)
        {
            var current = scope.ToList();
            for (var n = path; n != null; n = n.Next)
            {
                var hits = new List<Hit>();
                string root = "default";
                if (n == path && roots && (n.Global || (n.Link == Relation.Inherit &&
                    n.Kind == NameKind.Bare && RootNames.TryResolve(n.Text, out root, !n.LanguageBound))))
                {
                    var item = root == "backpack" ? _selector.EquippedBag() : _selector.Fixture(root);
                    var spaces = _selector.Root(root, n.Pane);
                    if (n.Modifiers.Length > 0 && (item == null ||
                        !_selector.Matches(item, NameSpec.AnyName().With(n.Modifiers)))) return new List<Hit>();
                    if (item != null || spaces.Count > 0)
                        hits.Add(new Hit { Item = item, Spaces = spaces });
                }
                else
                {
                    foreach (var parent in current)
                    foreach (var candidate in Walk(parent, n.Link))
                    {
                        if (!_selector.Matches(candidate.Item, n)) continue;
                        hits.Add(new Hit { Item = candidate.Item, Parent = candidate.Parent, Depth = candidate.Depth, Branch = candidate.Branch,
                            Spaces = n.Pane == null ? candidate.Spaces : Selector.PanesOf(candidate.Item, n.Pane, _selector.Language) });
                    }
                }
                current = hits.Where(h => Check(h, n, ctx)).OrderBy(h => h.Branch).ThenBy(h => h.Depth)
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

        private List<Hit> Expand(Addr[] addresses, List<Hit> scope, Context ctx)
        {
            var result = new List<Hit>();
            int branch = 0;
            foreach (var addr in addresses)
            {
                int previous = -1;
                foreach (var hit in Query(addr.Name, scope, ctx))
                {
                    if (!MatchesFilter(hit, addr.With, ctx)) continue;
                    if (addr.CellSpecified) { hit.Cell = addr.Cell; hit.Tail = Relation.Direct; }
                    if (previous != hit.Branch) { previous = hit.Branch; branch++; }
                    hit.Branch = branch;
                    result.Add(hit);
                }
            }
            return result;
        }

        private List<Hit> Scope(Context ctx)
        {
            return ctx.Scopes.Count > 0 ? ctx.Scopes[ctx.Scopes.Count - 1] :
                new List<Hit> { new Hit { Spaces = _selector.DefaultRoots() } };
        }

        private List<GameItem> Collect(Addr[] addresses, SelectorSpec what, Cond where, Context ctx)
        {
            var scope = Scope(ctx);
            if (addresses.Length > 0 && addresses[0].Memory)
                return ctx.Memory.Where(i => (what == null || what.Items.Any(n => _selector.Matches(i,n) &&
                    Check(new Hit { Item = i, Spaces = Selector.PanesOf(i,null) }, n, ctx))) &&
                    _conds.EvalItem(where, i, ctx.Event)).ToList();
            if (addresses.Length > 0) scope = Expand(addresses, scope, ctx);
            return SelectItems(scope, what, where, ctx);
        }

        private List<GameItem> SelectItems(List<Hit> scope, SelectorSpec what, Cond where, Context ctx)
        {
            var result = new List<GameItem>();
            var seen = new HashSet<int>();
            foreach (var path in what?.Items ?? new[] { NameSpec.AnyName() })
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
