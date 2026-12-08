using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class CustomerOrders : MonoBehaviour
{
    const int OrderIntervalSeconds = 40;
    const int BaseOrderSeconds = 50;
    const int ReferenceScreenHeight = 900;
    const int PointsPerIngredient = 20;
    const int TipPoints = 10;
    const int MaxCombo = 4;

    static readonly (string Name, IngredientKind[] Ingredients)[] s_Menu =
    {
        ("Bun + Patty", new[] { IngredientKind.Bun, IngredientKind.CookedPatty }),
        ("Bun + Patty + Cheese", new[] { IngredientKind.Bun, IngredientKind.CookedPatty, IngredientKind.ChoppedCheese }),
        ("Bun + Patty + Tomato", new[] { IngredientKind.Bun, IngredientKind.CookedPatty, IngredientKind.SlicedTomato }),
        ("Bun + Patty + Cheese + Tomato", new[] { IngredientKind.Bun, IngredientKind.CookedPatty, IngredientKind.ChoppedCheese, IngredientKind.SlicedTomato })
    };

    [SerializeField] Font m_Font;

    readonly List<(int Recipe, int ExpiresAt)> m_Orders = new List<(int Recipe, int ExpiresAt)>();
    readonly StringBuilder m_OrderText = new StringBuilder();
    Canvas m_Canvas;
    RectTransform m_CanvasRect;
    Camera m_PlayerCamera;
    Text m_OrderList;
    Text m_ScoreDisplay;
    double m_StartedAt;
    int m_NextOrderSecond;
    int m_LastDisplayedSecond = -1;
    int m_Score;
    int m_ConsecutiveOrders;
    bool m_OrdersStarted;
    int ElapsedSeconds => (int)(Time.timeAsDouble - m_StartedAt);
    int ComboMultiplier => Mathf.Max(1, m_ConsecutiveOrders);

    void Awake()
    {
        m_Canvas = GetComponent<Canvas>();
        m_CanvasRect = (RectTransform)transform;
        m_OrderList = CreateHudLabel("Order List", TextAnchor.UpperLeft);
        m_ScoreDisplay = CreateHudLabel("Score Display", TextAnchor.UpperRight);
        RefreshScore();
    }

    Text CreateHudLabel(string name, TextAnchor alignment)
    {
        var label = new GameObject(name, typeof(RectTransform));
        label.transform.SetParent(transform, false);
        var rect = (RectTransform)label.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -20f);
        rect.sizeDelta = new Vector2(-48f, 180f);

        var text = label.AddComponent<Text>();
        text.font = m_Font != null ? m_Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 26;
        text.lineSpacing = 1.15f;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;

        var outline = label.AddComponent<Outline>();
        outline.effectColor = new Color(0.06f, 0.04f, 0.02f, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }

    void Update()
    {
        if (!KitchenSessionController.IsGameplayRunning)
            return;
        if (!m_OrdersStarted)
        {
            m_OrdersStarted = true;
            m_StartedAt = Time.timeAsDouble;
        }
        UpdateOrdersIfNeeded(ElapsedSeconds);
    }

    void UpdateOrdersIfNeeded(int elapsedSeconds)
    {
        if (elapsedSeconds == m_LastDisplayedSecond)
            return;

        m_LastDisplayedSecond = elapsedSeconds;
        bool missedOrder = m_Orders.RemoveAll(order => order.ExpiresAt <= elapsedSeconds) > 0;
        while (m_NextOrderSecond <= elapsedSeconds)
        {
            int recipe = Random.Range(0, s_Menu.Length);
            int expiresAt = m_NextOrderSecond + BaseOrderSeconds * s_Menu[recipe].Ingredients.Length / 2;
            if (expiresAt > elapsedSeconds)
                m_Orders.Add((recipe, expiresAt));
            else
                missedOrder = true;
            m_NextOrderSecond += OrderIntervalSeconds;
        }

        if (missedOrder)
        {
            m_ConsecutiveOrders = 0;
            RefreshScore();
        }
        RefreshOrderList(elapsedSeconds);
    }

    internal bool TryServe(List<IngredientKind> ingredients)
    {
        if (!KitchenSessionController.IsGameplayRunning)
            return false;
        int elapsedSeconds = ElapsedSeconds;
        UpdateOrdersIfNeeded(elapsedSeconds);
        for (int i = 0; i < m_Orders.Count; i++)
        {
            var order = m_Orders[i];
            if (!Matches(s_Menu[order.Recipe].Ingredients, ingredients))
                continue;

            m_Orders.RemoveAt(i);
            m_ConsecutiveOrders = i == 0 ? Mathf.Min(m_ConsecutiveOrders + 1, MaxCombo) : 0;
            m_Score += PointsPerIngredient * ingredients.Count + TipPoints * ComboMultiplier;
            RefreshScore();
            RefreshOrderList(elapsedSeconds);
            return true;
        }
        return false;
    }

    static bool Matches(IngredientKind[] recipe, List<IngredientKind> ingredients)
    {
        if (recipe.Length != ingredients.Count)
            return false;
        foreach (var ingredient in recipe)
            if (!ingredients.Contains(ingredient))
                return false;
        return true;
    }

    void RefreshScore()
    {
        m_ScoreDisplay.text = $"Score {m_Score}\nCombo <color=#FFDDA6>×{ComboMultiplier}</color>";
    }

    void RefreshOrderList(int elapsedSeconds)
    {
        m_OrderText.Clear();
        foreach (var order in m_Orders)
        {
            if (m_OrderText.Length > 0)
                m_OrderText.AppendLine();
            m_OrderText.Append(s_Menu[order.Recipe].Name).Append("   <color=#FFDDA6>")
                .Append(order.ExpiresAt - elapsedSeconds).Append("s</color>");
        }
        m_OrderList.text = m_OrderText.ToString();
    }

    void LateUpdate()
    {
        m_Canvas.enabled = KitchenSessionController.IsGameplayRunning;
        if (!m_Canvas.enabled)
            return;
        if (m_PlayerCamera == null || !m_PlayerCamera.isActiveAndEnabled)
            m_PlayerCamera = Camera.main;

        if (m_PlayerCamera != null && m_PlayerCamera.stereoEnabled)
        {
            PositionInHeadsetView(m_PlayerCamera);
        }
        else if (m_Canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.worldCamera = null;
            m_CanvasRect.localScale = Vector3.one;
            m_CanvasRect.localRotation = Quaternion.identity;
        }
    }

    void PositionInHeadsetView(Camera camera)
    {
        if (m_Canvas.renderMode != RenderMode.WorldSpace)
        {
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_CanvasRect.pivot = new Vector2(0f, 1f);
        }
        if (m_Canvas.worldCamera != camera)
            m_Canvas.worldCamera = camera;

        float depth = Mathf.Max(1.1f, camera.nearClipPlane + 0.1f);
        Vector3 top = camera.ViewportToWorldPoint(new Vector3(0f, 1f, depth));
        Vector3 bottom = camera.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
        Vector3 left = camera.ViewportToWorldPoint(new Vector3(0.13f, 0.88f, depth));
        Vector3 right = camera.ViewportToWorldPoint(new Vector3(0.87f, 0.88f, depth));
        float scale = Vector3.Distance(top, bottom) / ReferenceScreenHeight;
        m_CanvasRect.localScale = Vector3.one * scale;
        m_CanvasRect.sizeDelta = new Vector2(Vector3.Distance(left, right) / scale, 200f);
        m_CanvasRect.SetPositionAndRotation(left, camera.transform.rotation);
    }
}
