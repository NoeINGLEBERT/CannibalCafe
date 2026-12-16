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
        private const byte Command = 41, Snapshot = 42, Line = 43;
        private const string HostKey = "dinnerHost", ModeKey = "mode", Mode = "SpeedEating.v1";
        private readonly Dictionary<string, string> rooms = new();
        private DiningMenu menu;
        private DinnerClient client;
        private DinnerHost host;
        private OpenRouterChat relay;
        private string account, nickname;
        private bool entering, atTable, leaving, quitting;
        private int guest;
        private float retryAt;
        private string exitReason;

        internal void Initialize(DiningMenu menu, DinnerView view, OpenRouterChat relay)
        {
            this.menu = menu;
            this.relay = relay;
            client = new DinnerClient(view, () => Leave(null), Send);
        }

        public void Login(string id, string displayName)
        {
            account = id;
            nickname = displayName;
            menu.Show(id);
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
            if (PhotonNetwork.ConnectUsingSettings())
                PhotonNetwork.GameVersion = Mode;
            else menu.Notice("Unable to connect to the dining service.");
        }

        public override void OnConnectedToMaster()
        {
            if (account == null) { PhotonNetwork.Disconnect(); return; }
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
                    room.MaxPlayers == 2 && room.CustomProperties[ModeKey] as string == Mode &&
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
                    IsOpen = true,
                    IsVisible = true,
                    CustomRoomProperties = new Hashtable { [ModeKey] = Mode, [HostKey] = nickname },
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

        public override void OnJoinRoomFailed(short returnCode, string message) =>
            Failed("This dinner is no longer available.");

        public override void OnJoinedRoom()
        {
            entering = false;
            leaving = false;
            atTable = true;
            menu.SetBusy(false);
            menu.Hide();
            rooms.Clear();
            client.Reset();
            if (account == null || PhotonNetwork.CurrentRoom.CustomProperties[ModeKey] as string != Mode)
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
                host = new DinnerHost(this, relay, () => PhotonNetwork.ServerTimestamp, LockRoom, Publish, Deliver);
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
            if (!atTable || leaving || host == null || host.Phase != Stage.Lobby) return;
            guest = other.ActorNumber;
            host.UpdatePlayers(2);
        }

        private void LockRoom()
        {
            PhotonNetwork.CurrentRoom.IsOpen = false;
            PhotonNetwork.CurrentRoom.IsVisible = false;
        }

        public override void OnPlayerLeftRoom(Player other)
        {
            if (!atTable || leaving || client.Phase == Stage.Victory) return;
            guest = 0;
            if (host != null && host.Phase == Stage.Lobby) host.UpdatePlayers(1);
            else Leave("The other diner left the session.");
        }

        public override void OnMasterClientSwitched(Player newMasterClient)
        {
            // AI memories and hidden choices cannot be reconstructed by a replacement host.
            if (atTable && !leaving && host == null && client.Phase != Stage.Victory)
                Leave("The host left the session.");
        }

        private void Leave(string reason)
        {
            if (!atTable || leaving) return;
            leaving = true;
            exitReason = reason;
            StopAllCoroutines();
            host = null;
            if (!PhotonNetwork.LeaveRoom(false)) PhotonNetwork.Disconnect();
        }

        public override void OnLeftRoom() => ReturnToMenu();

        private void ReturnToMenu()
        {
            StopAllCoroutines();
            host = null;
            guest = 0;
            entering = atTable = leaving = false;
            client.Reset();
            rooms.Clear();
            menu.SetBusy(false);
            if (account != null)
            {
                menu.Show(account);
                if (exitReason != null) menu.Notice(exitReason);
            }
            exitReason = null;
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            if (quitting || account == null) return;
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
            host?.Tick();
            client.Tick(PhotonNetwork.ServerTimestamp);
        }

        private void OnApplicationQuit() => quitting = true;

        private bool Send(int version, Intent intent, int value, string text)
        {
            if (!atTable || leaving) return false;
            if (host != null)
            {
                host.Handle(0, version, intent, value, text);
                return true;
            }
            return Raise(Command, new object[] { version, (int)intent, value, text }, PhotonNetwork.MasterClient.ActorNumber);
        }

        private bool Raise(byte code, object payload, int actor)
        {
            if (leaving || actor == 0 || !PhotonNetwork.InRoom) return false;
            if (PhotonNetwork.RaiseEvent(code, payload, new RaiseEventOptions { TargetActors = new[] { actor } },
                SendOptions.SendReliable)) return true;
            Leave("Connection lost. Please join a new dinner.");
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

        public void OnEvent(EventData evt)
        {
            if (!atTable || leaving || !PhotonNetwork.InRoom) return;
            if (host != null)
            {
                if (evt.Code == Command && evt.Sender == guest && evt.CustomData is object[] data &&
                    data.Length == 4 && data[0] is int version && data[1] is int intent && data[2] is int value)
                    host.Handle(1, version, (Intent)intent, value, data[3] as string);
                return;
            }
            if (evt.Sender != PhotonNetwork.MasterClient.ActorNumber) return;
            if (evt.Code == Snapshot && evt.CustomData is string json)
            {
                if (!client.AcceptRemote(json)) Leave("The dinner data is incomplete. Please try again.");
            }
            else if (evt.Code == Line && evt.CustomData is object[] line && line.Length == 3 &&
                     line[0] is int epoch && line[1] is string text && text.Length <= 280 && line[2] is bool sent)
                client.Message(epoch, text, sent);
        }
    }
}
