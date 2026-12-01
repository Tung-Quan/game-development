using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HelmetHustle
{
    public sealed class HustleConnection : MonoBehaviour
    {
        public static HustleConnection Instance { get; private set; }
        public string PlayerName { get; set; } = "Player";
        public string LocalPlayerId { get; private set; }
        public string Status { get; private set; } = "Solo practice, local connection, or online room.";
        public string RoomCode { get; private set; } = "";
        public bool Busy { get; private set; }
        public bool ConnectionLost { get; private set; }
        // This session is Solo Practice: one local player and an automatic round start.
        public bool Solo { get; private set; }
        const string HostLeftMessage = "The host left, the match ended";
        // Leave() reloads the scene and creates a new HustleConnection, so the message has to outlive this one.
        static string messageAfterReload;
        ISession session;
        bool autoStart, leaving, joined, returnToMenu;
        NetworkManager manager;
        void Awake()
        {
            Instance = this; manager = GetComponent<NetworkManager>(); Application.runInBackground = true;
            Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0;
            var args = Environment.GetCommandLineArgs();
            var profile = Array.IndexOf(args, "--hustle-profile");
            PlayerName = profile >= 0 && profile + 1 < args.Length ? args[profile + 1] : PlayerPrefs.GetString("HelmetHustle.Name", "Player");
            SelectProfile(PlayerName);
            // Set here rather than on the scene's transport, because the value has to come from HustleConfig.
            manager.GetComponent<UnityTransport>().DisconnectTimeoutMS = FindAnyObjectByType<HustleMatch>().config.disconnectTimeoutSeconds * 1000;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback += Approve;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            if (messageAfterReload != null) { Status = messageAfterReload; messageAfterReload = null; }
        }
        public void SelectProfile(string name)
        {
            PlayerName = string.IsNullOrWhiteSpace(name) ? "Player" : name.Trim().Substring(0, Math.Min(name.Trim().Length, 24));
            var key = "HelmetHustle.Profile." + PlayerName;
            LocalPlayerId = PlayerPrefs.GetString(key, "");
            if (!Guid.TryParseExact(LocalPlayerId, "N", out _)) { LocalPlayerId = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(key, LocalPlayerId); }
            PlayerPrefs.SetString("HelmetHustle.Name", PlayerName); PlayerPrefs.Save();
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var waiting = HustleMatch.Instance == null || !HustleMatch.Instance.IsSpawned || HustleMatch.Instance.Phase.Value == Domain.RoundPhase.Waiting;
            response.Approved = waiting && manager.ConnectedClientsIds.Count < 4;
            response.CreatePlayerObject = response.Approved;
            response.Position = HustlePlayer.SpawnPoint(request.ClientNetworkId);
            response.Rotation = Quaternion.identity;
            response.Reason = waiting ? "Room full (maximum four players)." : "Round already started. Join the next room.";
            response.Pending = false;
        }
        public void StartLocal(bool solo)
        {
            if (Busy || manager.IsListening) return;
            manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7777, "0.0.0.0");
            autoStart = solo;
            // Solo Practice has nobody to wait for, so it skips the ready rule.
            if (HustleMatch.Instance != null) HustleMatch.Instance.RequireReady = !solo;
            var started = manager.StartHost();
            Solo = solo && started;
            Status = started ? solo ? "Starting solo practice..." : "Local room ready on port 7777. Wait for players, then start." : "Could not start host. Port 7777 may be in use.";
        }
        public void JoinLocal(string address)
        {
            if (Busy || manager.IsListening) return;
            if (!System.Net.IPAddress.TryParse(address.Trim(), out _)) { Status = "Enter a valid IP address."; return; }
            manager.GetComponent<UnityTransport>().SetConnectionData(address.Trim(), 7777);
            Status = manager.StartClient() ? "Connecting to local room..." : "Could not start the client.";
        }
        async Task InitializeServices()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                // Unity allows at most 30 characters in a profile name; the id alone is 32.
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile("hh" + LocalPlayerId.Substring(0, 28)));
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
        public async void CreateOnline()
        {
            if (Busy || manager.IsListening) return;
            Busy = true; Status = "Creating online room...";
            try
            {
                await InitializeServices();
                session = await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { Name = "Helmet Hustle", MaxPlayers = 4, IsPrivate = true, Type = "helmet-hustle" }.WithRelayNetwork());
                RoomCode = session.Code; Status = "Room code: " + RoomCode + ". Wait for players, then start.";
            }
            catch (Exception e) { Status = "Online room unavailable: " + e.Message; if (manager.IsListening) manager.Shutdown(); }
            finally { Busy = false; }
        }
        public async void JoinOnline(string code)
        {
            if (Busy || manager.IsListening) return;
            Busy = true; Status = "Joining online room...";
            try
            {
                await InitializeServices();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant(), new JoinSessionOptions { Type = "helmet-hustle" });
                Status = "Connected. Waiting for the host to start.";
            }
            catch (Exception e) { Status = "Could not join: " + e.Message; if (manager.IsListening) manager.Shutdown(); }
            finally { Busy = false; }
        }
        public async void StartRound()
        {
            if (Busy || !manager.IsHost) return;
            HustleMatch.Instance?.StartRoundRpc();
            if (session is IHostSession host && HustleMatch.Instance != null && HustleMatch.Instance.Phase.Value == Domain.RoundPhase.Playing)
            {
                Busy = true;
                try { host.IsLocked = true; await host.SavePropertiesAsync(); }
                catch (Exception) { Status = "Round started. New connections are blocked by the host."; }
                finally { Busy = false; }
            }
        }
        void Update()
        {
            // Solo Practice waits until the player has seen or skipped Đại Ca's intro, so the round clock does not run under it.
            if (autoStart && HustleMatch.Instance != null && HustleMatch.Instance.Registered && (HustleUI.Instance == null || !HustleUI.Instance.HoldsAutoStart))
            { autoStart = false; HustleMatch.Instance.StartRoundRpc(); }
            // Done here, not in Disconnected, so the NetworkManager isn't shut down from inside its own callback.
            if (returnToMenu) { returnToMenu = false; Leave(); }
        }
        void Connected(ulong id)
        {
            if (id == manager.LocalClientId) joined = true;
        }
        void Disconnected(ulong id)
        {
            if (leaving || id != manager.LocalClientId || manager.IsServer) return;
            if (joined)
            {
                // A client cannot tell a host that quit from a lost link; both end the session for it (GDD 1.7).
                Status = messageAfterReload = HostLeftMessage;
                returnToMenu = true;
            }
            else
            {
                // The host refused this join, so show why instead of reporting a host that left.
                Status = string.IsNullOrEmpty(manager.DisconnectReason) ? "Could not join the room." : manager.DisconnectReason;
                ConnectionLost = true;
            }
            if (HustleUI.Instance != null) HustleUI.Instance.ShowConnectionError(Status);
        }
        public async void Leave()
        {
            if (leaving) return;
            leaving = true; Busy = true;
            try { if (session != null) await session.LeaveAsync(); }
            catch (Exception) { /* Shutdown and reload still release local objects if the service is unreachable. */ }
            if (manager != null && manager.IsListening) manager.Shutdown();
            // The transport is destroyed with this object below. Without this wait the disconnect is never
            // sent, and everyone else only finds out when the timeout runs out.
            while (manager != null && manager.ShutdownInProgress) await Task.Yield();
            var director = Blocks.Gameplay.Core.CoreDirector.GetInstance();
            if (director != null) Destroy(director.gameObject);
            var soundPool = GameObject.Find("SoundSystemSources");
            if (soundPool != null) Destroy(soundPool);
            Destroy(manager.gameObject);
            // Let deferred destruction finish before the replacement scene's singleton Awakes.
            await Task.Delay(100);
            SceneManager.LoadScene("CampusLevel1");
        }
        void OnDestroy()
        {
            if (manager != null) { manager.ConnectionApprovalCallback -= Approve; manager.OnClientConnectedCallback -= Connected; manager.OnClientDisconnectCallback -= Disconnected; }
            if (Instance == this) Instance = null;
        }
    }
}
