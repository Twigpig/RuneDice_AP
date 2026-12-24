using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.Models;

namespace RuneDiceAP
{
    public sealed record ReceivedItem(string ItemName, string PlayerName, int Index, long ItemId);

    /// <summary>
    /// Tracks which items have already been applied to the game. The server replays its
    /// item list from index 0 whenever a session (re)connects; entries that match what
    /// was applied before are skipped, while new items are granted exactly once.
    /// </summary>
    public sealed class ItemLedger
    {
        private readonly List<ReceivedItem> _granted = new();

        /// <summary>Total number of items already applied to the game.</summary>
        public int GrantedCount => _granted.Count;

        /// <summary>Forgets all applied items (used when switching to a different server or slot).</summary>
        public void Reset()
        {
            _granted.Clear();
        }

        public bool IsAlreadyGranted(ReceivedItem item)
        {
            if (item.Index < 0 || item.Index >= _granted.Count)
            {
                return false;
            }

            ReceivedItem previous = _granted[item.Index];
            return previous.ItemId == item.ItemId &&
                   previous.ItemName == item.ItemName &&
                   previous.PlayerName == item.PlayerName;
        }

        public void MarkGranted(ReceivedItem item)
        {
            if (item.Index < _granted.Count)
            {
                // The server's item sequence changed (for example it restarted from an older
                // save); keep the matching prefix and re-apply from this index on.
                _granted.RemoveRange(item.Index, _granted.Count - item.Index);
            }

            while (_granted.Count < item.Index)
            {
                _granted.Add(new ReceivedItem("", "", _granted.Count, 0));
            }

            _granted.Add(item);
        }
    }

    /// <summary>
    /// Owns the Archipelago session: connection, item delivery and check reporting.
    ///
    /// <see cref="Connect"/> runs on a background thread; socket callbacks only enqueue
    /// work. <see cref="Poll"/> drains the queue on the game's main thread, because
    /// touching IL2CPP objects from other threads is not safe.
    /// </summary>
    public sealed class ApClient
    {
        private readonly string _host;
        private readonly int _port;
        private readonly string _slotName;
        private readonly string _password;
        private readonly ItemLedger _ledger;

        private ArchipelagoSession? _session;
        private volatile bool _connected;
        private volatile bool _connectFinished;
        private volatile string _status = "Connecting...";
        private int _disconnectLogged;
        private readonly object _slotDataLock = new();
        private IDictionary<string, object>? _slotData;
        private Func<string, long>? _locationIdResolver;
        private int _sessionItemIndex;

        private readonly ConcurrentQueue<ReceivedItem> _incoming = new();
        private readonly ConcurrentQueue<(string Source, string Cause)> _deathLinks = new();
        private readonly HashSet<long> _sentChecks = new();
        private DeathLinkService? _deathLinkService;

        public ApClient(string host, int port, string slotName, string password, ItemLedger? ledger = null)
        {
            _host = host;
            _port = port;
            _slotName = slotName;
            _password = password;
            _ledger = ledger ?? new ItemLedger();
        }

        public bool Connected => _connected;

        /// <summary>Human-readable status for the in-game connection menu.</summary>
        public string Status => _status;

        /// <summary>True once the initial connection attempt has succeeded or failed.</summary>
        public bool ConnectFinished => _connectFinished;

        /// <summary>True when the session has ended and the caller should create a new client.</summary>
        public bool NeedsReconnect => _connectFinished && !_connected;

        /// <summary>Blocking connect; call from a background thread.</summary>
        public void Connect()
        {
            _status = "Connecting...";
            try
            {
                ArchipelagoSession session = ArchipelagoSessionFactory.CreateSession(_host, _port);
                _session = session;
                session.Items.ItemReceived += OnItemReceived;
                session.Socket.SocketClosed += OnSocketClosed;
                session.Socket.ErrorReceived += OnSocketError;

                LoginResult result = session.TryConnectAndLogin(
                    "Rune Dice",
                    _slotName,
                    ItemsHandlingFlags.AllItems,
                    password: string.IsNullOrEmpty(_password) ? null : _password,
                    requestSlotData: true);

                if (result is LoginSuccessful login)
                {
                    lock (_slotDataLock)
                    {
                        _slotData = login.SlotData;
                        _locationIdResolver = name => session.Locations.GetLocationIdFromName("Rune Dice", name);
                    }

                    Interlocked.Exchange(ref _disconnectLogged, 0);
                    _status = "Connected";
                    _connected = true;
                    Plugin.Logger.LogInfo($"Connected to Archipelago as {_slotName}.");
                }
                else if (result is LoginFailure failure)
                {
                    _status = $"Connection failed: {string.Join(", ", failure.Errors)}";
                    Plugin.Logger.LogError($"Could not connect: {string.Join(", ", failure.Errors)}");
                    DetachSession();
                }
            }
            catch (Exception e)
            {
                _status = $"Connection error: {e.Message}";
                Plugin.Logger.LogError($"Connection error: {e.Message}");
                DetachSession();
            }
            finally
            {
                _connectFinished = true;
            }
        }

        private void OnSocketClosed(string reason)
        {
            MarkDisconnected(string.IsNullOrEmpty(reason) ? "closed by server" : reason);
        }

        private void OnDeathLinkReceived(DeathLink deathLink)
        {
            // Socket thread: queue for the main thread.
            _deathLinks.Enqueue((deathLink.Source ?? "Unknown", deathLink.Cause ?? ""));
        }

        private void SetupDeathLink(ArchipelagoSession session)
        {
            if (!GameInterface.DeathLinkEnabled)
            {
                _deathLinkService?.DisableDeathLink();
                GameInterface.DeathLinkSender = null;
                return;
            }

            if (_deathLinkService == null)
            {
                _deathLinkService = session.CreateDeathLinkService();
                _deathLinkService.OnDeathLinkReceived += OnDeathLinkReceived;
            }

            _deathLinkService.EnableDeathLink();
            GameInterface.DeathLinkSender = cause =>
            {
                try
                {
                    _deathLinkService?.SendDeathLink(new DeathLink(_slotName, cause));
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning($"Could not send DeathLink: {e.Message}");
                }
            };
            Plugin.Logger.LogInfo("DeathLink enabled.");
        }

        private void OnSocketError(Exception error, string message)
        {
            // MultiClient.Net reports an aborted socket through ErrorReceived, not SocketClosed.
            ArchipelagoSession? session = _session;
            bool stillConnected = false;
            try
            {
                stillConnected = session != null && session.Socket.Connected;
            }
            catch
            {
                stillConnected = false;
            }

            if (!stillConnected)
            {
                MarkDisconnected($"socket error: {message}");
            }
        }

        private void MarkDisconnected(string reason)
        {
            _connected = false;
            _status = $"Disconnected: {reason}";
            if (Interlocked.Exchange(ref _disconnectLogged, 1) == 0)
            {
                Plugin.Logger.LogWarning($"Archipelago connection closed: {reason}");
            }
        }

        private static void Unhook(ArchipelagoSession session, ApClient client)
        {
            try
            {
                session.Items.ItemReceived -= client.OnItemReceived;
                session.Socket.SocketClosed -= client.OnSocketClosed;
                session.Socket.ErrorReceived -= client.OnSocketError;
            }
            catch
            {
                // Session already disposed.
            }
        }

        /// <summary>Detaches the event handlers of the current session without blocking.</summary>
        private void DetachSession()
        {
            _connected = false;
            if (_deathLinkService != null)
            {
                _deathLinkService.OnDeathLinkReceived -= OnDeathLinkReceived;
                _deathLinkService = null;
            }

            GameInterface.DeathLinkSender = null;
            ArchipelagoSession? session = _session;
            _session = null;
            if (session != null)
            {
                Unhook(session, this);
            }
        }

        public void Disconnect()
        {
            _connected = false;
            _status = "Disconnected";
            if (_deathLinkService != null)
            {
                _deathLinkService.OnDeathLinkReceived -= OnDeathLinkReceived;
                _deathLinkService = null;
            }

            GameInterface.DeathLinkSender = null;
            ArchipelagoSession? session = _session;
            _session = null;
            if (session != null)
            {
                Unhook(session, this);
                try
                {
                    session.Socket.DisconnectAsync().Wait(1000);
                }
                catch
                {
                    // Socket already closing during shutdown.
                }
            }
        }

        /// <summary>Called from the game's update loop (main thread).</summary>
        public void Poll()
        {
            if (_connected)
            {
                try
                {
                    if (_session == null || !_session.Socket.Connected)
                    {
                        MarkDisconnected("socket no longer connected");
                    }
                }
                catch
                {
                    MarkDisconnected("socket no longer connected");
                }
            }

            // Apply slot data on the main thread once the connection is up.
            if (_connected)
            {
                IDictionary<string, object>? slotData = null;
                Func<string, long>? resolver = null;
                lock (_slotDataLock)
                {
                    if (_slotData != null && _locationIdResolver != null)
                    {
                        slotData = _slotData;
                        resolver = _locationIdResolver;
                        _slotData = null;
                        _locationIdResolver = null;
                    }
                }

                if (slotData != null && resolver != null)
                {
                    GameInterface.Initialize(slotData, resolver);
                    SetupDeathLink(_session!);
                    Plugin.Logger.LogInfo("Slot data applied; ready to deliver items.");
                }
            }

            while (_deathLinks.TryDequeue(out (string Source, string Cause) death))
            {
                GameInterface.ReceiveDeathLink(death.Source, death.Cause);
            }

            while (_incoming.TryDequeue(out ReceivedItem? item))
            {
                if (_ledger.IsAlreadyGranted(item))
                {
                    // Already applied before a reconnect; the server replays its item list.
                    Plugin.Logger.LogInfo($"Skipping already applied item #{item.Index}: {item.ItemName}");
                    continue;
                }

                Plugin.Logger.LogInfo($"Received item: {item.ItemName} (from {item.PlayerName})");
                GameInterface.Notify($"Received {item.ItemName} from {item.PlayerName}");
                GameInterface.GrantItem(item.ItemName);
                _ledger.MarkGranted(item);
            }

            ArchipelagoSession? session = _session;
            if (!_connected || session == null)
            {
                return;
            }

            foreach (long locationId in GameInterface.PollCompletedChecks())
            {
                if (_sentChecks.Add(locationId))
                {
                    try
                    {
                        session.Locations.CompleteLocationChecks(locationId);
                    }
                    catch (Exception e)
                    {
                        _sentChecks.Remove(locationId);
                        Plugin.Logger.LogWarning($"Could not send check {locationId}: {e.Message}");
                    }
                }
            }
        }

        private void OnItemReceived(ReceivedItemsHelper helper)
        {
            // Socket thread: only enqueue, never touch game objects here.
            while (helper.Any())
            {
                ItemInfo item = helper.DequeueItem();
                int index = Interlocked.Increment(ref _sessionItemIndex) - 1;
                _incoming.Enqueue(new ReceivedItem(item.ItemName, item.Player.Name, index, item.ItemId));
            }
        }
    }
}
