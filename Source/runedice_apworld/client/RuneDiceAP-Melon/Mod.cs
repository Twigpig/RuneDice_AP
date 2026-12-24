using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppRogue2048;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(RuneDiceAP.Mod), "Rune Dice Archipelago", "1.0.0", "RuneDiceAP")]
[assembly: MelonGame("Smart Raven Studio", "Rune Dice")]
[assembly: MelonPlatformDomain(MelonPlatformDomainAttribute.CompatibleDomains.IL2CPP)]

namespace RuneDiceAP
{
    /// <summary>
    /// MelonLoader entry point. Shares the Archipelago logic (ApClient, GameInterface)
    /// with the BepInEx variant; this file only provides the loader glue.
    /// </summary>
    public class Mod : MelonMod
    {
        private const double NotificationSeconds = 8.0;
        private const int MaxNotifications = 8;

        private MelonPreferences_Entry<string> _server = null!;
        private MelonPreferences_Entry<int> _port = null!;
        private MelonPreferences_Entry<string> _slotName = null!;
        private MelonPreferences_Entry<string> _password = null!;

        private ApClient? _client;
        private RuneDiceGameHooks _hooks = null!;
        private ConnectionMenu _menu = null!;
        private MainMenuIntegration _mainMenu = null!;
        private readonly ItemLedger _ledger = new();
        private DateTime _nextConnectAttempt = DateTime.MinValue;
        private int _connectAttempts;
        private bool _updateLogged;
        private bool _sceneLogged;

        private bool _connectEnabled = true;
        private bool _disconnectRequested;
        private string _activeServer = "";
        private int _activePort;
        private string _activeSlot = "";

        private readonly object _notificationsLock = new();
        private readonly List<(string Message, DateTime ExpiresAt)> _notifications = new();

        public override void OnInitializeMelon()
        {
            MelonPreferences_Category category = MelonPreferences.CreateCategory("RuneDiceAP", "Rune Dice Archipelago");
            _server = category.CreateEntry("Server", "archipelago.gg", "Archipelago server address");
            _port = category.CreateEntry("Port", 38281, "Archipelago server port");
            _slotName = category.CreateEntry("SlotName", "Player1", "Slot name");
            _password = category.CreateEntry("Password", "", "Server password");

            _activeServer = _server.Value;
            _activePort = _port.Value;
            _activeSlot = _slotName.Value;

            _menu = new ConnectionMenu
            {
                LoadDraft = () => (_server.Value, _port.Value.ToString(), _slotName.Value, _password.Value),
                Status = GetStatusText,
                Connect = ConnectFromMenu,
                Disconnect = DisconnectFromMenu,
                Save = SaveFromMenu,
                Log = message => LoggerInstance.Msg(message),
                SaveLocation = "UserData/MelonPreferences.cfg",
            };

            _mainMenu = new MainMenuIntegration(OpenConnectionMenu, _menu);
            _hooks = new RuneDiceGameHooks(Notify);
            GameInterface.SetHooks(_hooks);

            try
            {
                PatchMethod(typeof(MetaGameStorage), "SetData", new[] { typeof(MetaSaveDataDTO) },
                    nameof(StoragePatches.MetaGameStorageSetData));
                PatchMethod(typeof(MetaGameStorage), "New", Type.EmptyTypes,
                    nameof(StoragePatches.MetaGameStorageNew));
                PatchMethod(typeof(RunStatisticsTracker), "Stop", new[] { typeof(bool) },
                    nameof(StoragePatches.RunStatisticsStop));
            }
            catch (Exception e)
            {
                LoggerInstance.Error($"Harmony patching failed: {e}");
            }

            LoggerInstance.Msg("Rune Dice Archipelago loaded. Use the Archipelago button in the main menu or press F8.");
            Notify("Use the Archipelago button in the main menu (or press F8) to configure the server.");
        }

        public override void OnUpdate()
        {
            if (!_updateLogged)
            {
                _updateLogged = true;
                LoggerInstance.Msg("OnUpdate callback fired.");
            }

            try
            {
                _mainMenu.Pump();
            }
            catch (Exception e)
            {
                LoggerInstance.Error($"Main menu integration failed: {e}");
            }

            Tick();
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (!_sceneLogged)
            {
                _sceneLogged = true;
                LoggerInstance.Msg($"Scene loaded: {sceneName}");
            }
        }

        private void PatchMethod(Type type, string methodName, Type[] parameterTypes, string postfixName)
        {
            MethodInfo? method = type.GetMethod(methodName, parameterTypes);
            MethodInfo? postfix = typeof(StoragePatches).GetMethod(
                postfixName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (method == null || postfix == null)
            {
                LoggerInstance.Error($"Cannot patch {type.Name}.{methodName}: method found={method != null}, postfix found={postfix != null}.");
                return;
            }

            HarmonyInstance.Patch(method, postfix: new HarmonyMethod(postfix));
            LoggerInstance.Msg($"Patched {type.Name}.{methodName}");
        }

        private void Tick()
        {
            try
            {
                _hooks.Pump();
            }
            catch (Exception e)
            {
                LoggerInstance.Error($"Hook pump failed: {e}");
            }

            try
            {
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

                    _activeServer = _server.Value;
                    _activePort = _port.Value;
                    _activeSlot = _slotName.Value;
                    _client = new ApClient(_server.Value, _port.Value, _slotName.Value, _password.Value, _ledger);
                    // Connecting blocks; keep it off the game's main thread.
                    ApClient client = _client;
                    LoggerInstance.Msg($"Connecting to Archipelago at {_server.Value}:{_port.Value} as {_slotName.Value}...");
                    System.Threading.Tasks.Task.Run(client.Connect);
                    return;
                }

                if (_client.NeedsReconnect)
                {
                    int attempt = _connectAttempts++;
                    double delaySeconds = Math.Min(60.0, 5.0 * Math.Pow(2, Math.Min(attempt, 4)));
                    _nextConnectAttempt = DateTime.UtcNow.AddSeconds(delaySeconds);
                    LoggerInstance.Warning($"Archipelago connection unavailable; retrying in {delaySeconds:0}s.");

                    try
                    {
                        _client.Disconnect();
                    }
                    catch (Exception e)
                    {
                        LoggerInstance.Warning($"Could not close the old Archipelago session: {e.Message}");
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
            catch (Exception e)
            {
                LoggerInstance.Error($"Archipelago client failed: {e}");
            }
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
                LoggerInstance.Warning($"Disconnect failed: {e.Message}");
            }
        }

        private void Notify(string message)
        {
            LoggerInstance.Msg(message);
            lock (_notificationsLock)
            {
                DateTime now = DateTime.UtcNow;
                _notifications.RemoveAll(entry => entry.ExpiresAt <= now);
                _notifications.Add((message, now.AddSeconds(NotificationSeconds)));
                while (_notifications.Count > MaxNotifications)
                {
                    _notifications.RemoveAt(0);
                }
            }
        }

        public override void OnGUI()
        {
            _menu.HandleHotkey();
            if (_menu.NativeMode)
            {
                _menu.HandleKeyboardInput();
            }
            else
            {
                _menu.Draw();
            }

            List<string> messages = new();
            DateTime now = DateTime.UtcNow;
            lock (_notificationsLock)
            {
                _notifications.RemoveAll(entry => entry.ExpiresAt <= now);
                foreach ((string message, DateTime _) in _notifications)
                {
                    messages.Add(message);
                }
            }

            if (messages.Count == 0)
            {
                return;
            }

            try
            {
                float y = 10f;
                foreach (string message in messages)
                {
                    Rect box = new Rect(10f, y, 640f, 24f);
                    UnityEngine.GUI.Box(box, "");
                    UnityEngine.GUI.Label(new Rect(box.x + 4f, box.y + 2f, box.width - 8f, box.height - 4f), message);
                    y += box.height + 2f;
                }
            }
            catch (Exception e)
            {
                LoggerInstance.Error($"Could not draw notification: {e.Message}");
            }
        }

        private void OpenConnectionMenu()
        {
            if (!_menu.IsOpen)
            {
                _menu.Toggle();
            }
        }

        private void SavePreferences(string host, int port, string slot, string password)
        {
            _server.Value = host;
            _port.Value = port;
            _slotName.Value = slot;
            _password.Value = password;
            try
            {
                MelonPreferences.Save();
            }
            catch (Exception e)
            {
                LoggerInstance.Warning($"Could not save MelonPreferences: {e.Message}");
            }
        }

        private void SaveFromMenu(string host, int port, string slot, string password)
        {
            SavePreferences(host, port, slot, password);
            _menu.SetSavedMessage(host, port, slot);
            LoggerInstance.Msg(_menu.Message);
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
            LoggerInstance.Msg(_menu.Message);
        }

        private void DisconnectFromMenu()
        {
            _connectEnabled = false;
            if (_client == null)
            {
                _menu.Message = "Disconnected.";
                LoggerInstance.Msg(_menu.Message);
                return;
            }

            if (_client.ConnectFinished || _client.Connected)
            {
                DisconnectClient();
                _menu.Message = "Disconnected.";
                LoggerInstance.Msg(_menu.Message);
            }
            else
            {
                _disconnectRequested = true;
                _menu.Message = "Disconnecting...";
                LoggerInstance.Msg(_menu.Message);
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

        public override void OnDeinitializeMelon()
        {
            _connectEnabled = false;
            DisconnectClient();
        }
    }

    /// <summary>Shim so the shared sources can log through the loader's logger.</summary>
    internal static class Plugin
    {
        internal static readonly LogProxy Logger = new();
    }

    internal sealed class LogProxy
    {
        public void LogInfo(string data) => MelonLogger.Msg(data);
        public void LogWarning(string data) => MelonLogger.Warning(data);
        public void LogError(string data) => MelonLogger.Error(data);
    }
}
