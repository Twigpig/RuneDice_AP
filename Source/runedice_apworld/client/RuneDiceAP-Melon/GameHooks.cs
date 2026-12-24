using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppRogue2048;
using Il2CppZenject;
using UnityEngine;

namespace RuneDiceAP
{
    /// <summary>
    /// Game hooks backed by the real Rune Dice classes (interop assemblies).
    ///
    /// Services are resolved from the game's Zenject container. Items are granted by
    /// matching the Archipelago item name against the locker configs loaded by the game,
    /// then adding the matching locker id to <see cref="LockersMetaStorage"/>.
    /// Checks are detected from newly unlocked lockers, meta save counters and run results.
    ///
    /// Everything is wrapped in try/catch: the client must never crash the game.
    /// </summary>
    public sealed class RuneDiceGameHooks : IGameHooks
    {
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

        private static MetaGameStorage? _sharedMeta;
        private static SaveStorage? _sharedSave;
        private static volatile bool _metaLoaded;
        private static bool _victoryHandled;

        private MetaGameStorage? _meta;
        private DateTime _nextSearch = DateTime.MinValue;
        private DateTime _nextIndexAttempt = DateTime.MinValue;
        private DateTime _nextPoll = DateTime.MinValue;

        private bool _indexBuilt;
        private readonly Dictionary<string, string> _contentByGuid = new();
        private readonly Dictionary<string, string> _displayByGuid = new();

        private HashSet<string> _knownUnlocked = new();
        private bool _snapshotTaken;
        private DateTime _baselineWindowStart = DateTime.MinValue;
        private readonly HashSet<string> _reported = new();
        private readonly List<(string Kind, string ItemName)> _pendingUnlocks = new();
        private readonly List<string> _pendingFiller = new();
        private static readonly List<string> _pendingEventChecks = new();
        private readonly Action<string>? _notify;

        private const int MiscParamCount = 8;
        private const int MiscSingleCount = 2;
        private const int MaxDieValue = 10;
        private readonly Dictionary<string, int> _killBaseline = new();
        private int _totalKillBaseline;
        private int _bossKillBaseline;
        private readonly int[] _miscBaseline = new int[MiscParamCount + MiscSingleCount];
        private bool _statBaselineTaken;

        public RuneDiceGameHooks(Action<string>? notify = null)
        {
            _notify = notify;
        }

        /// <summary>Called after MetaGameStorage loads or creates the meta save.</summary>
        internal static void MarkMetaLoaded(MetaGameStorage meta)
        {
            _sharedMeta = meta;
            _metaLoaded = true;
        }

        private static bool IsMetaReady(MetaGameStorage meta)
        {
            if (_metaLoaded)
            {
                return true;
            }

            try
            {
                return (meta.Lockers?.Count ?? 0) > 0;
            }
            catch
            {
                return false;
            }
        }

        private static void Log(string message) => Plugin.Logger.LogInfo($"[RuneDiceAP] {message}");

        private static void LogError(string message) => Plugin.Logger.LogError($"[RuneDiceAP] {message}");

        private MetaGameStorage? Meta
        {
            get
            {
                if (_meta == null)
                {
                    _meta = _sharedMeta;
                }

                if (_meta != null)
                {
                    return _meta;
                }

                if (DateTime.UtcNow < _nextSearch)
                {
                    return null;
                }

                _nextSearch = DateTime.UtcNow + RetryInterval;
                DiContainer? container = GetContainer();
                if (container == null)
                {
                    return null;
                }

                try
                {
                    _meta = container.Resolve<MetaGameStorage>();
                    _sharedMeta ??= _meta;
                }
                catch (Exception e)
                {
                    Log($"Zenject resolve of MetaGameStorage failed: {e.Message}");
                }

                return _meta;
            }
        }

        private static DiContainer? GetContainer()
        {
            try
            {
                if (ProjectContext.HasInstance)
                {
                    return ProjectContext.Instance?.Container;
                }
            }
            catch (Exception e)
            {
                Log($"ProjectContext access failed: {e.Message}");
            }

            return null;
        }

        private SaveStorage? SaveService
        {
            get
            {
                if (_sharedSave != null)
                {
                    return _sharedSave;
                }

                DiContainer? container = GetContainer();
                if (container == null)
                {
                    return null;
                }

                try
                {
                    _sharedSave = container.Resolve<SaveStorage>();
                }
                catch
                {
                    // Retried on the next call.
                }

                return _sharedSave;
            }
        }

        /// <summary>Called every frame; cheap after setup.</summary>
        public void Pump()
        {
            MetaGameStorage? meta = Meta;
            if (meta == null)
            {
                return;
            }

            BuildIndex(meta);
            if (_indexBuilt && IsMetaReady(meta) && _pendingUnlocks.Count > 0)
            {
                List<(string Kind, string ItemName)> pending = new(_pendingUnlocks);
                _pendingUnlocks.Clear();
                foreach ((string kind, string itemName) in pending)
                {
                    TryUnlock(kind, itemName);
                }
            }

            if (_pendingFiller.Count > 0)
            {
                TryApplyPendingFiller();
            }
        }

        /// <summary>Maps locker ids to normalized content names using the loaded config objects.</summary>
        private void BuildIndex(MetaGameStorage meta)
        {
            if (_indexBuilt || DateTime.UtcNow < _nextIndexAttempt)
            {
                return;
            }

            try
            {
                if (!IsMetaReady(meta))
                {
                    return; // save not loaded yet
                }

                _nextIndexAttempt = DateTime.UtcNow + RetryInterval;
                int count = 0;
                foreach (ScriptableObject asset in Resources.FindObjectsOfTypeAll<ScriptableObject>())
                {
                    if (asset == null)
                    {
                        continue;
                    }

                    BaseLockConditionConfig? config = null;
                    try
                    {
                        config = asset.TryCast<BaseLockConditionConfig>();
                    }
                    catch
                    {
                        // Not a locker config.
                    }

                    if (config == null)
                    {
                        continue;
                    }

                    string id;
                    try
                    {
                        id = config.ID?.ToString() ?? "";
                    }
                    catch
                    {
                        continue;
                    }

                    if (id.Length == 0)
                    {
                        continue;
                    }

                    string display = config.name;
                    _contentByGuid[id] = Normalize(BaseName(ContentName(display)));
                    _displayByGuid[id] = display;
                    count++;
                }

                if (count > 0)
                {
                    _indexBuilt = true;
                    Log($"Config index built: {count} locker configs.");
                }
            }
            catch (Exception e)
            {
                LogError($"Config index failed: {e.Message}");
            }
        }

        /// <summary>Strips category prefixes and condition suffixes from a locker config name.</summary>
        private static string ContentName(string name)
        {
            string result = name.Trim();
            string[] literals =
            {
                "GAME - ", "New Mode - ", "New Location - ", "Relic New - ", "Relic - ",
                "Rune - ", "Class ", "Locker - ",
            };

            bool changed = true;
            while (changed)
            {
                changed = false;
                if (result.StartsWith("Locker - ", StringComparison.Ordinal))
                {
                    result = result["Locker - ".Length..];
                    changed = true;
                    continue;
                }

                // Steam achievement entries: "04_STEAM - Locker - ACH_UNTANGLED - ..."
                int dash = result.IndexOf(" - ", StringComparison.Ordinal);
                if (dash > 0)
                {
                    string head = result[..dash];
                    if (head.EndsWith("_STEAM", StringComparison.Ordinal) || head.StartsWith("ACH_", StringComparison.Ordinal))
                    {
                        result = result[(dash + 3)..];
                        changed = true;
                        continue;
                    }
                }

                foreach (string literal in literals)
                {
                    if (result.StartsWith(literal, StringComparison.Ordinal))
                    {
                        result = result[literal.Length..];
                        changed = true;
                        break;
                    }
                }
            }

            foreach (string marker in new[] { " - Locker", " - Locked" })
            {
                int index = result.IndexOf(marker, StringComparison.Ordinal);
                if (index >= 0)
                {
                    result = result[..index];
                }
            }

            return result.Trim().TrimEnd('.');
        }

        private static string Normalize(string value)
        {
            return new string(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        }

        /// <summary>Drops trailing numbers and roman numerals so 'Rune Slot II' matches 'Rune Slot 3'.</summary>
        private static string BaseName(string value)
        {
            value = value.TrimEnd("0123456789".ToCharArray());
            foreach (string suffix in new[] { "iii", "ii", "iv", "vi", "v", "i" })
            {
                if (value.EndsWith(suffix, StringComparison.Ordinal) && value.Length > suffix.Length)
                {
                    return value[..^suffix.Length];
                }
            }

            return value;
        }

        private static MetaSaveDataDTO? ReadData(MetaGameStorage meta)
        {
            try
            {
                return meta.PullData();
            }
            catch (Exception e)
            {
                LogError($"Could not read meta save data: {e.Message}");
                return null;
            }
        }

        private static HashSet<string>? UnlockedFrom(MetaSaveDataDTO? data)
        {
            try
            {
                if (data?.Lockers?.E == null)
                {
                    return null;
                }

                HashSet<string> result = new();
                foreach (var guid in data.Lockers.E)
                {
                    string value = guid?.ToString() ?? "";
                    if (value.Length > 0)
                    {
                        result.Add(value);
                    }
                }

                return result;
            }
            catch (Exception e)
            {
                LogError($"Could not read unlocked lockers: {e.Message}");
                return null;
            }
        }

        private static Dictionary<string, int> ReadKills(MetaSaveDataDTO data)
        {
            Dictionary<string, int> result = new();
            try
            {
                var units = data.Units?.U;
                if (units == null)
                {
                    return result;
                }

                foreach (MetaUnitSaveDataDTO unit in units)
                {
                    if (unit == null)
                    {
                        continue;
                    }

                    string id = unit.ID.ToString();
                    int count = unit.Killed + unit.KilledHM;
                    result[id] = result.TryGetValue(id, out int seen) ? seen + count : count;
                }
            }
            catch (Exception e)
            {
                LogError($"Could not read enemy kill counts: {e.Message}");
            }

            return result;
        }

        private static int[] ReadMisc(MetaSaveDataDTO data)
        {
            int[] result = new int[MiscParamCount + MiscSingleCount];
            try
            {
                var parameters = data.Misc?.E;
                if (parameters != null)
                {
                    int index = 0;
                    foreach (MetaMiscItemDTO item in parameters)
                    {
                        if (index >= MiscParamCount)
                        {
                            break;
                        }

                        result[index++] = item != null ? item.V : 0;
                    }
                }

                var singles = data.Misc?.S;
                if (singles != null)
                {
                    for (int i = 0; i < singles.Length && i < MiscSingleCount; i++)
                    {
                        result[MiscParamCount + i] = singles[i];
                    }
                }
            }
            catch (Exception e)
            {
                LogError($"Could not read misc stats: {e.Message}");
            }

            return result;
        }

        private static int CountBossKills(MetaSaveDataDTO data, Dictionary<string, int> kills)
        {
            int result = 0;
            try
            {
                var bosses = data.Nodes?.B;
                if (bosses == null)
                {
                    return 0;
                }

                foreach (MetaBossNodeSaveDataDTO boss in bosses)
                {
                    if (boss != null && kills.TryGetValue(boss.ID.ToString(), out int count) && count > 0)
                    {
                        result++;
                    }
                }
            }
            catch (Exception e)
            {
                LogError($"Could not read boss kills: {e.Message}");
            }

            return result;
        }

        private void TakeStatBaseline(MetaSaveDataDTO data)
        {
            Dictionary<string, int> kills = ReadKills(data);
            int[] misc = ReadMisc(data);
            _killBaseline.Clear();
            foreach ((string id, int count) in kills)
            {
                _killBaseline[id] = count;
            }

            _totalKillBaseline = kills.Values.Sum();
            _bossKillBaseline = CountBossKills(data, kills);
            Array.Copy(misc, _miscBaseline, Math.Min(misc.Length, _miscBaseline.Length));
            _statBaselineTaken = true;
            Log($"Stat baseline: {_totalKillBaseline} enemy kills, misc [{string.Join(", ", misc)}].");
        }

        private IEnumerable<string> PollStatChecks(MetaSaveDataDTO data)
        {
            List<string> result = new();
            try
            {
                Dictionary<string, int> kills = ReadKills(data);
                int totalKills = kills.Values.Sum();
                int[] misc = ReadMisc(data);
                int bossKills = CountBossKills(data, kills);

                if (!_statBaselineTaken)
                {
                    TakeStatBaseline(data);
                    return result;
                }

                foreach ((string enemyId, int count) in kills)
                {
                    _killBaseline.TryGetValue(enemyId, out int before);
                    if (count > before && GameInterface.EnemyLocations.TryGetValue(enemyId, out string? location)
                        && _reported.Add(location))
                    {
                        Log($"Check completed: {location} (enemy {enemyId} defeated)");
                        result.Add(location);
                    }

                    _killBaseline[enemyId] = count;
                }

                foreach ((string location, StatCheckRule rule) in GameInterface.StatChecks)
                {
                    if (_reported.Contains(location))
                    {
                        continue;
                    }

                    int before;
                    int current;
                    switch (rule.Kind)
                    {
                        case "misc":
                        case "misc_single":
                        {
                            int index = rule.Kind == "misc" ? rule.Index : MiscParamCount + rule.Index;
                            if (index < 0 || index >= misc.Length || index >= _miscBaseline.Length)
                            {
                                continue;
                            }

                            before = _miscBaseline[index];
                            current = misc[index];
                            break;
                        }
                        case "kills_total":
                            before = _totalKillBaseline;
                            current = totalKills;
                            break;
                        case "boss_kills":
                            before = _bossKillBaseline;
                            current = bossKills;
                            break;
                        default:
                            continue;
                    }

                    if (before < rule.Threshold && current >= rule.Threshold && _reported.Add(location))
                    {
                        Log($"Check completed: {location} ({rule.Kind} {before} -> {current}, threshold {rule.Threshold})");
                        result.Add(location);
                    }
                }

                _totalKillBaseline = totalKills;
                _bossKillBaseline = bossKills;
                Array.Copy(misc, _miscBaseline, Math.Min(misc.Length, _miscBaseline.Length));
            }
            catch (Exception e)
            {
                LogError($"Stat check polling failed: {e.Message}");
            }

            return result;
        }

        private void TryUnlock(string kind, string itemName)
        {
            MetaGameStorage? meta = Meta;
            if (meta == null)
            {
                LogError($"Cannot unlock {kind} '{itemName}': meta storage not found.");
                return;
            }

            if (!IsMetaReady(meta))
            {
                _pendingUnlocks.Add((kind, itemName));
                Log($"Waiting for the meta save before unlocking {kind} '{itemName}'.");
                return;
            }

            BuildIndex(meta);
            if (!_indexBuilt)
            {
                _pendingUnlocks.Add((kind, itemName));
                Log($"Queued {kind} '{itemName}' until the config index is ready.");
                return;
            }

            LockersMetaStorage lockers = meta.Lockers;
            if (lockers == null)
            {
                LogError($"Cannot unlock {kind} '{itemName}': locker storage not found.");
                return;
            }

            // Exact mapping from the world's slot data takes priority. An item can map to
            // several locker ids (e.g. the two "Rune Slot 3" configs), so unlock them all.
            if (GameInterface.ItemLockers.TryGetValue(itemName, out List<string>? mapped))
            {
                int added = 0;
                foreach (string guid in mapped)
                {
                    try
                    {
                        if (!lockers.Contains(guid) && lockers.TryAdd(guid))
                        {
                            Log($"Unlocked {kind} '{itemName}' -> {guid} (mapped)");
                            added++;
                        }
                    }
                    catch (Exception e)
                    {
                        LogError($"Mapped unlock for '{itemName}' failed: {e.Message}");
                    }
                }

                if (added > 0)
                {
                    Save(meta);
                }
                else
                {
                    Log($"{kind} '{itemName}' is already unlocked.");
                }

                return;
            }

            string itemBase = itemName;
            if (itemBase.EndsWith(" Class", StringComparison.Ordinal))
            {
                itemBase = itemBase[..^" Class".Length];
            }
            else if (itemBase.EndsWith(" Rune", StringComparison.Ordinal))
            {
                itemBase = itemBase[..^" Rune".Length];
            }

            string wanted = Normalize(BaseName(itemBase));
            List<string> candidates = new();
            try
            {
                foreach ((string guid, string content) in _contentByGuid)
                {
                    bool matches = content == wanted ||
                                   (content.Length >= 6 && wanted.Length >= 6 &&
                                    (content.StartsWith(wanted, StringComparison.Ordinal) ||
                                     wanted.StartsWith(content, StringComparison.Ordinal)));
                    if (!matches || lockers.Contains(guid))
                    {
                        continue;
                    }

                    candidates.Add(guid);
                }
            }
            catch (Exception e)
            {
                LogError($"Locker lookup failed: {e.Message}");
                return;
            }

            if (candidates.Count == 0)
            {
                LogError($"No locked config matches {kind} '{itemName}'.");
                return;
            }

            string chosen = candidates
                .OrderBy(guid => _contentByGuid[guid].Length)
                .ThenBy(guid => _contentByGuid[guid], StringComparer.Ordinal)
                .First();
            try
            {
                if (lockers.TryAdd(chosen))
                {
                    Log($"Unlocked {kind} '{itemName}' -> {_displayByGuid[chosen]}");
                    Save(meta);
                }
            }
            catch (Exception e)
            {
                LogError($"Unlock of '{itemName}' failed: {e.Message}");
            }
        }

        private void Save(MetaGameStorage meta)
        {
            try
            {
                if (!IsMetaReady(meta))
                {
                    LogError("Refusing to save the meta data before it has been loaded.");
                    return;
                }

                SaveStorage? save = SaveService;
                if (save == null)
                {
                    Log("SaveStorage not found; the game will save later on its own.");
                    return;
                }

                save.TrySaveMetaData(meta.PullData());
                Log("Meta save requested.");
            }
            catch (Exception e)
            {
                LogError($"Meta save failed: {e.Message}");
            }
        }

        private static readonly Dictionary<string, string> LocationAliases = new()
        {
            ["completenearbyforestlocation"] = "Nearby Forest: Act 3",
            ["completedesolatesandslocation"] = "Desolate Sands: Act 3",
            ["completevoidcircuslocation"] = "Void Circus: Act 3",
            ["bossrushmode"] = "Win a Boss Rush Run",
            ["skirmishmode"] = "Win a Skirmish Run",
        };

        /// <summary>Finds the Archipelago location matching a locker content name.</summary>
        private static string? MatchLocation(string content)
        {
            if (LocationAliases.TryGetValue(content, out string? alias) &&
                GameInterface.ActiveLocationNames.Contains(alias))
            {
                return alias;
            }

            foreach (string name in GameInterface.ActiveLocationNames)
            {
                if (Normalize(name) == content)
                {
                    return name;
                }
            }

            return null;
        }

        public void UnlockClass(string gameKey) => TryUnlock("class", gameKey);
        public void UnlockRune(string gameKey) => TryUnlock("rune", gameKey);
        public void UnlockRelic(string gameKey) => TryUnlock("relic", gameKey);
        public void UnlockDice(string gameKey) => TryUnlock("dice", gameKey);
        public void UnlockHero(string gameKey) => TryUnlock("hero", gameKey);
        public void ApplyUpgrade(string gameKey) => TryUnlock("upgrade", gameKey);
        public void UnlockMode(string gameKey) => TryUnlock("mode", gameKey);

        public void GrantFiller(string gameKey)
        {
            string name = gameKey.StartsWith("Filler:", StringComparison.Ordinal)
                ? gameKey["Filler:".Length..]
                : gameKey;
            Log($"Filler received: {name}");
            _pendingFiller.Add(name);
            TryApplyPendingFiller();
            if (_pendingFiller.Contains(name))
            {
                if (name == "Reroll Token")
                {
                    Log("Filler 'Reroll Token' will add one reroll to the next reward, selection or shop window.");
                }
                else
                {
                    Log($"Filler '{name}' will be applied when a run is active.");
                }
            }
        }

        /// <summary>
        /// Applies filler to the current run once the run storage is available. Reroll tokens
        /// stay queued until a reroll-capable window (reward, picker or shop) is open.
        /// </summary>
        private void TryApplyPendingFiller()
        {
            if (_pendingFiller.Count == 0)
            {
                return;
            }

            GameStorage? storage = FindGameStorage();
            if (storage == null || storage.Map?.MapData == null)
            {
                return; // Wait until a run is active.
            }

            List<string> pending = new(_pendingFiller);
            _pendingFiller.Clear();
            foreach (string name in pending)
            {
                try
                {
                    if (name.StartsWith("Coin Pouch", StringComparison.Ordinal))
                    {
                        int coins = ParseParenthesizedAmount(name);
                        if (coins <= 0)
                        {
                            LogError($"Filler '{name}' has no coin amount.");
                            continue;
                        }

                        WalletStorage? wallet = storage.Wallet;
                        if (wallet == null)
                        {
                            _pendingFiller.Add(name);
                            continue;
                        }

                        wallet.Add(coins);
                        Log($"Applied filler '{name}': +{coins} coins.");
                    }
                    else if (name == "Healing Potion")
                    {
                        Health? health = storage.PlayerStats?.Health;
                        if (health == null)
                        {
                            _pendingFiller.Add(name);
                            continue;
                        }

                        int heal = Math.Max(1, health.Max / 4);
                        health.Increase(heal);
                        Log($"Applied filler '{name}': healed {heal} HP.");
                    }
                    else if (name == "Max HP Up")
                    {
                        Health? health = storage.PlayerStats?.Health;
                        if (health == null)
                        {
                            _pendingFiller.Add(name);
                            continue;
                        }

                        health.IncreaseAdditionalMax(5);
                        health.Increase(5);
                        Log($"Applied filler '{name}': +5 max HP.");
                    }
                    else if (name == "Dice Upgrade")
                    {
                        string? detail = ApplyDiceUpgrade(storage);
                        if (detail == null)
                        {
                            _pendingFiller.Add(name);
                        }
                        else if (detail.Length == 0)
                        {
                            LogError($"Filler '{name}': no die below value {MaxDieValue} to upgrade.");
                        }
                        else
                        {
                            Log($"Applied filler '{name}': {detail}.");
                        }
                    }
                    else if (name == "Reroll Token")
                    {
                        string? detail = ApplyRerollToken(storage);
                        if (detail == null)
                        {
                            _pendingFiller.Add(name);
                        }
                        else
                        {
                            Log($"Applied filler '{name}': {detail}.");
                        }
                    }
                    else
                    {
                        LogError($"Unknown filler '{name}'.");
                    }
                }
                catch (Exception e)
                {
                    LogError($"Filler '{name}' failed: {e.Message}");
                }
            }
        }

        /// <summary>Upgrades one carried die by one value. Returns null when dice are not ready yet.</summary>
        private static string? ApplyDiceUpgrade(GameStorage storage)
        {
            DiceStorage? dice = storage.Dice;
            if (dice == null)
            {
                return null;
            }

            var list = dice._dice;
            if (list == null)
            {
                return null;
            }

            for (int i = 0; i < list.Count; i++)
            {
                DiceStorage.Data die = list[i];
                if (die == null || die.Config == null || die.Count <= 0 || die.Value >= MaxDieValue)
                {
                    continue;
                }

                int fromValue = die.Value;
                DiceConfig config = die.Config;
                dice.Remove(config, fromValue, 1);
                dice.Add(config, fromValue + 1, 1);
                return $"upgraded {config.name} from {fromValue} to {fromValue + 1}";
            }

            return "";
        }

        /// <summary>
        /// Adds one reroll to an open reward, picker or shop window. Returns null when no
        /// reroll-capable window is open yet.
        /// </summary>
        private static string? ApplyRerollToken(GameStorage storage)
        {
            RewardScreenUI[] rewardScreens = Resources.FindObjectsOfTypeAll<RewardScreenUI>();
            foreach (RewardScreenUI window in rewardScreens)
            {
                if (IsActive(window))
                {
                    window._rerollLimitCount += 1;
                    return "added 1 reroll to the reward screen";
                }
            }

            RunePickerUI[] pickers = Resources.FindObjectsOfTypeAll<RunePickerUI>();
            foreach (RunePickerUI window in pickers)
            {
                if (IsActive(window))
                {
                    window._rerollLimit += 1;
                    window._rerollLeft += 1;
                    return "added 1 reroll to the rune/dice selection window";
                }
            }

            RealRunePickerUI[] realPickers = Resources.FindObjectsOfTypeAll<RealRunePickerUI>();
            foreach (RealRunePickerUI window in realPickers)
            {
                if (IsActive(window))
                {
                    window._rerollLimit += 1;
                    window._rerollLeft += 1;
                    return "added 1 reroll to the shop selection window";
                }
            }

            ShopUI[] shops = Resources.FindObjectsOfTypeAll<ShopUI>();
            foreach (ShopUI shop in shops)
            {
                if (!IsActive(shop))
                {
                    continue;
                }

                ShopService? service = shop._shopService;
                if (service == null || !service.CanRerollProducts())
                {
                    continue;
                }

                int cost = service.RerollProductsCost;
                if (cost > 0)
                {
                    storage.Wallet?.Add(cost);
                }

                shop.Reroll();
                return "refreshed the shop for free";
            }

            return null;
        }

        private static bool IsActive(UnityEngine.Component obj)
        {
            try
            {
                return obj != null && obj.gameObject != null && obj.gameObject.activeInHierarchy;
            }
            catch
            {
                return obj != null;
            }
        }

        private static int ParseParenthesizedAmount(string name)
        {
            int open = name.IndexOf('(');
            int close = name.IndexOf(')', open + 1);
            if (open < 0 || close <= open + 1)
            {
                return 0;
            }

            return int.TryParse(name[(open + 1)..close], out int value) ? value : 0;
        }

        private static GameStorage? FindGameStorage()
        {
            DiContainer? container = GetContainer();
            if (container == null)
            {
                return null;
            }

            try
            {
                return container.Resolve<GameStorage>();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Called when the game stops a run (win or defeat).</summary>
        internal static void OnRunStopped(RunStatisticsTracker tracker, bool isVictory)
        {
            if (!isVictory)
            {
                Log("Run ended without victory.");
                GameInterface.SendDeathLink("was defeated in Rune Dice");
                return;
            }

            if (_victoryHandled)
            {
                return;
            }

            _victoryHandled = true;
            MapVictory();
        }

        public void ApplyDeathLink(string source, string cause)
        {
            Log($"DeathLink received from {source}{(string.IsNullOrEmpty(cause) ? "" : $" ({cause})")}.");
            GameStorage? storage = FindGameStorage();
            if (storage == null || storage.Map?.MapData == null)
            {
                Log("DeathLink ignored because no run is active.");
                return;
            }

            Health? health = storage.PlayerStats?.Health;
            if (health == null)
            {
                LogError("DeathLink ignored: player health is not available.");
                return;
            }

            int damage = Math.Max(1, health.Value);
            health.Decrease(damage);
            Log($"DeathLink applied: dealt {damage} damage ({health.Value} HP left).");
        }

        /// <summary>Fallback when the Stop patch is not invoked: watch RunStatisticsTracker.IsVictory.</summary>
        private static void PollRunVictory()
        {
            GameStorage? storage = FindGameStorage();
            if (storage?.RunStats == null)
            {
                return;
            }

            bool victory;
            try
            {
                victory = storage.RunStats.IsVictory;
            }
            catch
            {
                return;
            }

            if (!victory)
            {
                _victoryHandled = false;
                return;
            }

            if (_victoryHandled)
            {
                return;
            }

            _victoryHandled = true;
            Log("Run victory detected from RunStatisticsTracker.IsVictory.");
            MapVictory();
        }

        private static void MapVictory()
        {
            try
            {
                GameStorage? storage = FindGameStorage();
                if (storage == null)
                {
                    LogError("Run victory could not be mapped: GameStorage not found.");
                    return;
                }

                string classType = "";
                try
                {
                    classType = storage.PlayerStats?.PresetConfig?.ClassType.ToString() ?? "";
                }
                catch (Exception e)
                {
                    LogError($"Could not read the winning class: {e.Message}");
                }

                int mode = 0;
                try
                {
                    mode = (int)storage.Navigation.GetGameMode();
                }
                catch (Exception e)
                {
                    LogError($"Could not read the game mode: {e.Message}");
                }

                Log($"Run victory: class='{classType}', mode={mode}.");
                List<string> checks = new();
                if (classType.Length > 0 && classType != "None" && classType != "Field" &&
                    !classType.StartsWith("TestClass", StringComparison.Ordinal))
                {
                    checks.Add($"Win a Run as {classType}");
                }

                if (mode == 4)
                {
                    checks.Add("Win a Boss Rush Run");
                }
                else if (mode == 5)
                {
                    checks.Add("Win a Skirmish Run");
                }
                else if (mode == 0 || mode == 1 || mode == 6 || mode == 7 || mode == 8 || mode == 9)
                {
                    int locationIndex = -1;
                    try
                    {
                        MapSaveDataDTO? mapData = storage.Map?.MapData;
                        if (mapData != null)
                        {
                            locationIndex = mapData.Location;
                        }
                    }
                    catch (Exception e)
                    {
                        LogError($"Could not read the completed location: {e.Message}");
                    }

                    string[] locationNames = { "Nearby Forest", "Desolate Sands", "Void Circus" };
                    if (locationIndex >= 0 && locationIndex < locationNames.Length)
                    {
                        // Clearing Act 3 means Acts 1 and 2 of that location were cleared too.
                        for (int act = 1; act <= 3; act++)
                        {
                            checks.Add($"{locationNames[locationIndex]}: Act {act}");
                        }
                    }
                    else
                    {
                        LogError($"Run victory has an unknown location index: {locationIndex}.");
                    }
                }

                List<string> active = new();
                foreach (string check in checks)
                {
                    if (GameInterface.ActiveLocationNames.Contains(check))
                    {
                        active.Add(check);
                    }
                    else
                    {
                        Log($"Skipping inactive location from run result: {check}");
                    }
                }

                if (active.Count == 0)
                {
                    return;
                }

                lock (_pendingEventChecks)
                {
                    _pendingEventChecks.AddRange(active);
                }
            }
            catch (Exception e)
            {
                LogError($"Run victory mapping failed: {e}");
            }
        }

        private void DrainEventChecks(List<string> result)
        {
            lock (_pendingEventChecks)
            {
                if (_pendingEventChecks.Count == 0)
                {
                    return;
                }

                List<string> pending = new(_pendingEventChecks);
                _pendingEventChecks.Clear();
                foreach (string location in pending)
                {
                    if (_reported.Add(location))
                    {
                        Log($"Check completed: {location} (run result)");
                        result.Add(location);
                    }
                }
            }
        }

        public void ShowNotification(string message)
        {
            Log(message);
            try
            {
                _notify?.Invoke(message);
            }
            catch (Exception e)
            {
                LogError($"Notification failed: {e.Message}");
            }
        }

        public IEnumerable<string> PollCompletedChecks()
        {
            if (DateTime.UtcNow < _nextPoll)
            {
                return Enumerable.Empty<string>();
            }

            _nextPoll = DateTime.UtcNow + TimeSpan.FromSeconds(2);
            MetaGameStorage? meta = Meta;
            if (meta == null || !IsMetaReady(meta))
            {
                return Enumerable.Empty<string>();
            }

            BuildIndex(meta);
            PollRunVictory();
            MetaSaveDataDTO? data = ReadData(meta);
            HashSet<string>? unlocked = UnlockedFrom(data);
            if (data == null || unlocked == null)
            {
                return Enumerable.Empty<string>();
            }

            if (_baselineWindowStart == DateTime.MinValue)
            {
                _baselineWindowStart = DateTime.UtcNow;
            }

            List<string> result = new();
            if (!_snapshotTaken || (_knownUnlocked.Count == 0 && unlocked.Count > 0 &&
                                    DateTime.UtcNow - _baselineWindowStart < TimeSpan.FromSeconds(60)))
            {
                // The first reads can happen before the save file is loaded; a jump from
                // 0 to many lockers right after connecting is the save loading, not checks.
                _knownUnlocked = unlocked;
                _snapshotTaken = true;
                Log($"Check baseline: {unlocked.Count} unlocked lockers.");
                TakeStatBaseline(data);
                DrainEventChecks(result);
                return result;
            }

            List<string> newly = unlocked.Except(_knownUnlocked).ToList();
            _knownUnlocked = unlocked;

            foreach (string guid in newly)
            {
                bool mappedHit = false;
                foreach ((string locationName, List<string> guids) in GameInterface.LocationLockers)
                {
                    if (guids.Contains(guid) && _reported.Add(locationName))
                    {
                        Log($"Check completed: {guid} -> {locationName} (mapped)");
                        result.Add(locationName);
                        mappedHit = true;
                    }
                }

                if (mappedHit)
                {
                    continue;
                }

                if (!_contentByGuid.TryGetValue(guid, out string? content))
                {
                    Log($"New locker without loaded config: {guid}");
                    continue;
                }

                string? location = MatchLocation(content);
                if (location == null)
                {
                    Log($"Unlocked locker has no matching AP location: {_displayByGuid[guid]}");
                    continue;
                }

                if (_reported.Add(location))
                {
                    Log($"Check completed: {_displayByGuid[guid]} -> {location}");
                    result.Add(location);
                }
            }

            result.AddRange(PollStatChecks(data));
            DrainEventChecks(result);
            return result;
        }
    }

    /// <summary>
    /// Captures the game's storage services when Zenject constructs them.
    /// Patched explicitly from the mod entry point.
    /// </summary>
    internal static class StoragePatches
    {
        internal static void MetaGameStorageSetData(MetaGameStorage __instance, MetaSaveDataDTO data) =>
            RuneDiceGameHooks.MarkMetaLoaded(__instance);

        internal static void MetaGameStorageNew(MetaGameStorage __instance) =>
            RuneDiceGameHooks.MarkMetaLoaded(__instance);

        internal static void RunStatisticsStop(RunStatisticsTracker __instance, bool isVictory) =>
            RuneDiceGameHooks.OnRunStopped(__instance, isVictory);
    }
}
