using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Holds one raw patty and passes burner heat to it.</summary>
[DisallowMultipleComponent]
public class BeefPattyPan : MonoBehaviour
{
    [SerializeField] Transform m_PattyAnchor;
    [SerializeField] Collider m_LoadingZone;
    [SerializeField] PanSmokeEffect m_SmokeEffect;
    [SerializeField] AudioClip m_FryingClip;
    [SerializeField, Range(0f, 1f)] float m_FryingVolume = 0.7f;
    AudioSource m_FryingAudio;
    [Tooltip("Off by default. Burner gameplay calls SetOnHeatSource on enter/exit.")]
    [SerializeField] bool m_OnHeatSource;

    [Header("Overcook Fire")]
    [SerializeField] GameObject m_FirePrefab;
    [SerializeField] float m_BurnDelayAfterBurned = 5f;
    [SerializeField] AudioClip m_BurnAlarmClip;
    [SerializeField, Range(0f, 1f)] float m_BurnAlarmVolume = 0.8f;
    [SerializeField, Min(0f)] float m_WarningHeight = 0.65f;
    AudioSource m_BurnAlarmAudio;
    RectTransform m_BurnWarning;
    RawImage m_WarningImage;
    Texture2D m_WarningTexture;
    float m_LastAlarmTime = float.NegativeInfinity;

    public BeefPattyCooking Patty => m_Patty;
    public bool IsOccupied => m_Patty != null;
    public bool IsOnHeatSource => m_OnHeatSource || m_HeatSources.Count > 0;

    readonly HashSet<StoveHeatZone> m_HeatSources = new HashSet<StoveHeatZone>();
    BeefPattyCooking m_Patty;
    Rigidbody m_PanRb;
    Collider[] m_PanColliders;
    Collider[] m_PattyColliders;

    float m_FireTimer = 0f;
    bool m_HasIgnited = false;
    int m_ReplicaEffects;

    internal GameObject FirePrefab => m_FirePrefab;
    internal int ReplicaEffects
    {
        get
        {
            if (m_Patty == null || !IsOnHeatSource || m_HasIgnited)
                return 0;
            if (m_Patty.State != BeefPattyState.Burned)
                return 1;
            return 2 + Mathf.RoundToInt(100f * Mathf.Clamp01(m_FireTimer / Mathf.Max(0.01f, m_BurnDelayAfterBurned)));
        }
    }

    internal void ApplyReplicaEffects(int effects)
    {
        m_ReplicaEffects = effects;
        if (m_SmokeEffect != null)
            m_SmokeEffect.SetSmoke(effects != 0, effects >= 2);
    }

    void Awake()
    {
        m_PanRb = GetComponent<Rigidbody>();
        m_FryingAudio = gameObject.AddComponent<AudioSource>();
        m_FryingAudio.playOnAwake = false;
        m_FryingAudio.loop = true;
        m_FryingAudio.clip = m_FryingClip;
        m_FryingAudio.volume = m_FryingVolume;
        m_FryingAudio.spatialBlend = 1f;
        m_FryingAudio.dopplerLevel = 0f;
        m_FryingAudio.minDistance = 1.5f;
        m_FryingAudio.maxDistance = 12f;
        m_PanColliders = GetComponentsInChildren<Collider>();
        m_BurnAlarmAudio = gameObject.AddComponent<AudioSource>();
        m_BurnAlarmAudio.playOnAwake = false;
        m_BurnAlarmAudio.spatialBlend = 1f;
        m_BurnAlarmAudio.dopplerLevel = 0f;
        m_BurnAlarmAudio.minDistance = 3f;
        m_BurnAlarmAudio.priority = 64;
        m_BurnAlarmAudio.maxDistance = 15f;
    }

    // Stay also handles releasing a held ingredient while it is already over the pan.
    void OnTriggerStay(Collider other)
    {
        if (KitchenReplication.IsReplica || IsOccupied || m_PattyAnchor == null || m_LoadingZone == null ||
            !m_LoadingZone.enabled || !m_LoadingZone.bounds.Intersects(other.bounds))
            return;

        var patty = other.GetComponentInParent<BeefPattyCooking>();
        if (patty != null && patty.TryAttachToPan(m_PattyAnchor))
        {
            m_Patty = patty;
            m_FireTimer = 0f;
            m_HasIgnited = false;

            // Stop pan and patty colliders from fighting and launching into the air
            SetPattyCollisionIgnored(m_Patty, true);
            ZeroPanVelocity();

            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource);
        }
    }

    void Update()
    {
        if (KitchenReplication.IsReplica)
            return;
        bool isBurned = m_Patty != null && m_Patty.State == BeefPattyState.Burned;

        // Stop heating and smoking once ignited (and after extinguished) until the burnt patty is removed
        bool shouldHeat = isActiveAndEnabled && IsOnHeatSource && m_Patty != null && !m_HasIgnited;

        if (m_SmokeEffect != null)
            m_SmokeEffect.SetSmoke(shouldHeat, isBurned);

        if (m_Patty == null)
        {
            m_FireTimer = 0f;
            m_HasIgnited = false;
            return;
        }

        if (!m_Patty.transform.IsChildOf(transform))
        {
            SetPattyCollisionIgnored(m_Patty, false);
            m_Patty.SetReceivingHeat(false);
            m_Patty = null;
            m_PattyColliders = null;
            m_FireTimer = 0f;
            m_HasIgnited = false;
            return;
        }

        // Keeps Inspector changes useful when previewing heat in Play mode.
        m_HeatSources.RemoveWhere(source => source == null || !source.isActiveAndEnabled);
        m_Patty.SetReceivingHeat(shouldHeat);

        // Start fire countdown once the patty is already Burned and still on the heat.
        if (!m_HasIgnited && IsOnHeatSource && isBurned)
        {
            m_FireTimer += Time.deltaTime;
            if (m_FireTimer >= m_BurnDelayAfterBurned && m_FirePrefab != null)
            {
                m_HasIgnited = true;
                Vector3 pattyPosition = m_PattyAnchor != null ? m_PattyAnchor.position : transform.position;
                StoveHeatZone burner = FindClosestBurner(pattyPosition);
                Vector3 firePosition = burner != null ? burner.BurnerPosition : pattyPosition;
                KitchenReplication.Spawn(m_FirePrefab, firePosition, Quaternion.identity);
                if (burner != null)
                    FireSpreadManager.Instance?.StartSpreading(firePosition, burner.AisleDirection);
            }
        }
        else if (!IsOnHeatSource || !isBurned)
        {
            m_FireTimer = 0f;
        }
    }

    void LateUpdate()
    {
        bool frying = m_Patty != null && m_Patty.transform.IsChildOf(transform) &&
            m_Patty.IsReceivingHeat && IsOnHeatSource && !m_HasIgnited;
        if (KitchenReplication.IsReplica)
            frying = m_ReplicaEffects != 0;
        if (frying && m_FryingAudio.clip != null)
        {
            if (!m_FryingAudio.isPlaying)
                m_FryingAudio.Play();
        }
        else if (m_FryingAudio.isPlaying)
            m_FryingAudio.Stop();
        UpdateBurnWarning();
    }

    void UpdateBurnWarning()
    {
        bool warning = m_Patty != null && m_Patty.transform.IsChildOf(transform) &&
            m_Patty.State == BeefPattyState.Burned && IsOnHeatSource && !m_HasIgnited;
        if (KitchenReplication.IsReplica)
            warning = m_ReplicaEffects >= 2;
        if (!warning)
        {
            StopBurnWarning();
            return;
        }

        if (m_BurnWarning == null)
            CreateBurnWarning();
        m_BurnWarning.gameObject.SetActive(true);
        Vector3 position = m_PattyAnchor != null ? m_PattyAnchor.position : transform.position;
        StoveHeatZone burner = FindClosestBurner(position);
        position = (burner != null ? burner.BurnerPosition : position) + Vector3.up * m_WarningHeight;
        Camera camera = Camera.main;
        m_BurnWarning.SetPositionAndRotation(position, camera != null ? camera.transform.rotation : Quaternion.identity);

        float urgency = KitchenReplication.IsReplica ? Mathf.Clamp01((m_ReplicaEffects - 2) / 100f)
            : Mathf.Clamp01(m_FireTimer / Mathf.Max(0.01f, m_BurnDelayAfterBurned));
        float interval = Mathf.Lerp(1f, 0.22f, urgency);
        if (Time.time - m_LastAlarmTime >= interval)
        {
            m_LastAlarmTime = Time.time;
            if (m_BurnAlarmClip != null)
                m_BurnAlarmAudio.PlayOneShot(m_BurnAlarmClip, m_BurnAlarmVolume);
        }
        // Keep the sign visible, with a small pulse synchronized to each beep.
        float pulse = 1f + 0.12f * Mathf.Clamp01(1f - (Time.time - m_LastAlarmTime) / 0.15f);
        m_BurnWarning.localScale = Vector3.one * (0.0025f * pulse);
        m_WarningImage.color = Color.Lerp(Color.white, new Color(1f, 0.48f, 0.25f), urgency);
    }

    void CreateBurnWarning()
    {
        // Draw the symbol directly so it does not depend on font support for a warning glyph.
        const int size = 128;
        m_WarningTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        m_WarningTexture.name = "Burn Warning Triangle";
        m_WarningTexture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float halfWidth = (116f - y) * 0.52f;
            float distance = Mathf.Abs(x - 63.5f);
            if (y < 10 || y > 116 || distance > halfWidth)
                continue;
            bool border = y < 16 || distance > halfWidth - 5f;
            bool mark = (x >= 58 && x <= 69) && ((y >= 44 && y <= 81) || (y >= 26 && y <= 36));
            pixels[y * size + x] = border || mark ? new Color(0.08f, 0.06f, 0.02f) : new Color(1f, 0.82f, 0.08f);
        }
        m_WarningTexture.SetPixels(pixels);
        m_WarningTexture.Apply(false, true);
        var root = new GameObject("Stove Burn Warning", typeof(RectTransform), typeof(Canvas));
        m_BurnWarning = (RectTransform)root.transform;
        m_BurnWarning.sizeDelta = new Vector2(size, size);
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        m_WarningImage = root.AddComponent<RawImage>();
        m_WarningImage.texture = m_WarningTexture;
        m_WarningImage.raycastTarget = false;
    }

    void StopBurnWarning()
    {
        if (m_BurnWarning != null)
            m_BurnWarning.gameObject.SetActive(false);
        if (m_BurnAlarmAudio != null && m_BurnAlarmAudio.isPlaying)
            m_BurnAlarmAudio.Stop();
        m_LastAlarmTime = float.NegativeInfinity;
    }

    void OnDestroy()
    {
        if (m_BurnWarning != null)
            Destroy(m_BurnWarning.gameObject);
        if (m_WarningTexture != null)
            Destroy(m_WarningTexture);
    }

    StoveHeatZone FindClosestBurner(Vector3 pattyPosition)
    {
        StoveHeatZone closestBurner = null;
        float closestDistance = float.PositiveInfinity;
        foreach (StoveHeatZone source in m_HeatSources)
        {
            float distance = (source.BurnerPosition - pattyPosition).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestBurner = source;
            }
        }
        return closestBurner;
    }

    void SetPattyCollisionIgnored(BeefPattyCooking patty, bool ignore)
    {
        if (patty == null || m_PanColliders == null) return;

        if (ignore)
            m_PattyColliders = patty.GetComponentsInChildren<Collider>();

        if (m_PattyColliders == null) return;

        foreach (Collider panCol in m_PanColliders)
        {
            if (panCol == null || panCol.isTrigger) continue;
            foreach (Collider pattyCol in m_PattyColliders)
            {
                if (pattyCol == null || pattyCol.isTrigger) continue;
                Physics.IgnoreCollision(panCol, pattyCol, ignore);
            }
        }
    }

    void ZeroPanVelocity()
    {
        if (m_PanRb != null && !m_PanRb.isKinematic)
        {
            m_PanRb.linearVelocity = Vector3.zero;
            m_PanRb.angularVelocity = Vector3.zero;
        }
    }

    public void SetOnHeatSource(bool onHeatSource)
    {
        m_OnHeatSource = onHeatSource;
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource && !m_HasIgnited);
    }

    public void AddHeatSource(StoveHeatZone source)
    {
        if (source != null)
            m_HeatSources.Add(source);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource && !m_HasIgnited);
    }

    public void RemoveHeatSource(StoveHeatZone source)
    {
        m_HeatSources.Remove(source);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource && !m_HasIgnited);
    }

    void OnEnable()
    {
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(IsOnHeatSource && !m_HasIgnited);
    }

    void OnDisable()
    {
        StopBurnWarning();
        if (m_FryingAudio != null)
            m_FryingAudio.Stop();
        if (m_SmokeEffect != null)
            m_SmokeEffect.SetSmoke(false, false);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(false);
        m_FireTimer = 0f;
        m_HasIgnited = false;
    }
}
