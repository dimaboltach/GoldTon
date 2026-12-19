using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using GoldTon.Player;
using GoldTon.World;
using UnityEngine;

namespace GoldTon.Network
{
    /// <summary>
    /// Lightweight LAN / IP co-op for «Сердце горы» (no external packages): the host listens on TCP port 7777, friends
    /// connect by the host's IP (or 127.0.0.1 on one PC). The host owns the world: it sends the voxel snapshot on
    /// join, applies every dig (its own and clients' requests), relays them as deterministic DIG events, and streams
    /// the shared economy state (gold in kg, money, backpack, upgrades, skills, goals) several times per second.
    /// Clients see each other and the host as low-poly miners, dig the same mountain, and buy upgrades through the host.
    /// Protocol is a plain line-oriented text protocol (fields separated by '|', invariant culture), so it is easy
    /// to debug and to test with a raw TcpClient in PlayMode tests.
    /// </summary>
    public sealed class NetworkSession : MonoBehaviour
    {
        public const int DefaultPort = 7777;
        private const float PlayerSendInterval = 0.05f;
        private const float StateSendInterval = 0.2f;
        private const float WeatherSendInterval = 0.5f;

        public struct CoopPlayerInfo
        {
            public int Id;
            public string Name;
            public bool IsHost;
            public bool IsLocal;
        }

        public struct RemoteAvatarInfo
        {
            public int Id;
            public string Name;
            public Vector3 HeadPosition;
        }

        private sealed class Peer
        {
            public int Id;
            public string Nickname = string.Empty;
            public CharacterLook Look = CharacterLook.Default;
            public TcpClient Client;
            public StreamWriter Writer;
            public readonly object WriteLock = new object();
            public Thread ReaderThread;
        }

        private sealed class RemoteAvatar
        {
            public GameObject Root;
            public Transform Body;
            public Transform RightArm;
            public Transform LeftArm;
            public Transform LeftLeg;
            public Transform RightLeg;
            public Transform ToolRoot;
            public Transform[] ToolModels;
            public Vector3 TargetPosition;
            public float TargetYaw;
            public float TargetPitch;
            public float TargetSwing;
            public int Tool;
            public float CurrentSwing;
            public float RemoteYawSpeed;
            public string Nickname = string.Empty;
            public CharacterLook Look;
            public Material SkinMaterial;
            public Material UniformMaterial;
            public Material AccentMaterial;
            public Material HairMaterial;
            public Material EyeMaterial;
            public Material BackpackMaterial;
            public Material BackpackAccentMaterial;
            public Material BackpackStrapMaterial;
            public GameObject[] HairStyles;
            public GameObject[] HeadwearModels;
        }

        private readonly ConcurrentQueue<(int sender, string line)> _inbox = new ConcurrentQueue<(int, string)>();
        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();
        private readonly Dictionary<int, RemoteAvatar> _avatars = new Dictionary<int, RemoteAvatar>();
        private readonly Dictionary<int, string> _playerNames = new Dictionary<int, string>();
        private readonly Dictionary<int, CharacterLook> _playerLooks = new Dictionary<int, CharacterLook>();
        private const string NicknamePrefKey = "gt_nickname";
        private string _nickname = "Шахтёр";
        private CharacterLook _look = CharacterLook.Default;
        private GameSession _session;
        private TcpListener _listener;
        private Thread _acceptThread;
        private TcpClient _clientSocket;
        private StreamWriter _clientWriter;
        private Thread _clientReadThread;
        private volatile bool _running;
        private int _nextPeerId = 1;
        private int _localPlayerId;
        private int _clientKnownPlayers = 1;
        private bool _isHost;
        private bool _isClient;
        private bool _joined;
        private float _playerSendTimer;
        private float _stateSendTimer;
        private float _weatherSendTimer;
        private int _lastWeatherSentKind = -1;
        private string _lastStatePayload = string.Empty;
        private string _status = "Не подключено";
        private string _lastError = string.Empty;

        // ------------------------------------------------------------------ Public state (UI, tests)

        public bool IsHost => _isHost;

        public bool IsClient => _isClient;

        /// <summary>True on a client that has received the host's world snapshot and is in the co-op session.</summary>
        public bool IsConnectedClient => _isClient && _joined;

        public bool IsConnected => _isHost || (_isClient && _joined);

        public int LocalPlayerId => _localPlayerId;

        public int PlayerCount => _isHost ? 1 + _peers.Count : (_isClient ? Mathf.Max(1, _clientKnownPlayers) : 1 + _peers.Count);

        public int RemoteAvatarCount => _avatars.Count;

        public string Status => _status;

        public string LastError => _lastError;

        /// <summary>Local player nickname (set in the co-op window before hosting/joining; persisted in PlayerPrefs).</summary>
        public string Nickname
        {
            get => _nickname;
            set
            {
                string clean = SanitizeNickname(value);
                if (_nickname == clean)
                {
                    return;
                }

                _nickname = clean;
                PlayerPrefs.SetString(NicknamePrefKey, _nickname);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Local player's character customization (v2.24): persisted in PlayerPrefs and pushed to the host / all peers
        /// immediately. The same look drives the live preview, the network tab and the remote 3D miner model.
        /// </summary>
        public CharacterLook Look
        {
            get => _look;
            set
            {
                CharacterLook clean = value.Sanitized();
                if (_look == clean)
                {
                    return;
                }

                _look = clean;
                _look.SavePrefs();
                if (_isHost)
                {
                    BroadcastFromHost(-1, "PLOOK|0|" + _look.ToWire());
                }
                else if (IsConnectedClient)
                {
                    SendToHost("LOOK|" + _look.ToWire());
                }

                Changed?.Invoke();
            }
        }

        public static string SanitizeNickname(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "Шахтёр";
            }

            var sb = new StringBuilder(16);
            string trimmed = raw.Trim();
            for (int i = 0; i < trimmed.Length && sb.Length < 16; i++)
            {
                char c = trimmed[i];
                if (c == '|' || c == '\n' || c == '\r' || c == '\t' || char.IsControl(c))
                {
                    continue;
                }

                sb.Append(c);
            }

            return sb.Length == 0 ? "Шахтёр" : sb.ToString();
        }

        private static string SanitizeChat(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(120);
            string trimmed = raw.Trim();
            for (int i = 0; i < trimmed.Length && sb.Length < 120; i++)
            {
                char c = trimmed[i];
                if (c == '|' || c == '\n' || c == '\r' || c == '\t' || char.IsControl(c))
                {
                    sb.Append(' ');
                }
                else
                {
                    sb.Append(c);
                }
            }

            return sb.ToString().Trim();
        }

        /// <summary>All known players in the current co-op session: the host, this client and connected peers with names.</summary>
        public List<CoopPlayerInfo> GetPlayers()
        {
            var result = new List<CoopPlayerInfo>();
            if (_isHost)
            {
                result.Add(new CoopPlayerInfo { Id = 0, Name = _nickname, IsHost = true, IsLocal = true });
                foreach (Peer peer in _peers.Values)
                {
                    string name = string.IsNullOrEmpty(peer.Nickname) ? "Игрок " + peer.Id : peer.Nickname;
                    result.Add(new CoopPlayerInfo { Id = peer.Id, Name = name, IsHost = false, IsLocal = false });
                }
            }
            else if (_isClient)
            {
                int selfId = Mathf.Max(0, _localPlayerId);
                var ids = new SortedSet<int> { 0, selfId };
                foreach (int id in _playerNames.Keys)
                {
                    ids.Add(id);
                }

                foreach (int id in ids)
                {
                    string name;
                    if (id == selfId)
                    {
                        name = _nickname;
                    }
                    else if (_playerNames.TryGetValue(id, out string known))
                    {
                        name = known;
                    }
                    else
                    {
                        name = id == 0 ? "Хост" : "Игрок " + id;
                    }

                    result.Add(new CoopPlayerInfo { Id = id, Name = name, IsHost = id == 0, IsLocal = id == selfId });
                }
            }
            else
            {
                result.Add(new CoopPlayerInfo { Id = 0, Name = _nickname, IsHost = false, IsLocal = true });
            }

            return result;
        }

        /// <summary>World-space nameplates for all remote miners (their nicknames above their heads in the HUD).</summary>
        public void GetRemoteAvatars(List<RemoteAvatarInfo> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            foreach (KeyValuePair<int, RemoteAvatar> pair in _avatars)
            {
                RemoteAvatar avatar = pair.Value;
                if (avatar == null || avatar.Root == null)
                {
                    continue;
                }

                string name = avatar.Nickname;
                if (string.IsNullOrEmpty(name) && _playerNames.TryGetValue(pair.Key, out string known))
                {
                    name = known;
                }

                if (string.IsNullOrEmpty(name))
                {
                    name = pair.Key == 0 ? "Хост" : "Игрок " + pair.Key;
                }

                results.Add(new RemoteAvatarInfo
                {
                    Id = pair.Key,
                    Name = name,
                    HeadPosition = avatar.Root.transform.position + (Vector3.up * 2.35f)
                });
            }
        }

        public event Action Changed;

        private void Awake()
        {
            _nickname = SanitizeNickname(PlayerPrefs.GetString(NicknamePrefKey, string.Empty));
            _look = CharacterLook.LoadPrefs();
        }

        public void Configure(GameSession session)
        {
            _session = session;
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }

            DrainInbox();

            if (_isHost && _peers.Count > 0)
            {
                _playerSendTimer -= Time.unscaledDeltaTime;
                if (_playerSendTimer <= 0f)
                {
                    _playerSendTimer = PlayerSendInterval;
                    BroadcastFromHost(0, BuildPlayerLine(0));
                }

                _stateSendTimer -= Time.unscaledDeltaTime;
                if (_stateSendTimer <= 0f)
                {
                    _stateSendTimer = StateSendInterval;
                    SendHostStateIfChanged(false);
                }

                // Global weather: the host broadcasts kind/time/snow cover twice a second and immediately on a change
                // (manual T by host or a client request, or the host's automatic weather switch).
                WeatherView weather = _session.Weather;
                if (weather != null)
                {
                    _weatherSendTimer -= Time.unscaledDeltaTime;
                    int weatherKind = (int)weather.Weather;
                    if (_weatherSendTimer <= 0f || weatherKind != _lastWeatherSentKind)
                    {
                        SendWeatherToPeers();
                    }
                }
            }
            else if (IsConnectedClient)
            {
                _playerSendTimer -= Time.unscaledDeltaTime;
                if (_playerSendTimer <= 0f)
                {
                    _playerSendTimer = PlayerSendInterval;
                    SendToHost(BuildPlayerLine(_localPlayerId));
                }
            }

            UpdateAvatars(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            Disconnect();
        }

        private void OnApplicationQuit()
        {
            Disconnect();
        }

        private void SetStatus(string status, bool notify = true)
        {
            _status = status;
            if (notify)
            {
                Changed?.Invoke();
            }
        }

        // ------------------------------------------------------------------ Host / join / disconnect

        /// <summary>Starts hosting a co-op game on the given TCP port. Returns false when the port is busy.</summary>
        public bool StartHost(int port = DefaultPort)
        {
            Disconnect();
            try
            {
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.Start();
            }
            catch (Exception exception)
            {
                _lastError = exception.Message;
                SetStatus("Не удалось открыть порт " + port + ": " + exception.Message);
                return false;
            }

            _isHost = true;
            _isClient = false;
            _joined = false;
            _localPlayerId = 0;
            _running = true;
            _lastError = string.Empty;
            _lastStatePayload = string.Empty;
            _lastWeatherSentKind = -1;
            _weatherSendTimer = 0f;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "GoldTonCoopAccept" };
            _acceptThread.Start();
            SetStatus($"Хост · порт {port} · игроков: {PlayerCount}");
            return true;
        }

        /// <summary>Connects to a host by IP (or hostname) on the given port. Connection happens in the background.</summary>
        public bool Join(string address, int port = DefaultPort)
        {
            Disconnect();
            string host = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            _isHost = false;
            _isClient = true;
            _joined = false;
            _localPlayerId = -1;
            _running = true;
            _lastError = string.Empty;
            SetStatus($"Подключение к {host}:{port}…");
            var thread = new Thread(() => ClientConnectLoop(host, port)) { IsBackground = true, Name = "GoldTonCoopConnect" };
            thread.Start();
            return true;
        }

        public void Disconnect()
        {
            _running = false;
            bool wasActive = _isHost || _isClient;
            try
            {
                _listener?.Stop();
            }
            catch (Exception)
            {
                // ignored
            }

            _listener = null;
            foreach (Peer peer in _peers.Values)
            {
                ClosePeer(peer);
            }

            _peers.Clear();
            try
            {
                _clientWriter?.Dispose();
                _clientSocket?.Close();
            }
            catch (Exception)
            {
                // ignored
            }

            _clientWriter = null;
            _clientSocket = null;
            ClearAvatars();
            _playerNames.Clear();
            _playerLooks.Clear();
            _isHost = false;
            _isClient = false;
            _joined = false;
            _localPlayerId = 0;
            _clientKnownPlayers = 1;
            _lastStatePayload = string.Empty;
            if (wasActive || _status != "Не подключено")
            {
                SetStatus("Не подключено");
            }
        }

        private static void ClosePeer(Peer peer)
        {
            if (peer == null)
            {
                return;
            }

            try
            {
                peer.Writer?.Dispose();
            }
            catch (Exception)
            {
                // ignored
            }

            try
            {
                peer.Client?.Close();
            }
            catch (Exception)
            {
                // ignored
            }
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    client.NoDelay = true;
                    int id = Interlocked.Increment(ref _nextPeerId) - 1;
                    var peer = new Peer { Id = id, Client = client };
                    peer.Writer = new StreamWriter(client.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
                    lock (_peers)
                    {
                        _peers[id] = peer;
                    }

                    peer.ReaderThread = new Thread(() => ReadLoop(id, client.GetStream())) { IsBackground = true, Name = "GoldTonCoopRead" + id };
                    peer.ReaderThread.Start();
                    _inbox.Enqueue((id, "_ACCEPTED_"));
                }
                catch (Exception)
                {
                    if (_running)
                    {
                        Thread.Sleep(50);
                    }
                }
            }
        }

        private void ClientConnectLoop(string host, int port)
        {
            try
            {
                var client = new TcpClient();
                IAsyncResult result = client.BeginConnect(host, port, null, null);
                if (!result.AsyncWaitHandle.WaitOne(4000))
                {
                    client.Close();
                    _inbox.Enqueue((-1, "_CONNECTFAILED_|Сервер не отвечает"));
                    return;
                }

                client.EndConnect(result);
                client.NoDelay = true;
                _clientSocket = client;
                _clientWriter = new StreamWriter(client.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
                _clientReadThread = new Thread(() => ReadLoop(-1, client.GetStream())) { IsBackground = true, Name = "GoldTonCoopClientRead" };
                _clientReadThread.Start();
                _inbox.Enqueue((-1, "_CLIENTCONNECTED_"));
            }
            catch (Exception exception)
            {
                _inbox.Enqueue((-1, "_CONNECTFAILED_|" + exception.Message));
            }
        }

        private void ReadLoop(int sender, NetworkStream stream)
        {
            try
            {
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string line;
                    while (_running && (line = reader.ReadLine()) != null)
                    {
                        if (line.Length > 0)
                        {
                            _inbox.Enqueue((sender, line));
                        }
                    }
                }
            }
            catch (Exception)
            {
                // connection dropped
            }
            finally
            {
                _inbox.Enqueue((sender, "_DISCONNECTED_"));
            }
        }

        private void DrainInbox()
        {
            while (_inbox.TryDequeue(out (int sender, string line) item))
            {
                try
                {
                    HandleLine(item.sender, item.line);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[Coop] Bad message: " + exception.Message);
                }
            }
        }

        private void HandleLine(int sender, string line)
        {
            string[] parts = line.Split('|');
            string type = parts[0];
            if (type == "_ACCEPTED_")
            {
                // A client connected to our listener: send the world snapshot, then the shared state, existing
                // torches/ladders and the global weather. Also tell it our nickname and the names of existing peers.
                if (_peers.TryGetValue(sender, out Peer acceptedPeer))
                {
                    SendLine(acceptedPeer, "PNAME|0|" + _nickname);
                    SendLine(acceptedPeer, "PLOOK|0|" + _look.ToWire());
                    foreach (Peer other in _peers.Values)
                    {
                        if (other.Id != sender && !string.IsNullOrEmpty(other.Nickname))
                        {
                            SendLine(acceptedPeer, "PNAME|" + other.Id.ToString(CultureInfo.InvariantCulture) + "|" + other.Nickname);
                        }

                        if (other.Id != sender)
                        {
                            SendLine(acceptedPeer, "PLOOK|" + other.Id.ToString(CultureInfo.InvariantCulture) + "|" + other.Look.ToWire());
                        }
                    }
                }

                SendWorldToPeer(sender);
                SendHostStateToPeer(sender, true);
                SendPlaceablesToPeer(sender);
                SendWeatherToPeer(sender);
                SetStatus($"Хост · игроков: {PlayerCount}");
                BroadcastFromHost(-1, "PLAYERS|" + PlayerCount.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (type == "_CLIENTCONNECTED_")
            {
                SetStatus("Подключено, ждём мир…");
                SendToHost("NICK|" + _nickname);
                return;
            }

            if (type == "_CONNECTFAILED_")
            {
                _lastError = parts.Length > 1 ? parts[1] : "Ошибка подключения";
                _isClient = false;
                _running = false;
                _joined = false;
                SetStatus("Не удалось подключиться: " + _lastError);
                return;
            }

            if (type == "_DISCONNECTED_")
            {
                if (sender >= 0)
                {
                    RemovePeer(sender);
                }
                else if (_isClient)
                {
                    bool wasJoined = _joined;
                    _joined = false;
                    _isClient = false;
                    _running = false;
                    ClearAvatars();
                    if (wasJoined || _status.StartsWith("Подключено") || _status.StartsWith("В игре"))
                    {
                        SetStatus("Соединение с хостом потеряно");
                    }
                }

                return;
            }

            switch (type)
            {
                case "WORLD":
                    if (_isClient && parts.Length >= 3)
                    {
                        if (int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int myId))
                        {
                            _localPlayerId = myId;
                        }

                        if (_session != null && _session.NetApplyWorld(parts[2]))
                        {
                            _clientKnownPlayers = Mathf.Max(2, _clientKnownPlayers);
                            _joined = true;
                            _tutorialApplied = false;
                            _playerNames[Mathf.Max(0, _localPlayerId)] = _nickname;
                            _session.NetFinishClientJoin();
                            SendToHost("NICK|" + _nickname);
                            SendToHost("LOOK|" + _look.ToWire());
                            SetStatus($"В игре · игроков: {PlayerCount} · вы №{_localPlayerId + 1}");
                        }
                        else
                        {
                            SetStatus("Не удалось загрузить мир хоста");
                        }
                    }

                    break;
                case "PLAYERS":
                    if (_isClient && parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int total))
                    {
                        _clientKnownPlayers = Mathf.Max(2, total);
                        if (IsConnectedClient)
                        {
                            SetStatus($"В игре · игроков: {PlayerCount} · вы №{_localPlayerId + 1}");
                        }
                    }

                    break;
                case "STATE":
                    if (_isClient && _joined)
                    {
                        _session?.NetApplyState(parts.Length > 1 ? parts[1] : string.Empty);
                    }

                    break;
                case "P":
                    HandlePlayerState(sender, parts);
                    break;
                case "PICKUP":
                    if (parts.Length >= 3
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pickupKind)
                        && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pickupIndex)
                        && _session != null)
                    {
                        if (_isHost && sender >= 0)
                        {
                            // Client collected a nugget/finding: the host credits shared money/XP and broadcasts PICKUP.
                            _session.NetHostHandlePickup(pickupKind, pickupIndex);
                        }
                        else if (_isClient && _joined)
                        {
                            _session.ApplyNetworkPickup(pickupKind, pickupIndex);
                        }
                    }

                    break;
                case "FIRSTUSE":
                    if (_isHost && _session != null && parts.Length >= 2
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int firstUseTool))
                    {
                        _session.NetHostHandleToolFirstUse(firstUseTool);
                        SendHostStateIfChanged(true);
                    }

                    break;
                case "DELTORCH":
                    if (_isHost && _session != null && sender >= 0 && TryParseVec3(parts, 1, out Vector3 delTorchPos))
                    {
                        _session.NetHostHandleTorchRemove(delTorchPos);
                    }

                    break;
                case "DELLADDER":
                    if (_isHost && _session != null && sender >= 0 && TryParseVec3(parts, 1, out Vector3 delLadderPos))
                    {
                        _session.NetHostHandleLadderRemove(delLadderPos);
                    }

                    break;
                case "TORCHGONE":
                    if (_isClient && _joined && _session != null && TryParseVec3(parts, 1, out Vector3 goneTorchPos))
                    {
                        _session.ApplyNetworkTorchRemoved(goneTorchPos);
                    }

                    break;
                case "LADDERGONE":
                    if (_isClient && _joined && _session != null && TryParseVec3(parts, 1, out Vector3 goneLadderPos))
                    {
                        _session.ApplyNetworkLadderRemoved(goneLadderPos);
                    }

                    break;
                case "DYNAMITEREQ":
                    if (_isHost && _session != null && sender >= 0 && TryParsePlaceable(parts, 1, out Vector3 dynamiteReqPos, out Vector3 dynamiteReqNormal))
                    {
                        // Relay the placed charge (position + surface normal) to all OTHER clients (sender has its own visual).
                        BroadcastFromHost(sender, "DYNAMITE|" + FormatPlaceable(dynamiteReqPos, dynamiteReqNormal));
                    }

                    break;
                case "DYNAMITE":
                    if (_isClient && _joined && _session != null && TryParsePlaceable(parts, 1, out Vector3 dynamitePos, out Vector3 dynamiteNormal))
                    {
                        _session.SpawnRemoteDynamiteCharge(dynamitePos, dynamiteNormal);
                    }

                    break;
                case "NICK":
                    if (_isHost && _session != null && sender >= 0 && parts.Length >= 2)
                    {
                        string nick = SanitizeNickname(parts[1]);
                        if (_peers.TryGetValue(sender, out Peer nickPeer))
                        {
                            bool isNew = string.IsNullOrEmpty(nickPeer.Nickname);
                            nickPeer.Nickname = nick;
                            _playerNames[sender] = nick;
                            if (_avatars.TryGetValue(sender, out RemoteAvatar nickAvatar))
                            {
                                nickAvatar.Nickname = nick;
                            }

                            BroadcastFromHost(-1, "PNAME|" + sender.ToString(CultureInfo.InvariantCulture) + "|" + nick);
                            if (isNew)
                            {
                                BroadcastFeed(nick + " подключился");
                            }

                            Changed?.Invoke();
                        }
                    }

                    break;
                case "PNAME":
                    if (_isClient && parts.Length >= 3
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pnameId))
                    {
                        string pname = SanitizeNickname(parts[2]);
                        _playerNames[Mathf.Max(0, pnameId)] = pname;
                        if (_avatars.TryGetValue(pnameId, out RemoteAvatar pnameAvatar))
                        {
                            pnameAvatar.Nickname = pname;
                        }

                        Changed?.Invoke();
                    }

                    break;
                case "LOOK":
                    if (_isHost && sender >= 0 && CharacterLook.TryParseFields(parts, 1, out CharacterLook peerLook))
                    {
                        if (_peers.TryGetValue(sender, out Peer lookPeer))
                        {
                            lookPeer.Look = peerLook;
                        }

                        _playerLooks[sender] = peerLook;
                        if (_avatars.TryGetValue(sender, out RemoteAvatar lookAvatar))
                        {
                            ApplyLook(lookAvatar, peerLook);
                        }

                        BroadcastFromHost(-1, "PLOOK|" + sender.ToString(CultureInfo.InvariantCulture) + "|" + peerLook.ToWire());
                        Changed?.Invoke();
                    }

                    break;
                case "PLOOK":
                    if (_isClient && parts.Length >= 3
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int lookId)
                        && CharacterLook.TryParseFields(parts, 2, out CharacterLook remoteLook))
                    {
                        int cleanLookId = Mathf.Max(0, lookId);
                        _playerLooks[cleanLookId] = remoteLook;
                        if (_avatars.TryGetValue(cleanLookId, out RemoteAvatar remoteLookAvatar))
                        {
                            ApplyLook(remoteLookAvatar, remoteLook);
                        }

                        Changed?.Invoke();
                    }

                    break;
                case "CHAT":
                    if (_isHost && _session != null && sender >= 0 && parts.Length >= 2)
                    {
                        string chatText = SanitizeChat(string.Join(" ", parts, 1, parts.Length - 1));
                        if (chatText.Length == 0)
                        {
                            break;
                        }

                        string chatName = _peers.TryGetValue(sender, out Peer chatPeer) && !string.IsNullOrEmpty(chatPeer.Nickname)
                            ? chatPeer.Nickname
                            : "Игрок " + sender;
                        BroadcastFromHost(-1, "CHAT|" + sender.ToString(CultureInfo.InvariantCulture) + "|" + chatName + "|" + chatText);
                        _session.NotifyChatMessage(chatName, chatText);
                    }
                    else if (_isClient && _joined && _session != null && parts.Length >= 4)
                    {
                        string chatName = SanitizeNickname(parts[2]);
                        string chatText = SanitizeChat(string.Join(" ", parts, 3, parts.Length - 3));
                        if (chatText.Length > 0)
                        {
                            _session.NotifyChatMessage(chatName, chatText);
                        }
                    }

                    break;
                case "FEED":
                    if (_isClient && _joined && _session != null && parts.Length >= 2)
                    {
                        _session.NotifyCoopFeed(string.Join("|", parts, 1, parts.Length - 1));
                    }

                    break;
                case "BUYDYNAMITE":
                    if (_isHost && _session != null && sender >= 0)
                    {
                        _session.NetHostHandleBuyDynamite();
                        SendHostStateIfChanged(true);
                    }

                    break;
                case "USEDYNAMITE":
                    if (_isHost && _session != null && sender >= 0)
                    {
                        _session.NetHostHandleDynamiteUsed();
                        SendHostStateIfChanged(true);
                    }

                    break;
                case "GODVISIT":
                    if (_isClient && _joined && _session != null)
                    {
                        _session.ApplyNetworkGodVisit();
                    }

                    break;
                case "MOUNTAINRESTORE":
                    if (_isClient && _joined && _session != null && parts.Length >= 3
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int restoreSeed))
                    {
                        _session.ApplyNetworkMountainRestore(restoreSeed, parts[2] == "1");
                    }

                    break;
                case "CONTINUERESTORE":
                    if (_isHost && _session != null && sender >= 0)
                    {
                        _session.NetHostHandleContinueAfterFinale();
                    }

                    break;
                case "TORCHREQ":
                    if (_isHost && _session != null && sender >= 0 && TryParsePlaceable(parts, 1, out Vector3 torchReqPos, out Vector3 torchReqNormal))
                    {
                        // Host validates against the sender's own quota (10 torches) & broadcasts TORCH|ownerId to everyone.
                        _session.NetHostHandleTorchRequest(sender, torchReqPos, torchReqNormal);
                    }

                    break;
                case "LADDERREQ":
                    if (_isHost && _session != null && sender >= 0 && TryParsePlaceable(parts, 1, out Vector3 ladderReqPos, out Vector3 ladderReqNormal))
                    {
                        // Host validates against the sender's own quota (5 ladders) & broadcasts LADDER|ownerId to everyone.
                        _session.NetHostHandleLadderRequest(sender, ladderReqPos, ladderReqNormal);
                    }

                    break;
                case "TORCH":
                    if (_isClient && _joined && _session != null)
                    {
                        int torchOwner = parts.Length > 1 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedTorchOwner)
                            ? Mathf.Max(0, parsedTorchOwner)
                            : 0;
                        if (TryParsePlaceable(parts, 2, out Vector3 torchPos, out Vector3 torchNormal))
                        {
                            _session.ApplyNetworkTorch(torchPos, torchNormal, torchOwner);
                        }
                    }

                    break;
                case "LADDER":
                    if (_isClient && _joined && _session != null)
                    {
                        int ladderOwner = parts.Length > 1 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedLadderOwner)
                            ? Mathf.Max(0, parsedLadderOwner)
                            : 0;
                        if (TryParsePlaceable(parts, 2, out Vector3 ladderPos, out Vector3 ladderNormal))
                        {
                            _session.ApplyNetworkLadder(ladderPos, ladderNormal, ladderOwner);
                        }
                    }

                    break;
                case "CRUSHFXREQ":
                    if (_isHost && _session != null && sender >= 0 && parts.Length >= 2
                        && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float crushReqSeconds))
                    {
                        // A client started crushing its backpack: play the crusher here and relay to the other clients.
                        float seconds = Mathf.Clamp(crushReqSeconds, 0.2f, 180f);
                        _session.ApplyNetworkCrushFx(seconds);
                        BroadcastFromHost(sender, "CRUSHFX|" + seconds.ToString("0.00", CultureInfo.InvariantCulture));
                    }

                    break;
                case "CRUSHFX":
                    if (_isClient && _joined && _session != null && parts.Length >= 2
                        && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float crushFxSeconds))
                    {
                        _session.ApplyNetworkCrushFx(crushFxSeconds);
                    }

                    break;
                case "TRUCK":
                    if (_isClient && _joined && _session != null)
                    {
                        _session.ApplyNetworkTruckDispatch();
                    }

                    break;
                case "WEATHER":
                    if (_isClient && _joined && _session != null && parts.Length >= 4
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int weatherKind)
                        && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int weatherTimeTicks)
                        && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int weatherSnowTicks))
                    {
                        _session.Weather?.ApplyNetworkWeather(
                            (WeatherKind)Mathf.Clamp(weatherKind, 0, 5),
                            weatherTimeTicks / 1000f,
                            weatherSnowTicks / 1000f);
                    }

                    break;
                case "WEATHERCYCLE":
                    if (_isHost && _session != null && sender >= 0)
                    {
                        _session.NetHostHandleWeatherCycle();
                    }

                    break;
                case "DIGREQ":
                    if (_isHost && _session != null && parts.Length >= 9 && TryParseDig(parts, 1, out DigRequest req))
                    {
                        // Host is authoritative: apply the client's strike to its own grid; GameSession.Strike then
                        // broadcasts the applied DIG event to every client through OnLocalStrikeApplied.
                        _session.Strike(req.Center, req.Radius, req.Power, (ToolId)req.Tool, req.Heavy, req.Explosion, sender);
                    }

                    break;
                case "DIG":
                    if (_isClient && _joined && _session != null && parts.Length >= 10 && TryParseDig(parts, 2, out DigRequest applied))
                    {
                        int ownerId = int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedOwner) ? parsedOwner : 0;
                        _session.ApplyNetworkDig(applied.Center, applied.Radius, applied.Power, (ToolId)applied.Tool, applied.Heavy, applied.Explosion, ownerId);
                    }

                    break;
                case "CRUSH":
                    if (_isHost && _session != null && parts.Length >= 3
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int crushedPieces)
                        && long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long crushedGoldDg))
                    {
                        _session.NetHostHandleCrush(crushedPieces, crushedGoldDg);
                        SendHostStateIfChanged(true);
                    }

                    break;
                case "BUY":
                    if (_isHost && _session != null && parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int buyIndex))
                    {
                        _session.NetHostHandleBuy(buyIndex);
                        SendHostStateIfChanged(true);
                    }

                    break;
                case "INVEST":
                    if (_isHost && _session != null && parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int skillIndex))
                    {
                        _session.NetHostHandleInvest(skillIndex);
                        SendHostStateIfChanged(true);
                    }

                    break;
                case "RESET":
                    if (_isHost && _session != null)
                    {
                        _session.NetHostHandleResetSkills();
                        SendHostStateIfChanged(true);
                    }

                    break;
            }
        }

        private bool _tutorialApplied;
        private void ApplyClientJoinTweaks()
        {
            if (_tutorialApplied)
            {
                return;
            }

            _tutorialApplied = true;
        }

        private struct DigRequest
        {
            public Vector3 Center;
            public float Radius;
            public float Power;
            public int Tool;
            public bool Heavy;
            public bool Explosion;
        }

        private static bool TryParseDig(string[] parts, int offset, out DigRequest request)
        {
            request = default;
            var culture = CultureInfo.InvariantCulture;
            if (parts.Length < offset + 8)
            {
                return false;
            }

            if (!float.TryParse(parts[offset], NumberStyles.Float, culture, out float x)
                || !float.TryParse(parts[offset + 1], NumberStyles.Float, culture, out float y)
                || !float.TryParse(parts[offset + 2], NumberStyles.Float, culture, out float z)
                || !float.TryParse(parts[offset + 3], NumberStyles.Float, culture, out float radius)
                || !float.TryParse(parts[offset + 4], NumberStyles.Float, culture, out float power)
                || !int.TryParse(parts[offset + 5], NumberStyles.Integer, culture, out int tool))
            {
                return false;
            }

            request.Center = new Vector3(x, y, z);
            request.Radius = Mathf.Clamp(radius, 0.1f, 6f);
            request.Power = Mathf.Clamp(power, 0.1f, 80f);
            request.Tool = Mathf.Clamp(tool, 0, ToolCatalog.ToolCount - 1);
            request.Heavy = parts[offset + 6] == "1";
            request.Explosion = parts[offset + 7] == "1";
            return true;
        }

        private static bool TryParsePlaceable(string[] parts, int offset, out Vector3 position, out Vector3 normal)
        {
            position = Vector3.zero;
            normal = Vector3.up;
            var culture = CultureInfo.InvariantCulture;
            if (parts.Length < offset + 6)
            {
                return false;
            }

            if (!float.TryParse(parts[offset], NumberStyles.Float, culture, out float px)
                || !float.TryParse(parts[offset + 1], NumberStyles.Float, culture, out float py)
                || !float.TryParse(parts[offset + 2], NumberStyles.Float, culture, out float pz)
                || !float.TryParse(parts[offset + 3], NumberStyles.Float, culture, out float nx)
                || !float.TryParse(parts[offset + 4], NumberStyles.Float, culture, out float ny)
                || !float.TryParse(parts[offset + 5], NumberStyles.Float, culture, out float nz))
            {
                return false;
            }

            position = new Vector3(px, py, pz);
            Vector3 n = new Vector3(nx, ny, nz);
            normal = n.sqrMagnitude < 0.0001f ? Vector3.up : n.normalized;
            return true;
        }

        private static string FormatPlaceable(Vector3 position, Vector3 normal)
        {
            var culture = CultureInfo.InvariantCulture;
            return FormatVec3(position) + "|" + normal.x.ToString("0.000", culture) + "|" + normal.y.ToString("0.000", culture) + "|" + normal.z.ToString("0.000", culture);
        }

        private static string FormatVec3(Vector3 position)
        {
            var culture = CultureInfo.InvariantCulture;
            return position.x.ToString("0.000", culture) + "|" + position.y.ToString("0.000", culture) + "|" + position.z.ToString("0.000", culture);
        }

        private static bool TryParseVec3(string[] parts, int offset, out Vector3 position)
        {
            position = Vector3.zero;
            var culture = CultureInfo.InvariantCulture;
            if (parts.Length < offset + 3
                || !float.TryParse(parts[offset], NumberStyles.Float, culture, out float x)
                || !float.TryParse(parts[offset + 1], NumberStyles.Float, culture, out float y)
                || !float.TryParse(parts[offset + 2], NumberStyles.Float, culture, out float z))
            {
                return false;
            }

            position = new Vector3(x, y, z);
            return true;
        }

        // ------------------------------------------------------------------ Sending

        private void SendLine(Peer peer, string line)
        {
            if (peer == null)
            {
                return;
            }

            try
            {
                lock (peer.WriteLock)
                {
                    peer.Writer?.WriteLine(line);
                }
            }
            catch (Exception)
            {
                // dropped connection; the reader loop will report it
            }
        }

        private void BroadcastFromHost(int exceptClientId, string line)
        {
            foreach (Peer peer in _peers.Values)
            {
                if (peer.Id != exceptClientId)
                {
                    SendLine(peer, line);
                }
            }
        }

        private void SendToHost(string line)
        {
            if (!IsConnectedClient || _clientWriter == null)
            {
                return;
            }

            try
            {
                _clientWriter.WriteLine(line);
            }
            catch (Exception exception)
            {
                _lastError = exception.Message;
            }
        }

        private void SendWorldToPeer(int peerId)
        {
            if (!_peers.TryGetValue(peerId, out Peer peer) || _session?.MtGrid == null)
            {
                return;
            }

            string snapshot = Convert.ToBase64String(_session.MtGrid.EncodeMaterials());
            SendLine(peer, "WORLD|" + peerId.ToString(CultureInfo.InvariantCulture) + "|" + snapshot);
        }

        private void SendHostStateToPeer(int peerId, bool force)
        {
            if (!_peers.TryGetValue(peerId, out Peer peer) || _session == null)
            {
                return;
            }

            string payload = _session.ExportCoopState();
            if (!force && payload == _lastStatePayload)
            {
                return;
            }

            SendLine(peer, "STATE|" + payload);
        }

        private void SendHostStateIfChanged(bool force)
        {
            if (!_isHost || _peers.Count == 0 || _session == null)
            {
                return;
            }

            string payload = _session.ExportCoopState();
            if (!force && payload == _lastStatePayload)
            {
                return;
            }

            _lastStatePayload = payload;
            BroadcastFromHost(-1, "STATE|" + payload);
        }

        /// <summary>Host: sends all existing torches/ladders to a newly joined client so the shared world looks the same for everyone.</summary>
        private void SendPlaceablesToPeer(int peerId)
        {
            if (!_peers.TryGetValue(peerId, out Peer peer) || _session == null)
            {
                return;
            }

            var torches = _session.Torches;
            for (int i = 0; i < torches.Count; i++)
            {
                TorchLight torch = torches[i];
                if (torch != null)
                {
                    SendLine(peer, "TORCH|" + _session.GetTorchOwner(i).ToString(CultureInfo.InvariantCulture) + "|" + FormatPlaceable(torch.transform.position, torch.transform.up));
                }
            }

            var ladders = _session.Ladders;
            for (int i = 0; i < ladders.Count; i++)
            {
                LadderView ladder = ladders[i];
                if (ladder != null)
                {
                    SendLine(peer, "LADDER|" + _session.GetLadderOwner(i).ToString(CultureInfo.InvariantCulture) + "|" + FormatPlaceable(ladder.BasePosition, ladder.OutwardNormal));
                }
            }
        }

        private string BuildWeatherLine()
        {
            WeatherView weather = _session != null ? _session.Weather : null;
            if (weather == null)
            {
                return string.Empty;
            }

            var culture = CultureInfo.InvariantCulture;
            return "WEATHER|" + ((int)weather.Weather).ToString(culture)
                + "|" + Mathf.RoundToInt(weather.TimeHours * 1000f).ToString(culture)
                + "|" + Mathf.RoundToInt(weather.SnowCover * 1000f).ToString(culture);
        }

        private void SendWeatherToPeers()
        {
            WeatherView weather = _session != null ? _session.Weather : null;
            if (!_isHost || weather == null)
            {
                return;
            }

            _weatherSendTimer = WeatherSendInterval;
            _lastWeatherSentKind = (int)weather.Weather;
            if (_peers.Count > 0)
            {
                BroadcastFromHost(-1, BuildWeatherLine());
            }
        }

        private void SendWeatherToPeer(int peerId)
        {
            WeatherView weather = _session != null ? _session.Weather : null;
            if (weather == null || !_peers.TryGetValue(peerId, out Peer peer))
            {
                return;
            }

            SendLine(peer, BuildWeatherLine());
            _weatherSendTimer = WeatherSendInterval;
            _lastWeatherSentKind = (int)weather.Weather;
        }

        /// <summary>Host: broadcasts the current weather/time/snow cover immediately (after T or a client request).</summary>
        public void NotifyHostWeatherChanged()
        {
            if (_isHost)
            {
                SendWeatherToPeers();
            }
        }

        /// <summary>Client: asks the host to place a torch at the given point (host validates and broadcasts it to everyone).</summary>
        public void SendTorchRequest(Vector3 position, Vector3 normal)
        {
            SendToHost("TORCHREQ|" + FormatPlaceable(position, normal));
        }

        /// <summary>Client: asks the host to place a ladder (host validates and broadcasts it to everyone).</summary>
        public void SendLadderRequest(Vector3 basePosition, Vector3 outwardNormal)
        {
            SendToHost("LADDERREQ|" + FormatPlaceable(basePosition, outwardNormal));
        }

        /// <summary>Host: broadcasts a torch (its own or a client's, with its owner id) to every client.</summary>
        public void OnLocalTorchPlaced(Vector3 position, Vector3 normal, int ownerId = 0)
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "TORCH|" + Mathf.Max(0, ownerId).ToString(CultureInfo.InvariantCulture) + "|" + FormatPlaceable(position, normal));
            }
        }

        /// <summary>Host: broadcasts a ladder (its own or a client's, with its owner id) to every client.</summary>
        public void OnLocalLadderPlaced(Vector3 basePosition, Vector3 outwardNormal, int ownerId = 0)
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "LADDER|" + Mathf.Max(0, ownerId).ToString(CultureInfo.InvariantCulture) + "|" + FormatPlaceable(basePosition, outwardNormal));
            }
        }

        /// <summary>Client: tells the host the crusher started so every player sees the same crusher animation.</summary>
        public void SendCrushVisualRequest(float seconds)
        {
            SendToHost("CRUSHFXREQ|" + Mathf.Clamp(seconds, 0.2f, 180f).ToString("0.00", CultureInfo.InvariantCulture));
        }

        /// <summary>Host: broadcasts its own crusher start to every client.</summary>
        public void OnLocalCrushStarted(float seconds)
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "CRUSHFX|" + Mathf.Clamp(seconds, 0.2f, 180f).ToString("0.00", CultureInfo.InvariantCulture));
            }
        }

        /// <summary>Host: broadcasts the yard truck departure (one global truck for everyone).</summary>
        public void OnLocalTruckDispatched()
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "TRUCK");
            }
        }

        /// <summary>Host: broadcasts a dynamite charge it just placed (position + surface normal) so all clients see it.</summary>
        public void OnLocalDynamitePlaced(Vector3 position, Vector3 normal)
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "DYNAMITE|" + FormatPlaceable(position, normal));
            }
        }

        /// <summary>Client: tells the host it placed dynamite so other clients see the charge too.</summary>
        public void SendDynamitePlaced(Vector3 position, Vector3 normal)
        {
            SendToHost("DYNAMITEREQ|" + FormatPlaceable(position, normal));
        }

        /// <summary>Client: asks the host to buy one consumable dynamite charge with shared coins.</summary>
        public void SendBuyDynamiteRequest()
        {
            SendToHost("BUYDYNAMITE");
        }

        /// <summary>Client: tells the host one shared dynamite charge was just used.</summary>
        public void SendDynamiteUseRequest()
        {
            SendToHost("USEDYNAMITE");
        }

        /// <summary>Client: asks the host to restore the mountain after the epilogue («Играть ещё»).</summary>
        public void SendContinueRestoreRequest()
        {
            SendToHost("CONTINUERESTORE");
        }

        /// <summary>Host: tells every client God's mid-game visit screen should open there too.</summary>
        public void OnLocalGodVisit()
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "GODVISIT");
            }
        }

        /// <summary>Host: broadcasts a fresh mountain restore (God visit or «Играть ещё») to every client.</summary>
        public void OnLocalMountainRestored(int seed, bool epilogue)
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "MOUNTAINRESTORE|" + seed.ToString(CultureInfo.InvariantCulture) + "|" + (epilogue ? "1" : "0"));
            }
        }

        /// <summary>Chat: host broadcasts its own line and shows it locally; client sends its line to the host, which relays it to everyone.</summary>
        public void SendChatMessage(string text)
        {
            string clean = SanitizeChat(text);
            if (clean.Length == 0)
            {
                return;
            }

            if (_isHost)
            {
                BroadcastFromHost(-1, "CHAT|0|" + _nickname + "|" + clean);
                _session?.NotifyChatMessage(_nickname, clean);
            }
            else if (IsConnectedClient)
            {
                SendToHost("CHAT|" + clean);
            }
        }

        /// <summary>Host: broadcasts a connect/disconnect feed line to all clients and adds it locally.</summary>
        public void BroadcastFeed(string text)
        {
            if (!_isHost || string.IsNullOrEmpty(text))
            {
                return;
            }

            BroadcastFromHost(-1, "FEED|" + text);
            _session?.NotifyCoopFeed(text);
        }

        /// <summary>Client: asks the host to remove the torch at this position (shared world).</summary>
        public void SendTorchRemoveRequest(Vector3 position)
        {
            SendToHost("DELTORCH|" + FormatVec3(position));
        }

        /// <summary>Client: asks the host to remove the ladder at this base position (shared world).</summary>
        public void SendLadderRemoveRequest(Vector3 position)
        {
            SendToHost("DELLADDER|" + FormatVec3(position));
        }

        /// <summary>Host: broadcasts a removed torch so every client removes the same object.</summary>
        public void OnLocalTorchRemoved(Vector3 position)
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "TORCHGONE|" + FormatVec3(position));
            }
        }

        /// <summary>Host: broadcasts a removed ladder so every client removes the same object.</summary>
        public void OnLocalLadderRemoved(Vector3 position)
        {
            if (_isHost && _peers.Count > 0)
            {
                BroadcastFromHost(-1, "LADDERGONE|" + FormatVec3(position));
            }
        }

        /// <summary>Client: asks the host to cycle the global weather for everyone.</summary>
        public void SendWeatherCycleRequest()
        {
            SendToHost("WEATHERCYCLE");
        }

        private string BuildPlayerLine(int id)
        {
            var culture = CultureInfo.InvariantCulture;
            Vector3 position = _session.Walker != null ? _session.Walker.transform.position : Vector3.zero;
            float yaw = _session.Walker != null ? _session.Walker.transform.eulerAngles.y : 0f;
            float pitch = _session.Walker != null ? _session.Walker.PitchDegrees : 0f;
            int tool = (int)_session.SelectedTool;
            float swing = _session.PlayerTools != null ? _session.PlayerTools.SwingPose : 0f;
            return "P|" + id.ToString(culture) + "|" + position.x.ToString("0.000", culture) + "|" + position.y.ToString("0.000", culture) + "|" + position.z.ToString("0.000", culture)
                + "|" + yaw.ToString("0.0", culture) + "|" + pitch.ToString("0.0", culture) + "|" + tool.ToString(culture) + "|" + swing.ToString("0.00", culture);
        }

        /// <summary>Called by GameSession after the host applied any strike (its own or a client request).</summary>
        public void OnLocalStrikeApplied(Vector3 center, float radius, float power, ToolId tool, bool heavy, bool explosion, int ownerId = 0)
        {
            if (!_isHost || _peers.Count == 0)
            {
                return;
            }

            var culture = CultureInfo.InvariantCulture;
            string line = "DIG|" + Mathf.Max(0, ownerId).ToString(culture) + "|" + center.x.ToString("0.000", culture) + "|" + center.y.ToString("0.000", culture) + "|" + center.z.ToString("0.000", culture)
                + "|" + radius.ToString("0.000", culture) + "|" + power.ToString("0.000", culture) + "|" + ((int)tool).ToString(culture)
                + "|" + (heavy ? "1" : "0") + "|" + (explosion ? "1" : "0");
            BroadcastFromHost(-1, line);
        }

        /// <summary>Called by GameSession.Strike on a connected client instead of mutating the world locally.</summary>
        public void SendDigRequest(Vector3 center, float radius, float power, ToolId tool, bool heavy, bool explosion)
        {
            if (!IsConnectedClient)
            {
                return;
            }

            var culture = CultureInfo.InvariantCulture;
            string line = "DIGREQ|" + center.x.ToString("0.000", culture) + "|" + center.y.ToString("0.000", culture) + "|" + center.z.ToString("0.000", culture)
                + "|" + radius.ToString("0.000", culture) + "|" + power.ToString("0.000", culture) + "|" + ((int)tool).ToString(culture)
                + "|" + (heavy ? "1" : "0") + "|" + (explosion ? "1" : "0");
            SendToHost(line);
        }

        public void SendBuyRequest(int upgradeIndex)
        {
            SendToHost("BUY|" + upgradeIndex.ToString(CultureInfo.InvariantCulture));
        }

        public void SendInvestRequest(int skillIndex)
        {
            SendToHost("INVEST|" + skillIndex.ToString(CultureInfo.InvariantCulture));
        }

        public void SendResetSkillsRequest()
        {
            SendToHost("RESET");
        }

        /// <summary>Client: asks the host to credit a nugget (kind 0) / finding (kind 1) collected by this client.</summary>
        public void SendPickupRequest(int kind, int index)
        {
            SendToHost("PICKUP|" + kind.ToString(CultureInfo.InvariantCulture) + "|" + index.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Host: broadcasts a collected nugget/finding so every client hides the same object.</summary>
        public void OnLocalPickupApplied(int kind, int index)
        {
            if (!_isHost || _peers.Count == 0)
            {
                return;
            }

            BroadcastFromHost(-1, "PICKUP|" + kind.ToString(CultureInfo.InvariantCulture) + "|" + index.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Client: tells the host that this client used a tool for the first time (shared +30 XP).</summary>
        public void SendToolFirstUse(int toolIndex)
        {
            SendToHost("FIRSTUSE|" + toolIndex.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Client: tells the host how much gold was just crushed from this client's own backpack.</summary>
        public void SendCrushContribution(int pieces, long goldDg)
        {
            if (goldDg <= 0L)
            {
                return;
            }

            SendToHost("CRUSH|" + Mathf.Max(0, pieces).ToString(CultureInfo.InvariantCulture) + "|" + goldDg.ToString(CultureInfo.InvariantCulture));
        }

        public void NotifyLocalStateChanged()
        {
            if (_isHost)
            {
                SendHostStateIfChanged(true);
            }
        }

        private void RemovePeer(int peerId)
        {
            string leaveName = "Игрок " + peerId;
            if (_peers.TryGetValue(peerId, out Peer peer))
            {
                if (!string.IsNullOrEmpty(peer.Nickname))
                {
                    leaveName = peer.Nickname;
                }

                ClosePeer(peer);
                _peers.Remove(peerId);
            }

            _playerNames.Remove(peerId);
            _playerLooks.Remove(peerId);
            DestroyAvatar(peerId);
            if (_isHost)
            {
                SetStatus($"Хост · игроков: {PlayerCount}");
                BroadcastFromHost(-1, "PLAYERS|" + PlayerCount.ToString(CultureInfo.InvariantCulture));
                BroadcastFeed(leaveName + " отключился");
            }
        }

        // ------------------------------------------------------------------ Remote player avatars

        private void HandlePlayerState(int sender, string[] parts)
        {
            if (parts.Length < 9)
            {
                return;
            }

            var culture = CultureInfo.InvariantCulture;
            if (!int.TryParse(parts[1], NumberStyles.Integer, culture, out int id))
            {
                return;
            }

            if (!float.TryParse(parts[2], NumberStyles.Float, culture, out float x)
                || !float.TryParse(parts[3], NumberStyles.Float, culture, out float y)
                || !float.TryParse(parts[4], NumberStyles.Float, culture, out float z)
                || !float.TryParse(parts[5], NumberStyles.Float, culture, out float yaw)
                || !float.TryParse(parts[6], NumberStyles.Float, culture, out float pitch)
                || !int.TryParse(parts[7], NumberStyles.Integer, culture, out int tool)
                || !float.TryParse(parts[8], NumberStyles.Float, culture, out float swing))
            {
                return;
            }

            if (_isHost && sender >= 0)
            {
                // Relay a client's state to the other clients (not back to the sender).
                BroadcastFromHost(sender, string.Join("|", parts));
            }

            if (id == _localPlayerId)
            {
                return;
            }

            RemoteAvatar avatar = GetOrCreateAvatar(id);
            if (_playerNames.TryGetValue(id, out string knownName))
            {
                avatar.Nickname = knownName;
            }

            avatar.TargetPosition = new Vector3(x, y, z);
            avatar.TargetYaw = yaw;
            avatar.TargetPitch = pitch;
            avatar.TargetSwing = swing;
            avatar.Tool = tool;
            if (avatar.Root.transform.position == Vector3.zero)
            {
                avatar.Root.transform.position = avatar.TargetPosition;
            }
        }

        private RemoteAvatar GetOrCreateAvatar(int id)
        {
            if (_avatars.TryGetValue(id, out RemoteAvatar existing))
            {
                return existing;
            }

            RemoteAvatar avatar = BuildAvatar(id);
            if (_playerNames.TryGetValue(id, out string knownName))
            {
                avatar.Nickname = knownName;
            }

            if (_playerLooks.TryGetValue(id, out CharacterLook knownLook))
            {
                ApplyLook(avatar, knownLook);
            }

            _avatars[id] = avatar;
            return avatar;
        }

        private void DestroyAvatar(int id)
        {
            if (_avatars.TryGetValue(id, out RemoteAvatar avatar))
            {
                if (avatar.Root != null)
                {
                    Destroy(avatar.Root);
                }

                _avatars.Remove(id);
            }
        }

        private void ClearAvatars()
        {
            foreach (RemoteAvatar avatar in _avatars.Values)
            {
                if (avatar.Root != null)
                {
                    Destroy(avatar.Root);
                }
            }

            _avatars.Clear();
        }

        private void UpdateAvatars(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            float lerp = 1f - Mathf.Exp(-14f * dt);
            foreach (RemoteAvatar avatar in _avatars.Values)
            {
                if (avatar.Root == null)
                {
                    continue;
                }

                Transform root = avatar.Root.transform;
                Vector3 before = root.position;
                root.position = Vector3.Lerp(root.position, avatar.TargetPosition, lerp);
                root.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(root.eulerAngles.y, avatar.TargetYaw, lerp), 0f);

                Vector3 delta = root.position - before;
                delta.y = 0f;
                float speed = delta.magnitude / dt;
                float stride = Mathf.Clamp01(speed / 4f);
                float phase = Time.time * 9f;
                float leg = Mathf.Sin(phase) * 28f * stride;
                avatar.LeftLeg.localRotation = Quaternion.Euler(leg, 0f, 0f);
                avatar.RightLeg.localRotation = Quaternion.Euler(-leg, 0f, 0f);

                avatar.CurrentSwing = Mathf.MoveTowards(avatar.CurrentSwing, Mathf.Clamp01(avatar.TargetSwing), dt * 9f);
                int shownTool = avatar.ToolModels != null ? Mathf.Clamp(avatar.Tool, 0, avatar.ToolModels.Length - 1) : 0;
                if (avatar.ToolModels != null)
                {
                    for (int t = 0; t < avatar.ToolModels.Length; t++)
                    {
                        Transform model = avatar.ToolModels[t];
                        if (model != null)
                        {
                            bool active = t == shownTool;
                            if (model.gameObject.activeSelf != active)
                            {
                                model.gameObject.SetActive(active);
                            }
                        }
                    }
                }

                ToolId tool = (ToolId)shownTool;
                if (tool == ToolId.Hands)
                {
                    avatar.LeftArm.localRotation = Quaternion.Euler(-leg * 0.5f, 0f, 0f);
                    avatar.RightArm.localRotation = Quaternion.Euler(leg * 0.5f, 0f, 0f);
                    continue;
                }

                // Tools are posed independently of the rig; both arms are aimed at the tool's grip points so one-handed
                // tools (pick, dynamite, cutter) are held with the right hand, and two-handed tools (jackhammer, drill)
                // are genuinely gripped by both hands. The pickaxe is held diagonally ready and arcs forward on a swing.
                EvaluateToolPose(tool, avatar.CurrentSwing, Time.time, out Vector3 toolPos, out Quaternion toolRot);
                if (avatar.ToolRoot != null)
                {
                    avatar.ToolRoot.localPosition = toolPos;
                    avatar.ToolRoot.localRotation = toolRot;
                }

                Vector3 rightGrip = GetToolGripLocal(tool, false);
                AimArmAt(avatar.RightArm, toolPos + (toolRot * rightGrip));
                if (IsTwoHandedTool(tool))
                {
                    Vector3 leftGrip = GetToolGripLocal(tool, true);
                    AimArmAt(avatar.LeftArm, toolPos + (toolRot * leftGrip));
                }
                else
                {
                    avatar.LeftArm.localRotation = Quaternion.Euler(-leg * 0.5f, 0f, 0f);
                }
            }
        }

        private static Material MakeAvatarMaterial(Color color, bool emissive = false)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            var material = new Material(shader) { name = emissive ? "RemoteMinerGlowMat" : "RemoteMinerMat" };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (emissive && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 1.4f);
            }

            material.color = color;
            return material;
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            material.color = color;
        }

        /// <summary>Empty transform with unit scale: pivot children keep their real size (v2.24 fixed limbs/tools).</summary>
        private static Transform AddPivot(Transform parent, string name, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static Transform AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material, Quaternion? localRotation = null)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                // DestroyImmediate (not deferred Destroy): the remote-miner part must never exist with a collider for
                // even a single frame, otherwise it could block a digging raycast on the frame it spawns.
                DestroyImmediate(collider);
            }

            part.layer = LayerMask.NameToLayer("Ignore Raycast");
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = localRotation ?? Quaternion.identity;
            part.transform.localScale = localScale;
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            return part.transform;
        }

        /// <summary>
        /// Full-body low-poly remote miner (v2.24): distinct from the camp merchant — no apron, necklace or turban.
        /// Visible arms and legs with unit-scale pivots (v2.23 feedback: «чел без рук и без ног» — the old 0.01-scaled
        /// pivot cubes shrank limbs and tools 100×), work jacket with belt + zipper, cargo trousers, long uniform
        /// sleeves, and a customizable look: skin tone, eye colour, hairstyle + hair colour, headwear, uniform colour.
        /// </summary>
        private RemoteAvatar BuildAvatar(int id)
        {
            CharacterLook initial = CharacterLook.Default;
            Color uniformColor = CharacterLookCatalog.UniformColors[initial.UniformColor];
            Color backpackColor = CharacterLookCatalog.BackpackColors[initial.BackpackColor];
            Material skin = MakeAvatarMaterial(CharacterLookCatalog.SkinTones[initial.SkinTone]);
            Material uniform = MakeAvatarMaterial(uniformColor);
            Material accent = MakeAvatarMaterial(CharacterLookCatalog.GetUniformAccent(uniformColor));
            Material backpack = MakeAvatarMaterial(backpackColor);
            Material backpackAccent = MakeAvatarMaterial(CharacterLookCatalog.GetBackpackAccent(backpackColor));
            Material backpackStrap = MakeAvatarMaterial(CharacterLookCatalog.GetBackpackStrap(backpackColor));
            Material hair = MakeAvatarMaterial(CharacterLookCatalog.HairColors[initial.HairColor]);
            Material eye = MakeAvatarMaterial(CharacterLookCatalog.EyeColors[initial.EyeColor]);
            Material trousers = MakeAvatarMaterial(new Color(0.25f, 0.27f, 0.27f));
            Material pocket = MakeAvatarMaterial(new Color(0.31f, 0.33f, 0.32f));
            Material boots = MakeAvatarMaterial(new Color(0.16f, 0.13f, 0.10f));
            Material belt = MakeAvatarMaterial(new Color(0.22f, 0.16f, 0.11f));
            Material buckle = MakeAvatarMaterial(new Color(0.93f, 0.77f, 0.32f));
            Material eyeWhite = MakeAvatarMaterial(new Color(0.96f, 0.94f, 0.90f));
            Material mouth = MakeAvatarMaterial(new Color(0.58f, 0.22f, 0.20f));
            Material pupil = MakeAvatarMaterial(new Color(0.07f, 0.06f, 0.06f));
            Material hardHat = MakeAvatarMaterial(new Color(0.96f, 0.72f, 0.16f));
            Material lampLens = MakeAvatarMaterial(new Color(1f, 0.94f, 0.66f), true);
            Material sand = MakeAvatarMaterial(new Color(0.80f, 0.69f, 0.48f));
            Material hatBrown = MakeAvatarMaterial(new Color(0.29f, 0.20f, 0.14f));
            Material goldBand = MakeAvatarMaterial(new Color(0.93f, 0.77f, 0.32f));
            Material dark = MakeAvatarMaterial(new Color(0.12f, 0.11f, 0.10f));
            Material steel = MakeAvatarMaterial(new Color(0.62f, 0.64f, 0.66f));
            Material wood = MakeAvatarMaterial(new Color(0.54f, 0.35f, 0.21f));
            Material red = MakeAvatarMaterial(new Color(0.72f, 0.25f, 0.21f));
            Material cyan = MakeAvatarMaterial(new Color(0.35f, 0.9f, 1f));

            var root = new GameObject("RemotePlayer_" + id);
            root.transform.SetParent(transform, false);
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            var avatar = new RemoteAvatar
            {
                Root = root,
                SkinMaterial = skin,
                UniformMaterial = uniform,
                AccentMaterial = accent,
                HairMaterial = hair,
                EyeMaterial = eye,
                BackpackMaterial = backpack,
                BackpackAccentMaterial = backpackAccent,
                BackpackStrapMaterial = backpackStrap
            };
            Transform r = root.transform;

            // Legs + feet on unit-scale hip pivots (arms/legs stay visible and swing while walking).
            avatar.LeftLeg = AddPivot(r, "LeftLegPivot", new Vector3(-0.11f, 0.84f, 0f));
            AddPart(avatar.LeftLeg, "Pants", PrimitiveType.Cube, new Vector3(0f, -0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f), trousers);
            AddPart(avatar.LeftLeg, "Pocket", PrimitiveType.Cube, new Vector3(-0.088f, -0.36f, 0f), new Vector3(0.035f, 0.18f, 0.11f), pocket);
            AddPart(avatar.LeftLeg, "Foot", PrimitiveType.Cube, new Vector3(0f, -0.79f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), boots);
            avatar.RightLeg = AddPivot(r, "RightLegPivot", new Vector3(0.11f, 0.84f, 0f));
            AddPart(avatar.RightLeg, "Pants", PrimitiveType.Cube, new Vector3(0f, -0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f), trousers);
            AddPart(avatar.RightLeg, "Pocket", PrimitiveType.Cube, new Vector3(0.088f, -0.36f, 0f), new Vector3(0.035f, 0.18f, 0.11f), pocket);
            AddPart(avatar.RightLeg, "Foot", PrimitiveType.Cube, new Vector3(0f, -0.79f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), boots);

            // Work jacket (uniform colour), hem, collar, zipper, belt and buckle — not the merchant's apron/necklace.
            AddPart(r, "Jacket", PrimitiveType.Cube, new Vector3(0f, 1.08f, 0f), new Vector3(0.5f, 0.62f, 0.3f), uniform);
            AddPart(r, "JacketHem", PrimitiveType.Cube, new Vector3(0f, 0.79f, 0f), new Vector3(0.51f, 0.055f, 0.31f), accent);
            AddPart(r, "Collar", PrimitiveType.Cube, new Vector3(0f, 1.385f, 0.01f), new Vector3(0.34f, 0.055f, 0.31f), accent);
            AddPart(r, "Zipper", PrimitiveType.Cube, new Vector3(0f, 1.1f, 0.158f), new Vector3(0.04f, 0.52f, 0.022f), accent);
            AddPart(r, "Belt", PrimitiveType.Cube, new Vector3(0f, 0.875f, 0f), new Vector3(0.52f, 0.08f, 0.32f), belt);
            AddPart(r, "Buckle", PrimitiveType.Cube, new Vector3(0f, 0.875f, 0.166f), new Vector3(0.1f, 0.06f, 0.025f), buckle);
            AddPart(r, "Neck", PrimitiveType.Cube, new Vector3(0f, 1.43f, 0f), new Vector3(0.16f, 0.16f, 0.16f), skin);

            // Long uniform sleeves, cuffs and skin hands on unit-scale shoulder pivots.
            avatar.LeftArm = AddPivot(r, "LeftArmPivot", new Vector3(-0.32f, 1.34f, 0f));
            AddPart(avatar.LeftArm, "Arm", PrimitiveType.Cube, new Vector3(0f, -0.2f, 0f), new Vector3(0.15f, 0.38f, 0.17f), uniform);
            AddPart(avatar.LeftArm, "Cuff", PrimitiveType.Cube, new Vector3(0f, -0.38f, 0f), new Vector3(0.16f, 0.05f, 0.18f), accent);
            AddPart(avatar.LeftArm, "Hand", PrimitiveType.Cube, new Vector3(-0.015f, -0.48f, 0.02f), new Vector3(0.115f, 0.13f, 0.13f), skin);
            avatar.RightArm = AddPivot(r, "RightArmPivot", new Vector3(0.32f, 1.34f, 0f));
            AddPart(avatar.RightArm, "Arm", PrimitiveType.Cube, new Vector3(0f, -0.2f, 0f), new Vector3(0.15f, 0.38f, 0.17f), uniform);
            AddPart(avatar.RightArm, "Cuff", PrimitiveType.Cube, new Vector3(0f, -0.38f, 0f), new Vector3(0.16f, 0.05f, 0.18f), accent);
            AddPart(avatar.RightArm, "Hand", PrimitiveType.Cube, new Vector3(0.015f, -0.48f, 0.02f), new Vector3(0.115f, 0.13f, 0.13f), skin);

            // Every miner carries a colour-customizable backpack (v2.25): pack/lid/pockets in the chosen colour,
            // darker shoulder straps over the jacket and small buckles.
            BuildBackpack(r, backpack, backpackAccent, backpackStrap, buckle);

            // Head root keeps the face, all hairstyles and all headwear aligned; only the chosen variants are active.
            Transform headRoot = AddPivot(r, "HeadRoot", new Vector3(0f, 1.66f, 0f));
            AddPart(headRoot, "Head", PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.38f, 0.34f), skin);
            AddPart(headRoot, "EarL", PrimitiveType.Cube, new Vector3(-0.195f, 0f, 0f), new Vector3(0.05f, 0.11f, 0.08f), skin);
            AddPart(headRoot, "EarR", PrimitiveType.Cube, new Vector3(0.195f, 0f, 0f), new Vector3(0.05f, 0.11f, 0.08f), skin);
            AddPart(headRoot, "EyeWhiteL", PrimitiveType.Cube, new Vector3(-0.085f, 0.03f, 0.172f), new Vector3(0.094f, 0.072f, 0.02f), eyeWhite);
            AddPart(headRoot, "EyeWhiteR", PrimitiveType.Cube, new Vector3(0.085f, 0.03f, 0.172f), new Vector3(0.094f, 0.072f, 0.02f), eyeWhite);
            AddPart(headRoot, "IrisL", PrimitiveType.Cube, new Vector3(-0.083f, 0.03f, 0.183f), new Vector3(0.058f, 0.066f, 0.014f), eye);
            AddPart(headRoot, "IrisR", PrimitiveType.Cube, new Vector3(0.083f, 0.03f, 0.183f), new Vector3(0.058f, 0.066f, 0.014f), eye);
            AddPart(headRoot, "PupilL", PrimitiveType.Cube, new Vector3(-0.079f, 0.03f, 0.192f), new Vector3(0.027f, 0.044f, 0.01f), pupil);
            AddPart(headRoot, "PupilR", PrimitiveType.Cube, new Vector3(0.079f, 0.03f, 0.192f), new Vector3(0.027f, 0.044f, 0.01f), pupil);
            AddPart(headRoot, "BrowL", PrimitiveType.Cube, new Vector3(-0.085f, 0.092f, 0.172f), new Vector3(0.1f, 0.028f, 0.02f), hair, Quaternion.Euler(0f, 0f, 6f));
            AddPart(headRoot, "BrowR", PrimitiveType.Cube, new Vector3(0.085f, 0.092f, 0.172f), new Vector3(0.1f, 0.028f, 0.02f), hair, Quaternion.Euler(0f, 0f, -6f));
            AddPart(headRoot, "Nose", PrimitiveType.Cube, new Vector3(0f, -0.025f, 0.185f), new Vector3(0.07f, 0.09f, 0.06f), skin);
            AddPart(headRoot, "Mouth", PrimitiveType.Cube, new Vector3(0f, -0.115f, 0.172f), new Vector3(0.16f, 0.045f, 0.02f), mouth);
            avatar.HairStyles = BuildHairStyles(headRoot, hair, accent);
            avatar.HeadwearModels = BuildHeadwearModels(headRoot, uniform, accent, hardHat, lampLens, dark, sand, belt, hatBrown, goldBand);

            // Tool mount is posed in avatar space; arms are aimed at its grip points each frame (one- or two-handed).
            Transform toolAnchor = AddPivot(r, "ToolMount", Vector3.zero);
            avatar.ToolRoot = toolAnchor;
            avatar.ToolModels = BuildRemoteToolModels(avatar.ToolRoot, steel, wood, buckle, red, dark, cyan);

            ApplyLook(avatar, initial);
            return avatar;
        }

        private static GameObject[] BuildHairStyles(Transform headRoot, Material hair, Material accent)
        {
            var roots = new GameObject[CharacterLookCatalog.HairStyleCount];
            for (int i = 0; i < roots.Length; i++)
            {
                Transform root = AddPivot(headRoot, "HairStyle_" + i, Vector3.zero);
                roots[i] = root.gameObject;
                switch (i)
                {
                    case 0: // Короткие
                        AddPart(root, "Top", PrimitiveType.Cube, new Vector3(0f, 0.2f, -0.01f), new Vector3(0.385f, 0.09f, 0.365f), hair);
                        AddPart(root, "Back", PrimitiveType.Cube, new Vector3(0f, 0.09f, -0.17f), new Vector3(0.365f, 0.19f, 0.035f), hair);
                        AddPart(root, "SideL", PrimitiveType.Cube, new Vector3(-0.186f, 0.11f, -0.01f), new Vector3(0.035f, 0.14f, 0.32f), hair);
                        AddPart(root, "SideR", PrimitiveType.Cube, new Vector3(0.186f, 0.11f, -0.01f), new Vector3(0.035f, 0.14f, 0.32f), hair);
                        AddPart(root, "Fringe", PrimitiveType.Cube, new Vector3(0f, 0.165f, 0.166f), new Vector3(0.36f, 0.045f, 0.035f), hair);
                        break;
                    case 1: // Пышные
                        AddPart(root, "Top", PrimitiveType.Cube, new Vector3(0f, 0.235f, -0.005f), new Vector3(0.42f, 0.15f, 0.4f), hair);
                        AddPart(root, "TuftL", PrimitiveType.Cube, new Vector3(-0.11f, 0.315f, -0.02f), new Vector3(0.17f, 0.07f, 0.28f), hair);
                        AddPart(root, "TuftR", PrimitiveType.Cube, new Vector3(0.12f, 0.31f, 0.01f), new Vector3(0.15f, 0.065f, 0.26f), hair);
                        AddPart(root, "Back", PrimitiveType.Cube, new Vector3(0f, 0.1f, -0.185f), new Vector3(0.4f, 0.23f, 0.055f), hair);
                        AddPart(root, "SideL", PrimitiveType.Cube, new Vector3(-0.205f, 0.1f, 0f), new Vector3(0.06f, 0.2f, 0.3f), hair);
                        AddPart(root, "SideR", PrimitiveType.Cube, new Vector3(0.205f, 0.1f, 0f), new Vector3(0.06f, 0.2f, 0.3f), hair);
                        AddPart(root, "Fringe", PrimitiveType.Cube, new Vector3(0f, 0.18f, 0.17f), new Vector3(0.36f, 0.065f, 0.06f), hair);
                        break;
                    case 2: // Хвост
                        AddLongHairBase(root, hair);
                        AddPart(root, "TailUpper", PrimitiveType.Cube, new Vector3(0f, 0.035f, -0.24f), new Vector3(0.11f, 0.26f, 0.11f), hair);
                        AddPart(root, "TailLower", PrimitiveType.Cube, new Vector3(0f, -0.155f, -0.255f), new Vector3(0.095f, 0.18f, 0.095f), hair);
                        AddPart(root, "Tie", PrimitiveType.Cube, new Vector3(0f, 0.145f, -0.225f), new Vector3(0.13f, 0.05f, 0.12f), accent);
                        break;
                    case 3: // Косичка
                        AddLongHairBase(root, hair);
                        AddPart(root, "Braid1", PrimitiveType.Cube, new Vector3(0f, 0.04f, -0.235f), new Vector3(0.115f, 0.17f, 0.1f), hair);
                        AddPart(root, "Braid2", PrimitiveType.Cube, new Vector3(0f, -0.115f, -0.245f), new Vector3(0.1f, 0.16f, 0.09f), hair);
                        AddPart(root, "Braid3", PrimitiveType.Cube, new Vector3(0f, -0.26f, -0.25f), new Vector3(0.085f, 0.15f, 0.08f), hair);
                        AddPart(root, "Tie", PrimitiveType.Cube, new Vector3(0f, -0.345f, -0.25f), new Vector3(0.1f, 0.045f, 0.09f), accent);
                        break;
                    case 4: // Ирокез
                        AddPart(root, "CrestFront", PrimitiveType.Cube, new Vector3(0f, 0.215f, 0.13f), new Vector3(0.1f, 0.14f, 0.11f), hair);
                        AddPart(root, "CrestMid", PrimitiveType.Cube, new Vector3(0f, 0.24f, 0.01f), new Vector3(0.1f, 0.17f, 0.12f), hair);
                        AddPart(root, "CrestBack", PrimitiveType.Cube, new Vector3(0f, 0.215f, -0.11f), new Vector3(0.1f, 0.14f, 0.13f), hair);
                        AddPart(root, "Back", PrimitiveType.Cube, new Vector3(0f, 0.09f, -0.17f), new Vector3(0.3f, 0.12f, 0.04f), hair);
                        break;
                    // 5: Лысый — пустой корень, волос нет.
                }
            }

            return roots;
        }

        private static void AddLongHairBase(Transform root, Material hair)
        {
            AddPart(root, "Top", PrimitiveType.Cube, new Vector3(0f, 0.2f, -0.01f), new Vector3(0.385f, 0.09f, 0.365f), hair);
            AddPart(root, "Back", PrimitiveType.Cube, new Vector3(0f, 0.09f, -0.17f), new Vector3(0.365f, 0.19f, 0.035f), hair);
            AddPart(root, "SideL", PrimitiveType.Cube, new Vector3(-0.186f, 0.11f, -0.01f), new Vector3(0.035f, 0.14f, 0.32f), hair);
            AddPart(root, "SideR", PrimitiveType.Cube, new Vector3(0.186f, 0.11f, -0.01f), new Vector3(0.035f, 0.14f, 0.32f), hair);
            AddPart(root, "Fringe", PrimitiveType.Cube, new Vector3(0f, 0.165f, 0.166f), new Vector3(0.36f, 0.045f, 0.035f), hair);
        }

        private static GameObject[] BuildHeadwearModels(
            Transform headRoot,
            Material uniform,
            Material accent,
            Material hardHat,
            Material lampLens,
            Material dark,
            Material sand,
            Material brown,
            Material hatBrown,
            Material goldBand)
        {
            var roots = new GameObject[CharacterLookCatalog.HeadwearCount];
            for (int i = 0; i < roots.Length; i++)
            {
                Transform root = AddPivot(headRoot, "Headwear_" + i, Vector3.zero);
                roots[i] = root.gameObject;
                switch (i)
                {
                    case 1: // Каска
                        AddPart(root, "Dome", PrimitiveType.Cube, new Vector3(0f, 0.245f, 0f), new Vector3(0.42f, 0.15f, 0.42f), hardHat);
                        AddPart(root, "Brim", PrimitiveType.Cube, new Vector3(0f, 0.178f, 0.085f), new Vector3(0.44f, 0.04f, 0.45f), hardHat);
                        AddPart(root, "Ridge", PrimitiveType.Cube, new Vector3(0f, 0.325f, 0f), new Vector3(0.1f, 0.03f, 0.3f), hardHat);
                        AddPart(root, "LampBody", PrimitiveType.Cube, new Vector3(0f, 0.255f, 0.225f), new Vector3(0.13f, 0.09f, 0.05f), dark);
                        AddPart(root, "LampLens", PrimitiveType.Cube, new Vector3(0f, 0.255f, 0.255f), new Vector3(0.075f, 0.06f, 0.022f), lampLens);
                        break;
                    case 2: // Кепка
                        AddPart(root, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.185f, 0.19f), new Vector3(0.38f, 0.04f, 0.22f), dark);
                        AddPart(root, "Crown", PrimitiveType.Cube, new Vector3(0f, 0.245f, -0.01f), new Vector3(0.4f, 0.12f, 0.4f), uniform);
                        AddPart(root, "Button", PrimitiveType.Cube, new Vector3(0f, 0.31f, 0f), new Vector3(0.05f, 0.03f, 0.05f), accent);
                        break;
                    case 3: // Панама
                        AddPart(root, "Brim", PrimitiveType.Cube, new Vector3(0f, 0.205f, 0f), new Vector3(0.58f, 0.04f, 0.58f), sand);
                        AddPart(root, "Crown", PrimitiveType.Cube, new Vector3(0f, 0.275f, 0f), new Vector3(0.33f, 0.12f, 0.33f), sand);
                        AddPart(root, "Band", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(0.35f, 0.045f, 0.35f), brown);
                        break;
                    case 4: // Бандана (только повязка на лбу — волосы сверху остаются видны, не чалма торговца)
                        AddPart(root, "Band", PrimitiveType.Cube, new Vector3(0f, 0.13f, 0.004f), new Vector3(0.385f, 0.085f, 0.37f), accent);
                        AddPart(root, "Knot", PrimitiveType.Cube, new Vector3(0.205f, 0.115f, -0.105f), new Vector3(0.09f, 0.09f, 0.085f), accent);
                        AddPart(root, "TailA", PrimitiveType.Cube, new Vector3(0.245f, 0.055f, -0.14f), new Vector3(0.065f, 0.155f, 0.06f), accent, Quaternion.Euler(0f, 0f, -25f));
                        AddPart(root, "TailB", PrimitiveType.Cube, new Vector3(0.175f, 0.045f, -0.145f), new Vector3(0.06f, 0.13f, 0.055f), accent, Quaternion.Euler(0f, 0f, 20f));
                        break;
                    case 5: // Шляпа
                        AddPart(root, "Brim", PrimitiveType.Cube, new Vector3(0f, 0.205f, 0f), new Vector3(0.6f, 0.04f, 0.6f), hatBrown);
                        AddPart(root, "Crown", PrimitiveType.Cube, new Vector3(0f, 0.285f, 0f), new Vector3(0.32f, 0.17f, 0.32f), hatBrown);
                        AddPart(root, "Band", PrimitiveType.Cube, new Vector3(0f, 0.225f, 0f), new Vector3(0.345f, 0.04f, 0.345f), goldBand);
                        break;
                    // 0: Без убора — пустой корень.
                }
            }

            return roots;
        }

        /// <summary>Applies palette colours, the chosen hairstyle and the chosen headwear to a remote miner.</summary>
        private static void ApplyLook(RemoteAvatar avatar, CharacterLook look)
        {
            if (avatar == null)
            {
                return;
            }

            look = look.Sanitized();
            avatar.Look = look;
            Color uniform = CharacterLookCatalog.UniformColors[look.UniformColor];
            Color backpack = CharacterLookCatalog.BackpackColors[look.BackpackColor];
            SetMaterialColor(avatar.SkinMaterial, CharacterLookCatalog.SkinTones[look.SkinTone]);
            SetMaterialColor(avatar.EyeMaterial, CharacterLookCatalog.EyeColors[look.EyeColor]);
            SetMaterialColor(avatar.HairMaterial, CharacterLookCatalog.HairColors[look.HairColor]);
            SetMaterialColor(avatar.UniformMaterial, uniform);
            SetMaterialColor(avatar.AccentMaterial, CharacterLookCatalog.GetUniformAccent(uniform));
            SetMaterialColor(avatar.BackpackMaterial, backpack);
            SetMaterialColor(avatar.BackpackAccentMaterial, CharacterLookCatalog.GetBackpackAccent(backpack));
            SetMaterialColor(avatar.BackpackStrapMaterial, CharacterLookCatalog.GetBackpackStrap(backpack));
            SetActiveModel(avatar.HairStyles, look.HairStyle);
            SetActiveModel(avatar.HeadwearModels, look.Headwear);
        }

        private static void SetActiveModel(GameObject[] models, int activeIndex)
        {
            if (models == null)
            {
                return;
            }

            for (int i = 0; i < models.Length; i++)
            {
                GameObject model = models[i];
                if (model == null)
                {
                    continue;
                }

                bool active = i == activeIndex;
                if (model.activeSelf != active)
                {
                    model.SetActive(active);
                }
            }
        }

        private static void BuildBackpack(Transform r, Material pack, Material packAccent, Material packStrap, Material buckle)
        {
            Transform root = AddPivot(r, "Backpack", Vector3.zero);
            AddPart(root, "Pack", PrimitiveType.Cube, new Vector3(0f, 1.10f, -0.225f), new Vector3(0.42f, 0.48f, 0.2f), pack);
            AddPart(root, "Lid", PrimitiveType.Cube, new Vector3(0f, 1.33f, -0.23f), new Vector3(0.44f, 0.11f, 0.22f), packAccent);
            AddPart(root, "Pocket", PrimitiveType.Cube, new Vector3(0f, 1.02f, -0.34f), new Vector3(0.28f, 0.18f, 0.07f), packAccent);
            AddPart(root, "PocketFlap", PrimitiveType.Cube, new Vector3(0f, 1.105f, -0.345f), new Vector3(0.29f, 0.055f, 0.075f), pack);
            AddPart(root, "SidePocketL", PrimitiveType.Cube, new Vector3(-0.225f, 1.02f, -0.23f), new Vector3(0.06f, 0.16f, 0.13f), packAccent);
            AddPart(root, "SidePocketR", PrimitiveType.Cube, new Vector3(0.225f, 1.02f, -0.23f), new Vector3(0.06f, 0.16f, 0.13f), packAccent);
            AddPart(root, "Handle", PrimitiveType.Cube, new Vector3(0f, 1.405f, -0.22f), new Vector3(0.12f, 0.035f, 0.055f), packStrap);
            AddPart(root, "StrapL", PrimitiveType.Cube, new Vector3(-0.135f, 1.24f, 0.158f), new Vector3(0.06f, 0.34f, 0.024f), packStrap);
            AddPart(root, "StrapR", PrimitiveType.Cube, new Vector3(0.135f, 1.24f, 0.158f), new Vector3(0.06f, 0.34f, 0.024f), packStrap);
            AddPart(root, "StrapTopL", PrimitiveType.Cube, new Vector3(-0.135f, 1.402f, -0.02f), new Vector3(0.06f, 0.035f, 0.3f), packStrap);
            AddPart(root, "StrapTopR", PrimitiveType.Cube, new Vector3(0.135f, 1.402f, -0.02f), new Vector3(0.06f, 0.035f, 0.3f), packStrap);
            AddPart(root, "StrapBuckleL", PrimitiveType.Cube, new Vector3(-0.135f, 1.16f, 0.173f), new Vector3(0.075f, 0.05f, 0.02f), buckle);
            AddPart(root, "StrapBuckleR", PrimitiveType.Cube, new Vector3(0.135f, 1.16f, 0.173f), new Vector3(0.075f, 0.05f, 0.02f), buckle);
        }

        /// <summary>True for heavy tools gripped with both hands: jackhammer (T-bar) and drill (rear + side handle).</summary>
        public static bool IsTwoHandedTool(ToolId tool)
        {
            return tool == ToolId.Jackhammer || tool == ToolId.Drill;
        }

        /// <summary>Grip point in the tool model's local space where the right or left hand holds it.</summary>
        public static Vector3 GetToolGripLocal(ToolId tool, bool leftHand)
        {
            switch (tool)
            {
                case ToolId.Jackhammer:
                    return leftHand ? new Vector3(-0.17f, 0.02f, 0f) : new Vector3(0.17f, 0.02f, 0f);
                case ToolId.Drill:
                    return leftHand ? new Vector3(-0.12f, 0.02f, 0.06f) : Vector3.zero;
                default:
                    return Vector3.zero;
            }
        }

        /// <summary>Rotation from Y (yaw), X (pitch) and Z (roll) angles in a fixed order, independent of Euler presets.</summary>
        private static Quaternion PoseRot(float x, float y, float z)
        {
            return Quaternion.AngleAxis(y, Vector3.up) * Quaternion.AngleAxis(x, Vector3.right) * Quaternion.AngleAxis(z, Vector3.forward);
        }

        /// <summary>Rest and strike pose of a held tool in avatar-local space for swing 0..1.</summary>
        private static void EvaluateToolPose(ToolId tool, float swing, float time, out Vector3 position, out Quaternion rotation)
        {
            float s = Mathf.Clamp01(swing);
            switch (tool)
            {
                case ToolId.Pick:
                    // Ready: pick raised diagonally up-right in one hand; strike: the head arcs forward and down.
                    position = Vector3.Lerp(new Vector3(0.40f, 0.96f, 0.28f), new Vector3(0.36f, 0.96f, 0.28f), s);
                    rotation = Quaternion.Slerp(PoseRot(15f, 0f, -25f), PoseRot(100f, 0f, -12f), s);
                    break;
                case ToolId.Jackhammer:
                    // Heavy two-handed T-bar demolition hammer, chisel pointed down; jolts forward on a strike.
                    position = new Vector3(Mathf.Sin(time * 41f) * 0.008f * s, 1.02f + (Mathf.Cos(time * 34f) * 0.006f * s), 0.33f);
                    rotation = PoseRot(-7f * s, 0f, 0f);
                    break;
                case ToolId.Dynamite:
                    position = new Vector3(0.41f, 0.96f + (0.02f * s), 0.28f + (0.03f * s));
                    rotation = PoseRot(-6f + (16f * s), -10f, -16f);
                    break;
                case ToolId.Drill:
                    // Two-handed heavy drill aimed forward-right; the bit pushes in and vibrates during a strike.
                    rotation = PoseRot(-4f, 35f, 0f);
                    position = new Vector3(0f, 1.02f, 0.16f) + (rotation * new Vector3(0f, 0f, 0.022f * s));
                    position += new Vector3(Mathf.Sin(time * 37f) * 0.007f * s, Mathf.Cos(time * 43f) * 0.005f * s, 0f);
                    break;
                case ToolId.Cutter:
                    position = new Vector3(0.40f, 0.97f, 0.30f + (0.02f * s));
                    rotation = PoseRot(5f - (4f * s), -12f, -8f);
                    break;
                default:
                    position = Vector3.zero;
                    rotation = Quaternion.identity;
                    break;
            }
        }

        /// <summary>Aims a rigid arm's hand toward a target point in avatar-local space.</summary>
        private static void AimArmAt(Transform arm, Vector3 targetRootLocal)
        {
            if (arm == null)
            {
                return;
            }

            Vector3 direction = targetRootLocal - arm.localPosition;
            if (direction.sqrMagnitude < 0.000001f)
            {
                return;
            }

            arm.localRotation = Quaternion.FromToRotation(Vector3.down, direction.normalized);
        }

        private static Transform NewToolRoot(Transform parent, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            return root.transform;
        }

        /// <summary>
        /// Low-poly held-tool visuals for a remote avatar (indices match ToolId: 1..5, plus empty hands 0). Each model's
        /// local origin is its grip point / pose centre (v2.25): pickaxe shaft along +Y with the head on top, jackhammer
        /// T-bar at the origin, dynamite bundle above the grip, drill barrel along +Z with rear + side handles, cutter
        /// grip at the origin and nozzle along +Z.
        /// </summary>
        private static Transform[] BuildRemoteToolModels(Transform anchor, Material steel, Material wood, Material yellow, Material red, Material dark, Material cyan)
        {
            var models = new Transform[ToolCatalog.ToolCount];

            Transform pick = NewToolRoot(anchor, "Pick");
            AddPart(pick, "Shaft", PrimitiveType.Cube, new Vector3(0f, 0.16f, 0f), new Vector3(0.055f, 0.7f, 0.055f), wood);
            AddPart(pick, "Head", PrimitiveType.Cube, new Vector3(0f, 0.48f, 0f), new Vector3(0.6f, 0.105f, 0.105f), steel);
            AddPart(pick, "HornL", PrimitiveType.Cube, new Vector3(-0.35f, 0.445f, 0f), new Vector3(0.16f, 0.09f, 0.095f), steel, Quaternion.Euler(0f, 0f, 22f));
            AddPart(pick, "HornR", PrimitiveType.Cube, new Vector3(0.35f, 0.445f, 0f), new Vector3(0.16f, 0.09f, 0.095f), steel, Quaternion.Euler(0f, 0f, -22f));
            models[1] = pick;

            Transform jack = NewToolRoot(anchor, "Jackhammer");
            AddPart(jack, "HandleBar", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.48f, 0.06f, 0.075f), dark);
            AddPart(jack, "HandleCapL", PrimitiveType.Cube, new Vector3(-0.225f, 0.02f, 0f), new Vector3(0.045f, 0.075f, 0.09f), red);
            AddPart(jack, "HandleCapR", PrimitiveType.Cube, new Vector3(0.225f, 0.02f, 0f), new Vector3(0.045f, 0.075f, 0.09f), red);
            AddPart(jack, "PostL", PrimitiveType.Cube, new Vector3(-0.095f, -0.08f, 0f), new Vector3(0.05f, 0.16f, 0.08f), dark);
            AddPart(jack, "PostR", PrimitiveType.Cube, new Vector3(0.095f, -0.08f, 0f), new Vector3(0.05f, 0.16f, 0.08f), dark);
            AddPart(jack, "TopCap", PrimitiveType.Cube, new Vector3(0f, -0.1f, 0f), new Vector3(0.25f, 0.06f, 0.23f), dark);
            AddPart(jack, "Body", PrimitiveType.Cube, new Vector3(0f, -0.27f, 0f), new Vector3(0.21f, 0.38f, 0.21f), yellow);
            AddPart(jack, "Label", PrimitiveType.Cube, new Vector3(0f, -0.24f, 0.112f), new Vector3(0.1f, 0.1f, 0.02f), red);
            AddPart(jack, "Vent", PrimitiveType.Cube, new Vector3(0f, -0.36f, 0.11f), new Vector3(0.16f, 0.035f, 0.015f), dark);
            AddPart(jack, "Chisel", PrimitiveType.Cube, new Vector3(0f, -0.6f, 0f), new Vector3(0.07f, 0.28f, 0.07f), steel);
            AddPart(jack, "Tip", PrimitiveType.Cube, new Vector3(0f, -0.77f, 0f), new Vector3(0.05f, 0.1f, 0.05f), steel);
            models[2] = jack;

            Transform dynamite = NewToolRoot(anchor, "Dynamite");
            AddPart(dynamite, "StickL", PrimitiveType.Cube, new Vector3(-0.075f, 0.1f, 0f), new Vector3(0.062f, 0.28f, 0.062f), red);
            AddPart(dynamite, "StickC", PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(0.062f, 0.28f, 0.062f), red);
            AddPart(dynamite, "StickR", PrimitiveType.Cube, new Vector3(0.075f, 0.1f, 0f), new Vector3(0.062f, 0.28f, 0.062f), red);
            AddPart(dynamite, "BandLow", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.22f, 0.045f, 0.1f), wood);
            AddPart(dynamite, "BandHigh", PrimitiveType.Cube, new Vector3(0f, 0.18f, 0f), new Vector3(0.22f, 0.045f, 0.1f), wood);
            AddPart(dynamite, "Fuse", PrimitiveType.Cube, new Vector3(0.03f, 0.285f, 0f), new Vector3(0.025f, 0.11f, 0.025f), yellow, Quaternion.Euler(0f, 0f, -24f));
            models[3] = dynamite;

            Transform drill = NewToolRoot(anchor, "Drill");
            AddPart(drill, "Grip", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.16f, 0.1f), dark);
            AddPart(drill, "RearHousing", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.065f), new Vector3(0.19f, 0.17f, 0.11f), yellow);
            AddPart(drill, "Motor", PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.25f), new Vector3(0.22f, 0.21f, 0.34f), yellow);
            AddPart(drill, "MotorTrim", PrimitiveType.Cube, new Vector3(0f, 0.17f, 0.25f), new Vector3(0.14f, 0.025f, 0.22f), dark);
            AddPart(drill, "SideHandle", PrimitiveType.Cube, new Vector3(-0.12f, 0.02f, 0.06f), new Vector3(0.065f, 0.17f, 0.085f), dark);
            AddPart(drill, "SideBracket", PrimitiveType.Cube, new Vector3(-0.095f, 0.06f, 0.06f), new Vector3(0.06f, 0.06f, 0.08f), steel);
            AddPart(drill, "Chuck", PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.45f), new Vector3(0.13f, 0.13f, 0.11f), steel);
            AddPart(drill, "Bit", PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.6f), new Vector3(0.055f, 0.055f, 0.32f), steel);
            AddPart(drill, "BitGlow", PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.77f), new Vector3(0.04f, 0.04f, 0.065f), cyan);
            models[4] = drill;

            Transform cutter = NewToolRoot(anchor, "Cutter");
            AddPart(cutter, "Grip", PrimitiveType.Cube, new Vector3(0f, 0f, -0.02f), new Vector3(0.06f, 0.16f, 0.08f), dark);
            AddPart(cutter, "Body", PrimitiveType.Cube, new Vector3(0f, 0.1f, 0.08f), new Vector3(0.13f, 0.14f, 0.34f), dark);
            AddPart(cutter, "TopCell", PrimitiveType.Cube, new Vector3(0f, 0.19f, 0.08f), new Vector3(0.05f, 0.035f, 0.24f), cyan);
            AddPart(cutter, "Tank", PrimitiveType.Cube, new Vector3(0.085f, 0.08f, -0.01f), new Vector3(0.06f, 0.15f, 0.11f), steel);
            AddPart(cutter, "Nozzle", PrimitiveType.Cube, new Vector3(0f, 0.1f, 0.29f), new Vector3(0.07f, 0.07f, 0.16f), steel);
            AddPart(cutter, "Beam", PrimitiveType.Cube, new Vector3(0f, 0.1f, 0.46f), new Vector3(0.025f, 0.025f, 0.18f), cyan);
            models[5] = cutter;

            return models;
        }
    }
}
