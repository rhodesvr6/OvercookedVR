using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>Desktop and VR start menu for the kitchen connection milestone.</summary>
[RequireComponent(typeof(KitchenSessionController))]
public sealed class KitchenStartMenu : MonoBehaviour
{
    [SerializeField] EndGameReceipt m_ReceiptPrefab;
    [SerializeField] Sprite m_TimeUpSprite;

    KitchenSessionController m_Session;
    Canvas m_Canvas;
    RectTransform m_Panel;
    Text m_Status;
    InputField m_CodeInput;
    Font m_Font;
    string m_Code = "";
    bool m_MultiplayerPage;
    bool m_Visible = true;
    bool m_WorldSpace;
    bool m_LastMenuButton;
    Camera m_PlacedCamera;
    Camera m_PlacementCamera;
    int m_FirstTrackedFrame = -1;
    XRInputSubsystem m_TrackingSubsystem;
    bool m_TrackingOriginChanged;
    KitchenSessionController.PlayMode m_PreviousMode;
    readonly List<XRBaseInteractable> m_PausedInteractions = new List<XRBaseInteractable>();

    void Start()
    {
        m_Session = GetComponent<KitchenSessionController>();
        m_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        m_Canvas = new GameObject("Kitchen Start Menu", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TrackedDeviceGraphicRaycaster)).GetComponent<Canvas>();
        m_Canvas.transform.SetParent(transform, false);
        m_Canvas.sortingOrder = 100;
        ConfigureCanvas();
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("Kitchen UI EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
        m_Session.Changed += Refresh;
        PauseInteractions();
        Refresh();
    }

    void ConfigureCanvas()
    {
        m_WorldSpace = XRSettings.isDeviceActive;
        if (m_WorldSpace)
        {
            m_Canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)m_Canvas.transform;
            rect.sizeDelta = new Vector2(560, 810);
            rect.localScale = Vector3.one * 0.0015f;
        }
        else
        {
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = m_Canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 900);
            scaler.matchWidthOrHeight = 1f;
        }
        ResetPlacement();
    }

    void ResetPlacement()
    {
        m_PlacedCamera = null;
        m_PlacementCamera = null;
        m_FirstTrackedFrame = -1;
        m_Canvas.worldCamera = null;
        UpdateCanvasVisibility();
    }

    void UpdateCanvasVisibility() =>
        m_Canvas.gameObject.SetActive(m_Visible && (!m_WorldSpace || m_PlacedCamera != null));

    void LateUpdate()
    {
        if (!m_Visible || !m_WorldSpace || m_Canvas == null)
            return;

        var camera = Camera.main;
        bool inStartScene = camera != null && camera.gameObject.scene.name == KitchenSessionController.StartSceneName;
        if (inStartScene)
            ListenForTrackingOriginChanges();

        bool recentered = inStartScene && m_TrackingOriginChanged;
        if (!recentered && m_PlacedCamera != null && m_PlacedCamera == camera)
            return;
        if (recentered || m_PlacementCamera != camera)
        {
            m_TrackingOriginChanged = false;
            ResetPlacement();
            m_PlacementCamera = camera;
        }
        if (camera == null || !HasTrackedHeadPose(camera))
        {
            m_FirstTrackedFrame = -1;
            return;
        }
        // Allow the camera's pose driver to apply the first tracked pose before anchoring.
        if (m_FirstTrackedFrame < 0)
        {
            m_FirstTrackedFrame = Time.frameCount;
            return;
        }
        if (Time.frameCount == m_FirstTrackedFrame)
            return;

        var pose = GetMenuPose(camera, inStartScene);
        m_Canvas.transform.SetPositionAndRotation(pose.position, pose.rotation);
        m_Canvas.worldCamera = camera;
        m_PlacedCamera = camera;
        UpdateCanvasVisibility();
    }

    static Pose GetMenuPose(Camera camera, bool inStartScene)
    {
        const float menuDistance = 1.5f;
        var view = camera.transform;
        var xrOrigin = inStartScene ? camera.GetComponentInParent<XROrigin>() : null;
        if (xrOrigin != null && xrOrigin.Origin != null)
        {
            var origin = xrOrigin.Origin.transform;
            var facing = Quaternion.Euler(0f, origin.eulerAngles.y, 0f);
            var eyeHeightAtOrigin = new Vector3(origin.position.x, view.position.y, origin.position.z);
            return new Pose(eyeHeightAtOrigin + facing * (Vector3.forward * menuDistance), facing);
        }

        Vector3 forward = view.forward;
        Vector3 up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) < 0.98f ? Vector3.up : view.up;
        return new Pose(view.position + forward * menuDistance, Quaternion.LookRotation(forward, up));
    }

    void ListenForTrackingOriginChanges()
    {
        if (m_TrackingSubsystem != null && m_TrackingSubsystem.running)
            return;

        var subsystem = InputDevices.GetDeviceAtXRNode(XRNode.Head).subsystem;
        if (subsystem == m_TrackingSubsystem)
            return;

        if (m_TrackingSubsystem != null)
            m_TrackingSubsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
        m_TrackingSubsystem = subsystem;
        if (m_TrackingSubsystem != null)
            m_TrackingSubsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
    }

    // Multiple notifications for one recenter can be handled together during placement.
    void OnTrackingOriginUpdated(XRInputSubsystem _) => m_TrackingOriginChanged = true;

    internal static bool HasTrackedHeadPose(Camera camera)
    {
        const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
        if (camera.TryGetComponent<TrackedPoseDriver>(out var driver) &&
            driver.trackingStateInput.action is { enabled: true } action && action.controls.Count > 0)
            return ((InputTrackingState)action.ReadValue<int>() & required) == required;

        var headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!headset.isValid)
            return false;

        if (headset.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trackingState, out var tracking))
            return (tracking & required) == required;
        return headset.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked) && tracked;
    }

    void Update()
    {
        if (m_Canvas == null)
            return;
        if (m_WorldSpace != XRSettings.isDeviceActive)
        {
            ConfigureCanvas();
            if (m_Session.ResultsOpen)
                Refresh();
        }
        bool vrMenu = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand)
            .TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool pressed) && pressed;
        bool desktopMenu = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (!m_Session.RoundResult.HasValue && m_Session.Mode != KitchenSessionController.PlayMode.Menu &&
            (desktopMenu || (vrMenu && !m_LastMenuButton)))
        {
            m_Visible = !m_Visible;
            if (m_Visible && m_WorldSpace)
                ResetPlacement();
            else
                UpdateCanvasVisibility();
        }
        m_LastMenuButton = vrMenu;
        if (m_Status != null && !m_Session.ResultsOpen)
            m_Status.text = m_Session.Status + (m_Session.Mode == KitchenSessionController.PlayMode.Multiplayer
                ? $"\nJoin code: {m_Session.JoinCode}\nPlayers in session: {m_Session.PlayerCount}/4" : "");
    }

    void PauseInteractions()
    {
        foreach (var interaction in FindObjectsByType<XRBaseInteractable>(FindObjectsSortMode.None))
            if (interaction.enabled)
            {
                m_PausedInteractions.Add(interaction);
                interaction.enabled = false;
            }
    }

    void Refresh()
    {
        bool inMenu = m_Session.Mode == KitchenSessionController.PlayMode.Menu;
        if (inMenu && m_PreviousMode != KitchenSessionController.PlayMode.Menu)
        {
            m_MultiplayerPage = false;
            m_Code = "";
        }
        m_PreviousMode = m_Session.Mode;
        if (!m_Session.GameplayStarted && m_PausedInteractions.Count == 0)
            PauseInteractions();
        if (m_Session.GameplayStarted)
        {
            foreach (var interaction in m_PausedInteractions)
                if (interaction != null)
                    interaction.enabled = true;
            m_PausedInteractions.Clear();
        }
        if (m_Panel != null)
        {
            m_Panel.gameObject.SetActive(false);
            Destroy(m_Panel.gameObject);
        }
        if (m_Session.ResultsOpen && m_Session.RoundResult is { } result)
        {
            BuildResults(result);
            m_Visible = true;
            UpdateCanvasVisibility();
            if (!m_WorldSpace)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            return;
        }
        m_Panel = Rect("Panel", m_Canvas.transform, new Vector2(540, 790));
        m_Panel.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.09f, 0.13f, 0.98f);
        var layout = m_Panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 22, 22);
        layout.spacing = 10;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        Label("OVERCOOKED VR", 32, 50);
        m_Status = Label(m_Session.Status, 20, 105);
        m_CodeInput = null;
        if (!inMenu)
        {
            if (m_Session.GameplayStarted || m_Session.IsHost || m_Session.Mode == KitchenSessionController.PlayMode.SinglePlayer)
                Button(m_Session.GameplayStarted ? "Resume kitchen" : "Start kitchen", () =>
            {
                m_Session.EnterKitchen();
                if (m_Session.GameplayStarted)
                {
                    m_Visible = false;
                    UpdateCanvasVisibility();
                }
            });
            else
                Label("Waiting for the host to start the kitchen...", 22, 65);
            Button("Return to start menu", async () => await m_Session.LeaveAsync());
            Label("Open this menu with Esc or the left controller Menu button.", 18, 65);
        }
        else if (!m_MultiplayerPage)
        {
            Button("Single Player", () =>
            {
                m_Session.StartSinglePlayer();
            });
            Button("Multiplayer", () => { m_MultiplayerPage = true; Refresh(); });
        }
        else
        {
            Button("Host kitchen", async () => await m_Session.ConnectAsync(true));
            BuildCodeInput();
            Button("Join kitchen", async () => await m_Session.ConnectAsync(false, m_Code));
            BuildKeypad();
            Button("Back", () => { m_MultiplayerPage = false; Refresh(); });
        }
        foreach (var selectable in m_Panel.GetComponentsInChildren<Selectable>())
            selectable.interactable = !m_Session.IsBusy;
        if (inMenu && !m_WorldSpace)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        bool opening = !m_Visible && !m_Session.GameplayStarted;
        m_Visible = !m_Session.GameplayStarted;
        if (opening && m_WorldSpace)
            ResetPlacement();
        else
            UpdateCanvasVisibility();
    }

    void BuildResults(KitchenRoundResult result)
    {
        m_Status = null;
        m_CodeInput = null;
        if (m_Session.ShowingTimeUp)
        {
            m_Panel = Rect("Time's Up", m_Canvas.transform, new Vector2(500, 500));
            var image = m_Panel.gameObject.AddComponent<Image>();
            image.sprite = m_TimeUpSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        else
        {
            var receipt = Instantiate(m_ReceiptPrefab, m_Canvas.transform, false);
            m_Panel = (RectTransform)receipt.transform;
            receipt.Show(result.Delivered, result.Tips, result.Failed, result.Score,
                m_Session.CanReplay, m_Session.Replay);
            string status = m_Session.Status;
            if (string.IsNullOrEmpty(status) && !m_Session.IsHost &&
                m_Session.Mode == KitchenSessionController.PlayMode.Multiplayer)
                status = "Waiting for the host to replay";
            if (!string.IsNullOrEmpty(status))
            {
                var footer = Rect("Replay Status", m_Panel, new Vector2(260, 48));
                footer.anchoredPosition = new Vector2(182, -146);
                TextChild(footer, status, 16).color = Color.black;
            }
        }
        m_Panel.localScale = Vector3.one * (m_WorldSpace ? 1.8f : 1f);
    }

    void BuildCodeInput()
    {
        var rect = Rect("Join Code", m_Panel, new Vector2(0, 45));
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 45;
        rect.gameObject.AddComponent<Image>().color = new Color(0.17f, 0.21f, 0.27f);
        m_CodeInput = rect.gameObject.AddComponent<InputField>();
        var text = TextChild(rect, "Enter join code", 23);
        m_CodeInput.textComponent = text;
        m_CodeInput.characterLimit = 12;
        m_CodeInput.text = m_Code;
        m_CodeInput.onValueChanged.AddListener(value => m_Code = value.Trim().ToUpperInvariant());
    }

    void BuildKeypad()
    {
        // A controller-accessible keypad avoids requiring a headset system keyboard.
        const string keys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        for (int row = 0; row < 4; row++)
        {
            var rect = Rect("Code keys", m_Panel, new Vector2(0, 36));
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 4;
            for (int col = 0; col < 9; col++)
            {
                string key = keys[row * 9 + col].ToString();
                Button(key, () =>
                {
                    if (m_Code.Length < 12)
                        m_CodeInput.text = m_Code + key;
                }, rect, 36);
            }
        }
        Button("Delete last character", () =>
        {
            if (m_Code.Length > 0)
                m_CodeInput.text = m_Code.Substring(0, m_Code.Length - 1);
        }, null, 36);
    }

    static RectTransform Rect(string name, Transform parent, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    Text TextChild(RectTransform parent, string value, int size)
    {
        var rect = Rect("Text", parent, Vector2.zero);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(8, 0);
        rect.offsetMax = new Vector2(-8, 0);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = m_Font;
        text.fontSize = size;
        text.text = value;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    Text Label(string value, int fontSize, float height)
    {
        var rect = Rect("Label", m_Panel, new Vector2(0, height));
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return TextChild(rect, value, fontSize);
    }

    void Button(string title, UnityEngine.Events.UnityAction action, Transform parent = null, float height = 48)
    {
        var rect = Rect(title, parent != null ? parent : m_Panel, new Vector2(0, height));
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.15f, 0.43f, 0.42f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        TextChild(rect, title, 22);
    }

    void OnDestroy()
    {
        if (m_TrackingSubsystem != null)
            m_TrackingSubsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
        if (m_Session != null)
            m_Session.Changed -= Refresh;
    }
}
