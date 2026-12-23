using System;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Events;
using Storehand.Providers;

namespace Storehand.Game
{
    internal sealed partial class CondEvaluator
    {
        public bool EvalWorld(Cond cond)
        {
            return EvalWorld(cond, null);
        }

        public bool EvalWorld(Cond cond, GameEvent evt)
        {
            return Eval(cond, QueryTarget.World(evt));
        }

        public bool EvalItem(Cond cond, GameItem item)
        {
            return EvalItem(cond, item, null);
        }

        public bool EvalItem(Cond cond, GameItem item, GameEvent evt)
        {
            if (item == null) return false;
            return Eval(cond, QueryTarget.ForItem(item, 0, evt));
        }

        public bool EvalContainer(Cond cond, GameInventory inventory)
        {
            return EvalContainer(cond, inventory, null);
        }

        public bool EvalContainer(Cond cond, GameInventory inventory, GameEvent evt)
        {
            if (inventory == null) return false;
            GameItem owner = inventory.parent as GameItem;
            return Eval(cond, QueryTarget.ForSelection(owner, inventory, 0, evt));
        }

        public bool Eval(Cond cond, in QueryTarget ctx) => Compile(cond)(ctx);

        internal bool MatchValues(Cond cond, IEnumerable<FieldValue> values) => CompileProjection(cond)(values);

        // Isolate the test-only registry lookup from the closure of every bound reader.
        private Func<QueryTarget, FieldValue?> CompileProbe(string key)
        {
            var candidates = new List<(string Kind, BoundMember Reader)>();
            foreach (var provider in _fields.Kinds)
            {
                string kind = provider.Kind;
                if (_fields.Has(kind, key)) candidates.Add((kind, _fields.Bind(kind, key)));
            }
            return target =>
            {
                BoundMember reader = null;
                FieldValue receiver = default;
                foreach (var candidate in candidates)
                {
                    if (!target.TryResolve(candidate.Kind, out var item)) continue;
                    if (reader != null) return null;
                    reader = candidate.Reader;
                    receiver = item;
                }
                return reader?.Read(receiver, target.Context);
            };
        }
    }
}
