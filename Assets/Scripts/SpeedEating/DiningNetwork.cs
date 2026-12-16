using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace CannibalCafe.SpeedEating
{
    // One PUN client per signed-in player. No PhotonViews or buffered chat events:
    // the guest sends intents, the master replies with a per-seat state or message.
    public sealed class DiningNetwork : MonoBehaviourPunCallbacks, IOnEventCallback
    {
        private const byte Command = 41, Snapshot = 42, Line = 43, Composing = 44, Presence = 45, ResumeCheck = 46;
        private const int GraceSeconds = 120;
        private const string HostKey = "dinnerHost", ModeKey = "mode", Mode = "SpeedEating.v3";
        private readonly Dictionary<string, string> rooms = new();
        private DiningMenu menu;
        private DinnerClient client;
        private DinnerHost host;
        private OpenRouterChat relay;
        private string account, nickname;
        private bool entering, atTable, leaving, quitting;
        private int guest, owner;
        private string table;
        private bool reconnecting, background, peerAway, quickAttempt;
        private double graceUntil, nextAttempt, checkUntil;
        private int checkId;
        private bool checking;
        private int lastShown;
        private DinnerConnection connection;
        private int Peer => host == null ? owner : guest;
        private bool Paused => reconnecting || checking || peerAway || background;
        private string version = Mode;
#if CANNIBALCAFE_TEST_PLAYER
        internal Stage TestPhase => client.Phase;
        internal int TestOpponent => host.GuestProfile;
        internal bool TestPaused => Paused;
        internal ModelState TestModel => client.Model;
        internal bool TestOutage()
        {
            if (host == null || !host.WithModel) return false;
            host.TestTransport = (_, _) =>
            {
                host.TestTransport = null;
                return null;
            };
            return true;
        }
        internal bool TestJoined => atTable && !leaving && !reconnecting && PhotonNetwork.InRoom;
        internal string TestRoom
        {
            get
            {
                foreach (var item in rooms)
                    if (item.Value == "CafeProbeHost") return item.Key;
                return null;
            }
        }
        internal void Probe(string isolation)
        {
            version = "QA." + isolation;
        }
        internal void EndProbe() => Leave(null);
#endif
        private float retryAt;
        private string exitReason;

        internal void Initialize(DiningMenu menu, DinnerView view, OpenRouterChat relay)
        {
            this.menu = menu;
            this.relay = relay;
            client = new DinnerClient(view, () => Leave(null), Send, menu.Completed);
            connection = new DinnerConnection(transform, () => Leave(null),
                () => Send(client.Version, Intent.RetryModel, 0, null));
            PhotonNetwork.KeepAliveInBackground = GraceSeconds;
        }

        public void Login(string id, string displayName)
        {
            account = id;
            nickname = displayName;
            menu.Show(id, nickname);
            Connect();
        }

        public void Logout()
        {
            account = null;
            rooms.Clear();
            menu.Hide();
            if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
        }

        private void Connect()
        {
            if (account == null || PhotonNetwork.IsConnected) return;
            retryAt = Time.unscaledTime + 10;
            PhotonNetwork.AuthValues = new AuthenticationValues(account);
            PhotonNetwork.NickName = nickname;
            // Photon lists rooms per region and version. Keep both peers on the
            // same lobby without changing the project's other multiplayer modes.
            var settings = PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
            settings.FixedRegion = "eu";
            settings.AppVersion = version;
            if (!PhotonNetwork.ConnectUsingSettings(settings))
                menu.Notice("Unable to connect to the dining service.");
        }

        public override void OnConnectedToMaster()
        {
            if (account == null) { PhotonNetwork.Disconnect(); return; }
            if (reconnecting && PhotonNetwork.RejoinRoom(table)) return;
            if (reconnecting) Expired();
            if (!PhotonNetwork.InLobby && !PhotonNetwork.JoinLobby())
                menu.Notice("Can't load dinners. Please try again.");
        }

        public override void OnJoinedLobby()
        {
            rooms.Clear();
            menu.Rooms(rooms);
        }

        public override void OnRoomListUpdate(List<RoomInfo> updates)
        {
            if (atTable || account == null) return;
            foreach (RoomInfo room in updates)
            {
                if (!room.RemovedFromList && room.IsOpen && room.IsVisible && room.PlayerCount == 1 &&
                    room.MaxPlayers == 2 && room.CustomProperties[ModeKey] as string == version &&
                    room.CustomProperties[HostKey] is string name)
                    rooms[room.Name] = name;
                else rooms.Remove(room.Name);
            }
            menu.Rooms(rooms);
        }

        public void Host() => Enter(null);
        public void Join(string room) => Enter(room);

        private void Enter(string room)
        {
            if (entering || atTable || account == null) return;
            if (!PhotonNetwork.InLobby)
            {
                menu.Notice("Connecting to the dining service. Please try again in a moment.");
                if (!PhotonNetwork.IsConnected && Time.unscaledTime >= retryAt) Connect();
                return;
            }
            entering = true;
            menu.SetBusy(true);
            bool started = room != null
                ? rooms.ContainsKey(room) && PhotonNetwork.JoinRoom(room)
                : PhotonNetwork.CreateRoom(Guid.NewGuid().ToString("N"), new RoomOptions
                {
                    MaxPlayers = 2,
                    PlayerTtl = GraceSeconds * 1000,
                    EmptyRoomTtl = 60000,
                    IsOpen = true,
                    IsVisible = true,
                    CustomRoomProperties = new Hashtable { [ModeKey] = version, [HostKey] = nickname },
                    CustomRoomPropertiesForLobby = new[] { ModeKey, HostKey }
                });
            if (!started) Failed("Can't join this dinner. Please try again.");
        }

        private void Failed(string message)
        {
            entering = false;
            menu.SetBusy(false);
            menu.Notice(message);
        }

        public override void OnCreateRoomFailed(short returnCode, string message) =>
            Failed("Can't host a dinner right now. Please try again.");

        public override void OnJoinRoomFailed(short returnCode, string message)
        {
            if (reconnecting)
            {
                if (returnCode == ErrorCode.JoinFailedFoundActiveJoiner)
                {
                    PhotonNetwork.Disconnect();
                    return;
                }
                Expired();
                if (PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InLobby) PhotonNetwork.JoinLobby();
                return;
            }
            Failed("This dinner is no longer available.");
        }

        public override void OnJoinedRoom()
        {
            if (reconnecting)
            {
                reconnecting = false;
                if (PhotonNetwork.CurrentRoom.Name != table || PhotonNetwork.LocalPlayer.ActorNumber !=
                    (host == null ? guest : owner))
                {
                    Leave("This dinner is no longer available.");
                    return;
                }
                var other = PhotonNetwork.CurrentRoom.GetPlayer(Peer);
                if (Peer != 0 && other == null)
                {
                    if (host == null || host.Phase != Stage.Lobby)
                    {
                        Leave("The other diner left the session.");
                        return;
                    }
                    guest = 0;
                    host.UpdatePlayers(1);
                }
                peerAway = other != null && other.IsInactive;
                ResumeState();
                Announce();
                return;
            }
            entering = false;
            leaving = false;
            atTable = true;
            menu.SetBusy(false);
            menu.Hide();
            rooms.Clear();
            client.Reset();
            table = PhotonNetwork.CurrentRoom.Name;
            owner = PhotonNetwork.MasterClient.ActorNumber;
            guest = PhotonNetwork.IsMasterClient ? 0 : PhotonNetwork.LocalPlayer.ActorNumber;
            if (account == null || PhotonNetwork.CurrentRoom.CustomProperties[ModeKey] as string != version)
            {
                Leave("This dinner is no longer available.");
                return;
            }
            if (!PhotonNetwork.IsMasterClient)
            {
                // Initial local feedback until the master's reliable lobby snapshot arrives.
                client.Accept(new SeatUpdate { phase = Stage.Lobby, profile = -1, ready = new bool[2], seat = 1 });
                return;
            }

            try
            {
                host = new DinnerHost(this, relay, () => PhotonNetwork.ServerTimestamp, LockRoom, Publish, Deliver, Indicate);
                var others = PhotonNetwork.PlayerListOthers;
                guest = others.Length == 0 ? 0 : others[0].ActorNumber;
                host.Start(1 + others.Length);
            }
            catch (InvalidOperationException exception)
            {
                Debug.LogException(exception);
                Leave("Couldn't prepare the profiles. Please try again.");
            }
        }

        public override void OnPlayerEnteredRoom(Player other)
        {
            if (!atTable || leaving) return;
            if (other.ActorNumber == Peer)
            {
                peerAway = false;
                ResumeState();
                if (background) Announce();
                return;
            }
            if (host == null || host.Phase != Stage.Lobby) return;
            guest = other.ActorNumber;
            host.UpdatePlayers(2);
            if (background) Announce();
        }

        private void LockRoom()
        {
            PhotonNetwork.CurrentRoom.IsOpen = false;
            PhotonNetwork.CurrentRoom.IsVisible = false;
        }

        public override void OnPlayerLeftRoom(Player other)
        {
            if (!atTable || leaving || other.ActorNumber != Peer || client.Phase == Stage.Victory) return;
            if (other.IsInactive)
            {
                HoldPeer(true);
                return;
            }
            peerAway = false;
            guest = 0;
            if (host != null && host.Phase == Stage.Lobby)
            {
                host.UpdatePlayers(1);
                ResumeState();
            }
            else Leave("The other diner left the session.");
        }

        // The game host is the original actor, even if PUN temporarily promotes
        // the guest while Android has suspended the host process.
        private void HoldPeer(bool away)
        {
            // A rejoin fires OnPlayerEnteredRoom, then the peer also announces
            // its presence. Replay the history only once for that transition.
            if (peerAway == away) return;
            if (away) graceUntil = Time.realtimeSinceStartupAsDouble + GraceSeconds;
            peerAway = away;
            ResumeState();
        }

        private void ResumeState()
        {
            host?.Pause(Paused);
            if (Paused || leaving || !PhotonNetwork.InRoom) return;
            connection.Hide();
            lastShown = 0;
            host?.Resync();
        }

        private void Announce()
        {
            if (Peer == 0 || !PhotonNetwork.InRoom || leaving) return;
            Raise(Presence, background, Peer);
            PhotonNetwork.SendAllOutgoingCommands();
        }

        private void OnApplicationPause(bool paused)
        {
            // OnApplicationFocus also fires when Android opens its keyboard.
            if (background == paused) return;
            background = paused;
            if (!atTable || leaving || client.Phase == Stage.Victory) return;
            double now = Time.realtimeSinceStartupAsDouble;
            checking = false;
            if (paused) graceUntil = now + GraceSeconds;
            else if (!reconnecting && PhotonNetwork.InRoom)
            {
                // Android may have suspended UDP even though PUN still reports Joined.
                // Require a round trip through the room server before advancing the
                // clock. A self-targeted reliable event works even if both users left
                // the foreground, without publishing any game data.
                checking = true;
                checkUntil = now + 2.5;
                Raise(ResumeCheck, ++checkId, PhotonNetwork.LocalPlayer.ActorNumber);
                PhotonNetwork.SendAllOutgoingCommands();
                return;
            }
            ResumeState();
            Announce();
        }

        private void Expired()
        {
            exitReason = "The table has closed. Please start a new dinner.";
            ReturnToMenu();
        }

        private void Leave(string reason)
        {
            if (!atTable || leaving) return;
            leaving = true;
            exitReason = reason;
            StopAllCoroutines();
            host = null;
            if (!PhotonNetwork.InRoom)
            {
                ReturnToMenu();
                if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
            }
            else if (!PhotonNetwork.LeaveRoom(false)) PhotonNetwork.Disconnect();
        }

        public override void OnLeftRoom()
        {
            // PUN calls OnLeftRoom before OnDisconnected on a network timeout.
            if (leaving) ReturnToMenu();
        }

        private void ReturnToMenu()
        {
            StopAllCoroutines();
            reconnecting = peerAway = quickAttempt = checking = false;
            connection.Hide();
            table = null;
            host = null;
            guest = 0;
            entering = atTable = leaving = false;
            client.Reset();
            rooms.Clear();
            menu.SetBusy(false);
            if (account != null)
            {
                menu.Show(account, nickname);
                if (exitReason != null) menu.Notice(exitReason);
            }
            exitReason = null;
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            if (quitting || account == null) return;
            if (atTable && !leaving && client.Phase != Stage.Victory)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (!reconnecting)
                {
                    if (!checking && !background) graceUntil = now + GraceSeconds;
                    quickAttempt = true;
                }
                checking = false;
                nextAttempt = now + (reconnecting ? 3 : .25);
                reconnecting = true;
                host?.Pause(true);
                return;
            }
            exitReason = "Connection lost. Reconnecting…";
            ReturnToMenu();
            menu.Rooms(rooms);
            retryAt = Time.unscaledTime + 5;
        }

        private void Update()
        {
            if (account == null || leaving) return;
            if (!atTable)
            {
                menu.Tick();
                if (Time.unscaledTime >= retryAt && PhotonNetwork.NetworkClientState == ClientState.Disconnected)
                    Connect();
                return;
            }
            if (Paused)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (background) return;
                if (now >= graceUntil)
                {
                    Leave("The other diner could not reconnect.");
                    return;
                }
                int seconds = Mathf.CeilToInt((float)(graceUntil - now));
                if (checking && now >= checkUntil)
                {
                    if (PhotonNetwork.InRoom) PhotonNetwork.Disconnect();
                    return;
                }
                if (checking && now < checkUntil - 2) return;
                if (lastShown != seconds) connection.Show(reconnecting || checking, seconds);
                lastShown = seconds;
                if (reconnecting && now >= nextAttempt && PhotonNetwork.NetworkClientState == ClientState.Disconnected)
                {
                    nextAttempt = now + 3;
                    if (!quickAttempt || !PhotonNetwork.ReconnectAndRejoin()) Connect();
                    quickAttempt = false;
                }
                return;
            }
            if (client.Model != ModelState.Ready)
            {
                connection.ShowModel(client.Model);
                return;
            }
            connection.Hide();
            host?.Tick();
            client.Tick(PhotonNetwork.ServerTimestamp);
        }

        private void OnApplicationQuit() => quitting = true;

        private bool Send(int version, Intent intent, int value, string text)
        {
            if (!atTable || leaving || Paused ||
                (client.Model != ModelState.Ready && intent != Intent.RetryModel)) return false;
            if (host != null)
            {
                host.Handle(0, version, intent, value, text);
                return true;
            }
            return Raise(Command, new object[] { version, (int)intent, value, text }, owner);
        }

        private bool Raise(byte code, object payload, int actor)
        {
            if (leaving || actor == 0 || !PhotonNetwork.InRoom) return false;
            if (PhotonNetwork.RaiseEvent(code, payload, new RaiseEventOptions { TargetActors = new[] { actor } },
                SendOptions.SendReliable)) return true;
            if (!reconnecting) PhotonNetwork.Disconnect();
            return false;
        }

        private void Publish(int seat, SeatUpdate state)
        {
            if (seat == 0) client.Accept(state);
            else Raise(Snapshot, JsonUtility.ToJson(state), guest);
        }

        private void Deliver(int seat, int version, string text, bool sent)
        {
            if (seat == 0) client.Message(version, text, sent);
            else Raise(Line, new object[] { version, text, sent }, guest);
        }

        private void Indicate(int seat, int version, bool writing)
        {
            if (seat == 0) client.Indicate(version, writing);
            else Raise(Composing, new object[] { version, writing }, guest);
        }

        public void OnEvent(EventData evt)
        {
            if (!atTable || leaving || !PhotonNetwork.InRoom) return;
            if (checking && evt.Code == ResumeCheck && evt.Sender == PhotonNetwork.LocalPlayer.ActorNumber &&
                evt.CustomData is int id && id == checkId)
            {
                checking = false;
                ResumeState();
                Announce();
                return;
            }
            if (evt.Sender != Peer || evt.Sender == 0) return;
            if (evt.Code == Presence && evt.CustomData is bool away)
            {
                HoldPeer(away);
                return;
            }
            if (host != null)
            {
                if (evt.Code == Command && evt.Sender == guest && evt.CustomData is object[] data &&
                    data.Length == 4 && data[0] is int version && data[1] is int intent && data[2] is int value)
                    host.Handle(1, version, (Intent)intent, value, data[3] as string);
                return;
            }
            if (evt.Code == Snapshot && evt.CustomData is string json)
            {
                if (!client.AcceptRemote(json)) Leave("The dinner data is incomplete. Please try again.");
            }
            else if (evt.Code == Composing && evt.CustomData is object[] status && status.Length == 2 &&
                     status[0] is int phase && status[1] is bool writing)
                client.Indicate(phase, writing);
            else if (evt.Code == Line && evt.CustomData is object[] line && line.Length == 3 &&
                     line[0] is int epoch && line[1] is string text && text.Length <= 280 && line[2] is bool sent)
                client.Message(epoch, text, sent);
        }
    }
}
