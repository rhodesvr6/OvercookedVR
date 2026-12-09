using System;
using System.Collections;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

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
    internal KitchenRoundResult? RoundResult { get; private set; }
    internal bool ResultsOpen { get; private set; }
    internal bool ShowingTimeUp { get; private set; }
    internal bool CanReplay => ResultsOpen && !ShowingTimeUp && !IsBusy && !m_LoadingResults &&
        (Mode == PlayMode.SinglePlayer || IsHost);
    internal bool UseReplayPose { get; private set; }
    public event Action Changed;

    NetworkManager m_Network;
    ISession m_Session;
    bool m_Destroyed;
    bool m_Leaving;
    bool m_LoadingKitchen;
    bool m_LoadingResults;
    Pose? m_FinishPose;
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
            ProtocolVersion = 4,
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
        if (IsBusy || Mode == PlayMode.Menu || RoundResult.HasValue)
            return;
        if (GameplayStarted)
            Changed?.Invoke();
        else if (Mode == PlayMode.SinglePlayer || IsHost)
            BeginKitchenLoad();
    }

    internal void FinishRound(int delivered, int tips, int failed, int score)
    {
        if (RoundResult.HasValue || !GameplayStarted || Mode == PlayMode.Menu ||
            (Mode == PlayMode.Multiplayer && !IsHost))
            return;

        var result = new KitchenRoundResult
        {
            Complete = true, Delivered = delivered, Tips = tips, Failed = failed, Score = score
        };
        ReceiveRoundResult(result);
        if (IsHost)
            m_Network.LocalClient.PlayerObject.GetComponent<NetworkKitchenPlayer>().SetRoundResult(result);
        StartCoroutine(LoadResultsRoom());
    }

    internal void ReceiveRoundResult(KitchenRoundResult result)
    {
        if (!result.Complete || RoundResult.HasValue)
            return;

        RoundResult = result;
        CaptureFinishPose();
        StopGameplay();
        if (SceneManager.GetSceneByName(StartSceneName).isLoaded)
            OpenResults();
    }

    internal void CaptureFinishPose()
    {
        if (m_FinishPose.HasValue)
            return;
        var camera = Camera.main;
        if (camera == null || camera.gameObject.scene.name != KitchenSceneName)
            return;

        var view = camera.transform;
        m_FinishPose = new Pose(view.position, Quaternion.Euler(0f, view.eulerAngles.y, 0f));
    }

    IEnumerator LoadResultsRoom()
    {
        // Send the final result and let clients capture their local pose before leaving the kitchen.
        if (IsHost)
            yield return new WaitForSecondsRealtime(0.25f);
        if (!RoundResult.HasValue || m_Leaving)
            yield break;

        m_LoadingResults = true;
        try
        {
            if (Mode == PlayMode.Multiplayer)
            {
                m_Network.SceneManager.OnSceneEvent += OnResultsSceneEvent;
                var result = m_Network.SceneManager.LoadScene(StartSceneName, LoadSceneMode.Single);
                if (result != SceneEventProgressStatus.Started)
                    throw new InvalidOperationException("Results room could not load: " + result);
            }
            else if (SceneManager.LoadSceneAsync(StartSceneName, LoadSceneMode.Single) == null)
                throw new InvalidOperationException("Results room could not load.");
        }
        catch (Exception error)
        {
            FinishResultsLoad();
            Debug.LogException(error, this);
            OpenResults();
        }
    }

    void OnResultsSceneEvent(SceneEvent sceneEvent)
    {
        if (sceneEvent.SceneEventType == SceneEventType.LoadEventCompleted &&
            sceneEvent.SceneName == StartSceneName)
            FinishResultsLoad();
    }

    void FinishResultsLoad()
    {
        if (m_Network != null && m_Network.SceneManager != null)
            m_Network.SceneManager.OnSceneEvent -= OnResultsSceneEvent;
        m_LoadingResults = false;
        Changed?.Invoke();
    }

    void OpenResults()
    {
        if (ResultsOpen)
            return;
        ResultsOpen = true;
        ShowingTimeUp = true;
        Status = "";
        Changed?.Invoke();
        StartCoroutine(RevealReceipt());
    }

    IEnumerator RevealReceipt()
    {
        yield return new WaitForSecondsRealtime(2f);
        if (!ResultsOpen)
            yield break;
        ShowingTimeUp = false;
        Changed?.Invoke();
    }

    internal void Replay()
    {
        if (CanReplay)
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
            {
                if (SceneManager.LoadSceneAsync(KitchenSceneName, LoadSceneMode.Single) == null)
                    throw new InvalidOperationException("Kitchen scene could not load.");
            }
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
        if (scene.name == StartSceneName && RoundResult.HasValue)
        {
            if (Mode == PlayMode.SinglePlayer)
                m_LoadingResults = false;
            OpenResults();
            return;
        }

        if (scene.name == KitchenSceneName)
            KitchenReplication.Create(scene, m_Network);

        if (scene.name == KitchenSceneName && Mode != PlayMode.Menu)
        {
            ResultsOpen = false;
            ShowingTimeUp = false;
            if (IsHost && RoundResult.HasValue)
                m_Network.LocalClient.PlayerObject.GetComponent<NetworkKitchenPlayer>().SetRoundResult(default);
            RoundResult = null;
            UseReplayPose = m_FinishPose.HasValue;
            if (UseReplayPose)
            {
                StartCoroutine(RestoreFinishPose(scene, m_FinishPose.Value));
                m_FinishPose = null;
                return;
            }
            KitchenReady();
            return;
        }
        Changed?.Invoke();
    }

    IEnumerator RestoreFinishPose(Scene scene, Pose pose)
    {
        // The new rig needs its local tracked pose before we can move the headset to the saved floor position.
        yield return null;
        float deadline = Time.unscaledTime + 2f;
        var camera = Camera.main;
        while ((camera == null || camera.gameObject.scene != scene ||
            (XRSettings.isDeviceActive && !KitchenStartMenu.HasTrackedHeadPose(camera))) &&
            Time.unscaledTime < deadline)
        {
            yield return null;
            camera = Camera.main;
        }
        if (m_Leaving || !scene.isLoaded || SceneManager.GetActiveScene() != scene)
            yield break;

        var origin = camera != null && camera.gameObject.scene == scene
            ? camera.GetComponentInParent<XROrigin>() : null;
        UseReplayPose = origin != null && origin.Origin != null;
        if (UseReplayPose)
        {
            var rig = origin.Origin.transform;
            var view = camera.transform;
            float yaw = Mathf.DeltaAngle(view.eulerAngles.y, pose.rotation.eulerAngles.y);
            rig.RotateAround(view.position, Vector3.up, yaw);
            Vector3 offset = pose.position - view.position;
            rig.position += new Vector3(offset.x, 0f, offset.z);
        }
        KitchenReady();
    }

    void KitchenReady()
    {
        StartGameplay();
        if (m_LoadingKitchen)
        {
            m_LoadingKitchen = false;
            IsBusy = false;
        }
        Status = Mode == PlayMode.SinglePlayer ? "Single player" : "Connected to kitchen";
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
        RoundResult = null;
        ResultsOpen = false;
        ShowingTimeUp = false;
        m_FinishPose = null;
        UseReplayPose = false;
        FinishResultsLoad();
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
