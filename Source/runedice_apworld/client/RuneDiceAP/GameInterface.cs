using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace RuneDiceAP
{
    /// <summary>Mirrors the ItemCategory enum of the Archipelago world (runedice/Items.py).</summary>
    public enum ItemCategory
    {
        Class = 0,
        Rune = 1,
        Relic = 2,
        Dice = 3,
        Hero = 4,
        Upgrade = 5,
        Mode = 6,
        Filler = 7,
    }

    /// <summary>
    /// Hook points between the Archipelago client and the game.
    /// </summary>
    public interface IGameHooks
    {
        void UnlockClass(string gameKey);
        void UnlockRune(string gameKey);
        void UnlockRelic(string gameKey);
        void UnlockDice(string gameKey);
        void UnlockHero(string gameKey);
        void ApplyUpgrade(string gameKey);
        void UnlockMode(string gameKey);
        void GrantFiller(string gameKey);

        /// <summary>Display a short message in game (item received, check sent, ...).</summary>
        void ShowNotification(string message);

        /// <summary>Apply a death received through DeathLink.</summary>
        void ApplyDeathLink(string source, string cause);

        /// <summary>In-game checks the player has completed, as location game keys.</summary>
        IEnumerable<string> PollCompletedChecks();
    }

    /// <summary>A check read from the game's meta counters (see the world's CheckData.py).</summary>
    public sealed class StatCheckRule
    {
        public string Kind { get; set; } = "";
        public int Index { get; set; }
        public int Threshold { get; set; }
    }

    /// <summary>
    /// Translates Archipelago items and locations to game content using the slot data
    /// sent by the world, and forwards them to the game hooks.
    /// </summary>
    public static class GameInterface
    {
        private static IGameHooks? _hooks;
        private static readonly Dictionary<string, ItemCategory> ItemCategories = new();
        private static readonly Dictionary<string, string> ItemGameKeys = new();
        private static Func<string, long>? _locationIdFromName;

        public static Dictionary<string, List<string>> ItemLockers { get; } = new();

        public static Dictionary<string, List<string>> LocationLockers { get; } = new();

        public static bool DeathLinkEnabled { get; private set; }

        /// <summary>Set by the loader so game hooks can send a DeathLink back to the server.</summary>
        public static Action<string>? DeathLinkSender { get; set; }

        /// <summary>EnemyID enum name -> AP location name ("Defeat ...").</summary>
        public static Dictionary<string, string> EnemyLocations { get; } = new();

        /// <summary>Location name -> how to read it from the meta counters.</summary>
        public static Dictionary<string, StatCheckRule> StatChecks { get; } = new();

        /// <summary>Location names of this slot, used to match in-game events to checks.</summary>
        public static List<string> ActiveLocationNames { get; } = new();

        public static void SetHooks(IGameHooks hooks)
        {
            _hooks = hooks;
        }

        public static void Initialize(IDictionary<string, object> slotData, Func<string, long> locationIdFromName)
        {
            _locationIdFromName = locationIdFromName;
            ItemCategories.Clear();
            if (slotData.TryGetValue("item_categories", out object? categories))
            {
                foreach (JProperty entry in AsObject(categories).Properties())
                {
                    ItemCategories[entry.Name] = (ItemCategory)entry.Value.Value<int>();
                }
            }

            ItemGameKeys.Clear();
            if (slotData.TryGetValue("item_game_keys", out object? itemKeys))
            {
                foreach (JProperty entry in AsObject(itemKeys).Properties())
                {
                    ItemGameKeys[entry.Name] = entry.Value.Value<string>()!;
                }
            }

            DeathLinkEnabled = slotData.TryGetValue("death_link", out object? deathLinkValue) &&
                                bool.TryParse(deathLinkValue?.ToString(), out bool deathLink) && deathLink;

            ActiveLocationNames.Clear();
            if (slotData.TryGetValue("location_game_keys", out object? locationKeys))
            {
                foreach (JProperty entry in AsObject(locationKeys).Properties())
                {
                    ActiveLocationNames.Add(entry.Name);
                }
            }

            ItemLockers.Clear();
            if (slotData.TryGetValue("item_lockers", out object? itemLockers))
            {
                foreach (JProperty entry in AsObject(itemLockers).Properties())
                {
                    ItemLockers[entry.Name] = entry.Value.Values<string>().Select(v => v!).ToList();
                }
            }

            LocationLockers.Clear();
            if (slotData.TryGetValue("location_lockers", out object? locationLockers))
            {
                foreach (JProperty entry in AsObject(locationLockers).Properties())
                {
                    LocationLockers[entry.Name] = entry.Value.Values<string>().Select(v => v!).ToList();
                }
            }

            EnemyLocations.Clear();
            if (slotData.TryGetValue("enemy_locations", out object? enemyLocations))
            {
                foreach (JProperty entry in AsObject(enemyLocations).Properties())
                {
                    EnemyLocations[entry.Name] = entry.Value.Value<string>() ?? "";
                }
            }

            StatChecks.Clear();
            if (slotData.TryGetValue("stat_checks", out object? statChecks))
            {
                foreach (JProperty entry in AsObject(statChecks).Properties())
                {
                    JObject rule = AsObject(entry.Value);
                    StatChecks[entry.Name] = new StatCheckRule
                    {
                        Kind = rule["kind"]?.Value<string>() ?? "",
                        Index = rule["index"]?.Value<int>() ?? 0,
                        Threshold = rule["threshold"]?.Value<int>() ?? 0,
                    };
                }
            }
        }

        private static JObject AsObject(object value)
        {
            return value as JObject ?? JObject.FromObject(value);
        }

        public static void GrantItem(string itemName)
        {
            if (!ItemCategories.TryGetValue(itemName, out ItemCategory category))
            {
                Plugin.Logger.LogWarning($"Unknown item {itemName}; ignoring.");
                return;
            }

            if (_hooks == null)
            {
                Plugin.Logger.LogWarning($"Game hooks are not initialized; ignoring item {itemName}.");
                return;
            }

            string gameKey = ItemGameKeys.TryGetValue(itemName, out string? key) ? key : itemName;
            switch (category)
            {
                case ItemCategory.Class: _hooks.UnlockClass(itemName); break;
                case ItemCategory.Rune: _hooks.UnlockRune(itemName); break;
                case ItemCategory.Relic: _hooks.UnlockRelic(itemName); break;
                case ItemCategory.Dice: _hooks.UnlockDice(itemName); break;
                case ItemCategory.Hero: _hooks.UnlockHero(itemName); break;
                case ItemCategory.Upgrade: _hooks.ApplyUpgrade(itemName); break;
                case ItemCategory.Mode: _hooks.UnlockMode(itemName); break;
                case ItemCategory.Filler: _hooks.GrantFiller(gameKey); break;
            }
        }

        public static IEnumerable<long> PollCompletedChecks()
        {
            if (_locationIdFromName == null || _hooks == null)
            {
                yield break;
            }

            foreach (string locationName in _hooks.PollCompletedChecks())
            {
                long id = -1;
                try
                {
                    id = _locationIdFromName(locationName);
                }
                catch
                {
                    // Unknown location name; skip.
                }

                if (id >= 0)
                {
                    yield return id;
                }
            }
        }

        public static void Notify(string message)
        {
            if (_hooks == null)
            {
                Plugin.Logger.LogInfo(message);
                return;
            }

            _hooks.ShowNotification(message);
        }

        public static void ReceiveDeathLink(string source, string cause)
        {
            if (_hooks == null)
            {
                Plugin.Logger.LogWarning($"DeathLink from {source} ignored: game hooks are not initialized.");
                return;
            }

            _hooks.ApplyDeathLink(source, cause);
        }

        public static void SendDeathLink(string cause)
        {
            if (!DeathLinkEnabled)
            {
                return;
            }

            try
            {
                DeathLinkSender?.Invoke(cause);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Could not send DeathLink: {e.Message}");
            }
        }
    }
}
