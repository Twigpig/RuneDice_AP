using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Il2CppRogue2048;
using UnityEngine;

namespace RuneDiceAP
{
    /// <summary>
    /// BepInEx plugin entry point. Loads the Archipelago client and a small Unity
    /// behaviour that drives it every frame.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BasePlugin
    {
        public const string PluginGuid = "com.runedice.ap";
        public const string PluginName = "Rune Dice Archipelago";
        public const string PluginVersion = "1.0.0";

        internal static ManualLogSource Logger = null!;
        internal static ConfigFile GameConfig = null!;
        internal static ConfigEntry<string> ServerAddress = null!;
        internal static ConfigEntry<int> ServerPort = null!;
        internal static ConfigEntry<string> SlotName = null!;
        internal static ConfigEntry<string> Password = null!;
        internal static RuneDiceGameHooks Hooks = null!;

        public override void Load()
        {
            Logger = Log;
            GameConfig = Config;
            ServerAddress = Config.Bind("Connection", "Server", "archipelago.gg", "Archipelago server address.");
            ServerPort = Config.Bind("Connection", "Port", 38281, "Archipelago server port.");
            SlotName = Config.Bind("Connection", "SlotName", "Player1", "Your slot name.");
            Password = Config.Bind("Connection", "Password", "", "Server password, if any.");

            Hooks = new RuneDiceGameHooks();
            GameInterface.SetHooks(Hooks);

            try
            {
                Harmony harmony = new Harmony(PluginGuid);
                PatchMethod(harmony, typeof(MetaGameStorage), "SetData", new[] { typeof(MetaSaveDataDTO) },
                    nameof(StoragePatches.MetaGameStorageSetData));
                PatchMethod(harmony, typeof(MetaGameStorage), "New", Type.EmptyTypes,
                    nameof(StoragePatches.MetaGameStorageNew));
                PatchMethod(harmony, typeof(RunStatisticsTracker), "Stop", new[] { typeof(bool) },
                    nameof(StoragePatches.RunStatisticsStop));
            }
            catch (Exception e)
            {
                Logger.LogError($"Harmony patching failed: {e}");
            }

            ClassInjector.RegisterTypeInIl2Cpp<ApBehaviour>();
            AddComponent<ApBehaviour>();

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded. Press F8 to open the connection menu.");
        }

        private static void PatchMethod(Harmony harmony, Type type, string methodName, Type[] parameterTypes, string postfixName)
        {
            MethodInfo? method = type.GetMethod(methodName, parameterTypes);
            MethodInfo? postfix = typeof(StoragePatches).GetMethod(
                postfixName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (method == null || postfix == null)
            {
                Logger.LogError($"Cannot patch {type.Name}.{methodName}: method found={method != null}, postfix found={postfix != null}.");
                return;
            }

            harmony.Patch(method, postfix: new HarmonyMethod(postfix));
            Logger.LogInfo($"Patched {type.Name}.{methodName}");
        }
    }

    /// <summary>
    /// Unity behaviour that pumps the client. Runs every frame, but the client
    /// itself only does work on events and on a polling interval.
    /// </summary>
    public class ApBehaviour : MonoBehaviour
    {
        private ApClient? _client;
        private readonly ItemLedger _ledger = new();
        private DateTime _nextConnectAttempt = DateTime.MinValue;
        private int _connectAttempts;

        private ConnectionMenu _menu = null!;
        private bool _connectEnabled = true;
        private bool _disconnectRequested;
        private string _activeServer = "";
        private int _activePort;
        private string _activeSlot = "";

        public ApBehaviour(IntPtr pointer) : base(pointer)
        {
        }

        private void EnsureMenu()
        {
            if (_menu != null)
            {
                return;
            }

            _menu = new ConnectionMenu
            {
                LoadDraft = () => (Plugin.ServerAddress.Value, Plugin.ServerPort.Value.ToString(), Plugin.SlotName.Value, Plugin.Password.Value),
                Status = GetStatusText,
                Connect = ConnectFromMenu,
                Disconnect = DisconnectFromMenu,
                Save = SaveFromMenu,
                Log = message => Plugin.Logger.LogInfo(message),
                SaveLocation = "BepInEx/config/com.runedice.ap.cfg",
            };
            DeployDraftFromConfig();
        }

        private void DeployDraftFromConfig()
        {
            _activeServer = Plugin.ServerAddress.Value;
            _activePort = Plugin.ServerPort.Value;
            _activeSlot = Plugin.SlotName.Value;
        }

        private void Update()
        {
            EnsureMenu();
            Plugin.Hooks?.Pump();

            if (_disconnectRequested && _client != null && _client.ConnectFinished)
            {
                DisconnectClient();
                _disconnectRequested = false;
                return;
            }

            if (!_connectEnabled)
            {
                return;
            }

            if (_client == null)
            {
                if (DateTime.UtcNow < _nextConnectAttempt)
                {
                    return;
                }

                _activeServer = Plugin.ServerAddress.Value;
                _activePort = Plugin.ServerPort.Value;
                _activeSlot = Plugin.SlotName.Value;
                _client = new ApClient(
                    Plugin.ServerAddress.Value,
                    Plugin.ServerPort.Value,
                    Plugin.SlotName.Value,
                    Plugin.Password.Value,
                    _ledger);
                Plugin.Logger.LogInfo($"Connecting to Archipelago at {Plugin.ServerAddress.Value}:{Plugin.ServerPort.Value} as {Plugin.SlotName.Value}...");
                // Connecting blocks; keep it off the game's main thread.
                ApClient client = _client;
                System.Threading.Tasks.Task.Run(client.Connect);
                return;
            }

            if (_client.NeedsReconnect)
            {
                int attempt = _connectAttempts++;
                double delaySeconds = Math.Min(60.0, 5.0 * Math.Pow(2, Math.Min(attempt, 4)));
                _nextConnectAttempt = DateTime.UtcNow.AddSeconds(delaySeconds);
                Plugin.Logger.LogWarning($"Archipelago connection unavailable; retrying in {delaySeconds:0}s.");
                try
                {
                    _client.Disconnect();
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning($"Could not close the old Archipelago session: {e.Message}");
                }

                _client = null;
                return;
            }

            if (!_client.Connected)
            {
                return;
            }

            if (_menu.Message.StartsWith("Connecting to", StringComparison.Ordinal))
            {
                _menu.Message = "";
            }

            _connectAttempts = 0;
            _client.Poll();
        }

        private void DisconnectClient()
        {
            ApClient? client = _client;
            _client = null;
            if (client == null)
            {
                return;
            }

            try
            {
                client.Disconnect();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Disconnect failed: {e.Message}");
            }
        }

        private void SavePreferences(string host, int port, string slot, string password)
        {
            Plugin.ServerAddress.Value = host;
            Plugin.ServerPort.Value = port;
            Plugin.SlotName.Value = slot;
            Plugin.Password.Value = password;
            try
            {
                Plugin.GameConfig.Save();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Could not save config: {e.Message}");
            }
        }

        private void SaveFromMenu(string host, int port, string slot, string password)
        {
            SavePreferences(host, port, slot, password);
            _menu.SetSavedMessage(host, port, slot);
            Plugin.Logger.LogInfo(_menu.Message);
        }

        private void ConnectFromMenu(string host, int port, string slot, string password)
        {
            if (_client != null && !_client.ConnectFinished)
            {
                _menu.Message = "A connection attempt is in progress; try again in a moment.";
                return;
            }

            bool targetChanged = host != _activeServer || port != _activePort || slot != _activeSlot;
            SavePreferences(host, port, slot, password);
            if (targetChanged)
            {
                _ledger.Reset();
            }

            _activeServer = host;
            _activePort = port;
            _activeSlot = slot;
            _connectEnabled = true;
            _disconnectRequested = false;
            _connectAttempts = 0;
            _nextConnectAttempt = DateTime.MinValue;
            DisconnectClient();
            _menu.Message = $"Connecting to {host}:{port} as {slot}...";
            Plugin.Logger.LogInfo(_menu.Message);
        }

        private void DisconnectFromMenu()
        {
            _connectEnabled = false;
            if (_client == null)
            {
                _menu.Message = "Disconnected.";
                Plugin.Logger.LogInfo(_menu.Message);
                return;
            }

            if (_client.ConnectFinished || _client.Connected)
            {
                DisconnectClient();
                _menu.Message = "Disconnected.";
                Plugin.Logger.LogInfo(_menu.Message);
            }
            else
            {
                _disconnectRequested = true;
                _menu.Message = "Disconnecting...";
                Plugin.Logger.LogInfo(_menu.Message);
            }
        }

        private string GetStatusText()
        {
            if (_disconnectRequested)
            {
                return "Disconnecting...";
            }

            if (!_connectEnabled)
            {
                return _client == null ? "Disconnected (auto-connect off)" : _client.Status;
            }

            if (_client == null)
            {
                if (DateTime.UtcNow < _nextConnectAttempt)
                {
                    double seconds = Math.Max(0.0, (_nextConnectAttempt - DateTime.UtcNow).TotalSeconds);
                    return $"Retrying in {Math.Ceiling(seconds):0}s...";
                }

                return "Connecting...";
            }

            if (_client.Connected)
            {
                return $"Connected to {_activeServer}:{_activePort} as {_activeSlot}";
            }

            return _client.Status;
        }

        private void OnGUI()
        {
            EnsureMenu();
            _menu.HandleHotkey();
            _menu.Draw();
        }

        private void OnDestroy()
        {
            _connectEnabled = false;
            DisconnectClient();
        }
    }
}
