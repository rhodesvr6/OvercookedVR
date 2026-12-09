using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Single player or a Relay-hosted kitchen with server-assigned player bodies.</summary>
[DefaultExecutionOrder(-10000)]
public sealed class KitchenSessionController : MonoBehaviour
{
    public const string StartSceneName = "StartScene";
    public const string KitchenSceneName = "OvercookedScene";
    public static KitchenSessionController Instance { get; private set; }
    public static bool IsGameplayRunning => Instance == null || Instance.GameplayStarted;
    public bool GameplayStarted { get; private set; }
    public enum PlayMode { Menu, SinglePlayer, Multiplayer }
    public PlayMode Mode { get; private set; }
    public bool IsBusy { get; private set; }
    public string Status { get; private set; } = "Choose how to play.";
    public string JoinCode => m_Session?.Code ?? string.Empty;
    public int PlayerCount => m_Session?.Players.Count ?? (Mode == PlayMode.SinglePlayer ? 1 : 0);
    public bool IsHost => m_Network != null && m_Network.IsHost;
    public event Action Changed;

    NetworkManager m_Network;
    ISession m_Session;
    bool m_Destroyed;
    bool m_Leaving;
    bool m_LoadingKitchen;
    float m_GameplayTimeScale = 1f;
    readonly System.Collections.Generic.HashSet<ulong> m_AvatarReservations = new System.Collections.Generic.HashSet<ulong>();

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        m_GameplayTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        StopGameplay();
        var network = new GameObject("Kitchen NetworkManager");
        network.SetActive(false);
        var transport = network.AddComponent<UnityTransport>();
        m_Network = network.AddComponent<NetworkManager>();
        m_Network.NetworkConfig = new NetworkConfig
        {
            ProtocolVersion = 3,
            NetworkTransport = transport,
            EnableSceneManagement = true,
            PlayerPrefab = Resources.Load<GameObject>("NetworkKitchenPlayer"),
            ConnectionApproval = true
        };
        network.SetActive(true);
        m_Network.ConnectionApprovalCallback = ApprovePlayer;
        m_Network.OnClientDisconnectCallback += OnDisconnected;
    }

    public void StartSinglePlayer()
    {
        if (IsBusy || Mode != PlayMode.Menu)
            return;
        Mode = PlayMode.SinglePlayer;
        BeginKitchenLoad();
    }

    public void EnterKitchen()
    {
        if (IsBusy || Mode == PlayMode.Menu)
            return;
        if (GameplayStarted)
            Changed?.Invoke();
        else if (Mode == PlayMode.SinglePlayer || IsHost)
            BeginKitchenLoad();
    }

    void BeginKitchenLoad()
    {
        IsBusy = true;
        m_LoadingKitchen = true;
        Status = "Loading kitchen...";
        Changed?.Invoke();
        try
        {
            if (Mode == PlayMode.Multiplayer)
            {
                var result = m_Network.SceneManager.LoadScene(KitchenSceneName, LoadSceneMode.Single);
                if (result != SceneEventProgressStatus.Started)
                    throw new InvalidOperationException("Kitchen scene load could not start: " + result);
            }
            else
                SceneManager.LoadSceneAsync(KitchenSceneName, LoadSceneMode.Single);
        }
        catch (Exception error)
        {
            IsBusy = false;
            m_LoadingKitchen = false;
            Status = error.Message;
            Changed?.Invoke();
            Debug.LogException(error, this);
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == KitchenSceneName)
            KitchenReplication.Create(scene, m_Network);

        if (scene.name == KitchenSceneName && Mode != PlayMode.Menu)
        {
            StartGameplay();
            if (m_LoadingKitchen)
            {
                m_LoadingKitchen = false;
                IsBusy = false;
            }
            Status = Mode == PlayMode.SinglePlayer ? "Single player" : "Connected to kitchen";
        }
        Changed?.Invoke();
    }

    void StartGameplay()
    {
        GameplayStarted = true;
        Time.timeScale = m_GameplayTimeScale;
    }

    void StopGameplay()
    {
        GameplayStarted = false;
        Time.timeScale = 0f;
    }

    public async Task ConnectAsync(bool host, string code = "")
    {
        if (IsBusy || Mode != PlayMode.Menu)
            return;
        code = code.Trim().ToUpperInvariant();
        if (!host && string.IsNullOrEmpty(code))
        {
            Status = "Enter the host's join code.";
            Changed?.Invoke();
            return;
        }
        IsBusy = true;
        Status = host ? "Creating kitchen..." : "Joining kitchen...";
        Changed?.Invoke();
        try
        {
            if (m_Network.NetworkConfig.PlayerPrefab == null)
                throw new InvalidOperationException("NetworkKitchenPlayer prefab is missing. Wait for the avatar prefab import to finish before entering Play mode.");
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // Separate identities for Editor, builds, and simultaneous test players.
                var options = new InitializationOptions().SetProfile("kitchen_" + Guid.NewGuid().ToString("N").Substring(0, 16));
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            var session = host
                ? await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions
                    { MaxPlayers = 4, IsPrivate = true }.WithRelayNetwork())
                : await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
            if (m_Destroyed)
            {
                await session.LeaveAsync();
                return;
            }
            m_Session = session;
            m_Session.Deleted += OnSessionEnded;
            m_Session.RemovedFromSession += OnSessionEnded;

            // Session membership can succeed before NGO finishes scene synchronization.
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!m_Network.IsConnectedClient && Time.realtimeSinceStartup < deadline && !m_Destroyed)
                await Task.Delay(100);
            if (m_Destroyed)
                return;
            if (!m_Network.IsConnectedClient)
                throw new TimeoutException("Kitchen connection timed out. Check the join code and internet connection.");
            Mode = PlayMode.Multiplayer;
            Status = host ? "Hosting kitchen" : "Connected to kitchen";
            // A late joiner may already have synchronized directly into the kitchen.
            if (SceneManager.GetActiveScene().name == KitchenSceneName)
                StartGameplay();
        }
        catch (Exception error)
        {
            await ClearSessionAsync();
            Status = "Could not connect. " + error.Message;
            Debug.LogException(error, this);
        }
        finally
        {
            IsBusy = false;
            if (!m_Destroyed)
                Changed?.Invoke();
        }
    }

    public async Task LeaveAsync()
    {
        if (IsBusy)
            return;
        StopGameplay();
        IsBusy = true;
        Changed?.Invoke();
        await ClearSessionAsync();
        Mode = PlayMode.Menu;
        if (SceneManager.GetActiveScene().name != StartSceneName)
        {
            var load = SceneManager.LoadSceneAsync(StartSceneName, LoadSceneMode.Single);
            while (load != null && !load.isDone && !m_Destroyed)
                await Task.Yield();
        }
        IsBusy = false;
        Status = "Choose how to play.";
        if (!m_Destroyed)
            Changed?.Invoke();
    }

    async Task ClearSessionAsync()
    {
        m_Leaving = true;
        var session = m_Session;
        m_Session = null;
        if (session != null)
        {
            session.Deleted -= OnSessionEnded;
            session.RemovedFromSession -= OnSessionEnded;
            try { await session.LeaveAsync(); }
            catch (Exception error) { Debug.LogWarning("Session cleanup: " + error.Message); }
        }
        if (m_Network != null && m_Network.IsListening)
            m_Network.Shutdown();
        while (m_Network != null && m_Network.ShutdownInProgress && !m_Destroyed)
            await Task.Delay(50);
        m_AvatarReservations.Clear();
        m_Leaving = false;
    }

    void OnDisconnected(ulong clientId)
    {
        m_AvatarReservations.Remove(clientId);
        if (!m_Leaving && Mode == PlayMode.Multiplayer && clientId == m_Network.LocalClientId)
            OnSessionEnded();
    }

    void ApprovePlayer(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        bool available = m_AvatarReservations.Contains(request.ClientNetworkId) || m_AvatarReservations.Count < 4;
        response.Approved = available;
        response.CreatePlayerObject = available;
        response.Pending = false;
        if (available)
            m_AvatarReservations.Add(request.ClientNetworkId);
        else
            response.Reason = "This kitchen already has four players.";
    }

    async void OnSessionEnded()
    {
        if (IsBusy || m_Destroyed || m_Leaving)
            return;
        await LeaveAsync();
        Status = "The multiplayer kitchen closed. Host or join another kitchen.";
        Changed?.Invoke();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            Time.timeScale = m_GameplayTimeScale;
            Instance = null;
        }
        m_Destroyed = true;
        if (m_Session != null)
        {
            m_Session.Deleted -= OnSessionEnded;
            m_Session.RemovedFromSession -= OnSessionEnded;
        }
        if (m_Network != null)
        {
            m_Network.OnClientDisconnectCallback -= OnDisconnected;
            m_Network.Shutdown();
            Destroy(m_Network.gameObject);
        }
    }
}
