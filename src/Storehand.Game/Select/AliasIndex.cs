using System;
using System.Collections.Generic;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using Storehand.Game;

namespace Storehand.Select
{
    /// <summary>
    /// Cross-language display names: the game localizes item names from the `Item` table with
    /// keys like `item_raw_meat_name`. The current locale gives the name shown in-game; this
    /// index adds the English name so scripts can address items by either language.
    /// </summary>
    internal sealed class AliasIndex
    {
        private static AliasIndex _instance;

        private readonly Dictionary<int, List<string>> _byUid = new Dictionary<int, List<string>>();
        private readonly Dictionary<string, List<int>> _byName = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private bool _built;

        public static AliasIndex Instance
        {
            get
            {
                if (_instance == null) _instance = new AliasIndex();
                return _instance;
            }
        }

        public static void Invalidate()
        {
            if (_instance != null) _instance._built = false;
        }

        public bool Matches(GameItem item, string text)
        {
            if (item == null || string.IsNullOrEmpty(text)) return false;
            EnsureBuilt();
            List<int> uids;
            if (!_byName.TryGetValue(text, out uids)) return false;
            return uids.Contains(item.uniqueId);
        }

        public bool AnyMatch(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            EnsureBuilt();
            return _byName.ContainsKey(text);
        }

        public List<string> AliasesOf(int uid)
        {
            EnsureBuilt();
            List<string> aliases;
            if (_byUid.TryGetValue(uid, out aliases)) return aliases;
            return new List<string>();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            _byUid.Clear();
            _byName.Clear();

            try
            {
                Locale english = FindEnglish();
                if (english == null) return;

                var selector = new Selector();
                List<GameItem> items = selector.AllLiveItemsGraph();
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem item = items[i];
                    if (item == null || string.IsNullOrEmpty(item.identifier)) continue;

                    string key = "item_" + item.identifier + "_name";
                    string name;
                    try
                    {
                        name = LocalizationSettings.StringDatabase.GetLocalizedString("Item", key, english);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (string.IsNullOrEmpty(name) || string.Equals(name, key, StringComparison.Ordinal)) continue;

                    List<string> list;
                    if (!_byUid.TryGetValue(item.uniqueId, out list))
                    {
                        list = new List<string>(1);
                        _byUid[item.uniqueId] = list;
                    }
                    list.Add(name);

                    List<int> uids;
                    if (!_byName.TryGetValue(name, out uids))
                    {
                        uids = new List<int>(1);
                        _byName[name] = uids;
                    }
                    if (!uids.Contains(item.uniqueId)) uids.Add(item.uniqueId);
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("alias index: " + e.Message);
            }
        }

        private static Locale FindEnglish()
        {
            ILocalesProvider provider = LocalizationSettings.AvailableLocales;
            if (provider == null) return null;
            IList<Locale> locales = provider.Locales;
            if (locales == null) return null;
            for (int i = 0; i < locales.Count; i++)
            {
                Locale locale = locales[i];
                if (locale == null) continue;
                if (string.Equals(locale.Identifier.Code, "en", StringComparison.OrdinalIgnoreCase)) return locale;
            }
            return null;
        }
    }
}
