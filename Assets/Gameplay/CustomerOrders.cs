using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class CustomerOrders : MonoBehaviour
{
    const int OrderIntervalSeconds = 20;
    const int MinimumActiveOrders = 2;
    const int BaseOrderSeconds = 50;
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

    [Header("Round Timer")]
    [SerializeField] float m_RoundDurationMinutes = 3f;
    [SerializeField] Text m_TimerDisplay;
    [SerializeField] Image m_TimerFillBar;
    [SerializeField] GameObject m_EndGamePanel;

    [Header("Wall UI")]
    [SerializeField] Sprite[] m_RecipeSprites;
    [SerializeField] Image[] m_OrderSlots;
    [SerializeField] Text m_ScoreDisplay;

    readonly List<(int Recipe, int ExpiresAt)> m_Orders = new List<(int Recipe, int ExpiresAt)>();
    Image[] m_OrderProgressBars;
    double m_StartedAt;
    float m_TotalSeconds;
    float m_RemainingSeconds;
    bool m_IsRoundOver;
    int m_NextOrderSecond;
    int m_LastDisplayedSecond = -1;
    int m_Score;
    int m_OrdersDelivered;
    int m_Tips;
    int m_OrdersFailed;
    int m_ConsecutiveOrders;
    bool m_OrdersStarted;

    int ElapsedSeconds => (int)(Time.timeAsDouble - m_StartedAt);
    int ComboMultiplier => Mathf.Max(1, m_ConsecutiveOrders);
    int OrderCapacity => m_OrderSlots != null && m_OrderSlots.Length > 0
        ? m_OrderSlots.Length : MinimumActiveOrders;
    public int FinalScore => m_Score;

    void Start()
    {
        m_TotalSeconds = Mathf.Max(1f, m_RoundDurationMinutes * 60f);
        m_RemainingSeconds = m_TotalSeconds;
        CreateOrderProgressBars();

        if (m_EndGamePanel != null)
            m_EndGamePanel.SetActive(false);

        RefreshScore();
        RefreshTimer();
    }

    void Update()
    {
        if (KitchenReplication.IsReplica || !KitchenSessionController.IsGameplayRunning || m_IsRoundOver)
            return;

        if (!m_OrdersStarted)
        {
            m_OrdersStarted = true;
            m_StartedAt = Time.timeAsDouble;
            FillOpenOrders(0);
            m_NextOrderSecond = OrderIntervalSeconds;
            RefreshOrderList(0);
        }

        m_RemainingSeconds -= Time.deltaTime;
        if (m_RemainingSeconds <= 0f)
        {
            m_RemainingSeconds = 0f;
            RefreshTimer();
            EndRound();
            return;
        }

        RefreshTimer();
        UpdateOrdersIfNeeded(ElapsedSeconds);
        RefreshOrderProgress();
    }

    internal void PublishRound(NetworkKitchenPlayer player, ClientRpcParams recipients)
    {
        int elapsed = ElapsedSeconds;
        var orders = new int[m_Orders.Count * 2];
        for (int i = 0; i < m_Orders.Count; i++)
        {
            orders[i * 2] = m_Orders[i].Recipe;
            orders[i * 2 + 1] = m_Orders[i].ExpiresAt - elapsed;
        }
        player.KitchenOrdersClientRpc(m_RemainingSeconds, m_Score, m_IsRoundOver, orders, recipients);
    }

    internal void ApplyRound(float remaining, int score, bool roundOver, int[] orders)
    {
        m_RemainingSeconds = remaining;
        m_Score = score;
        m_IsRoundOver = roundOver;
        m_StartedAt = Time.timeAsDouble;
        m_Orders.Clear();
        for (int i = 0; i + 1 < orders.Length; i += 2)
            m_Orders.Add((orders[i], orders[i + 1]));
        if (m_EndGamePanel != null)
            m_EndGamePanel.SetActive(roundOver);
        RefreshScore();
        RefreshTimer();
        RefreshOrderList(0);
        RefreshOrderProgress();
    }

    void EndRound()
    {
        m_IsRoundOver = true;
        m_Orders.Clear();
        RefreshOrderList(ElapsedSeconds);
        var session = KitchenSessionController.Instance;
        if (session != null)
            session.FinishRound(m_OrdersDelivered, m_Tips, m_OrdersFailed, m_Score);
        if (m_EndGamePanel != null)
            m_EndGamePanel.SetActive(true);
    }

    void UpdateOrdersIfNeeded(int elapsedSeconds)
    {
        if (elapsedSeconds == m_LastDisplayedSecond)
            return;

        m_LastDisplayedSecond = elapsedSeconds;
        int missedOrders = m_Orders.RemoveAll(order => order.ExpiresAt <= elapsedSeconds);
        bool refilled = FillOpenOrders(elapsedSeconds);
        if (refilled || m_NextOrderSecond <= elapsedSeconds)
        {
            if (!refilled && m_Orders.Count < OrderCapacity)
                AddOrder(elapsedSeconds);
            m_NextOrderSecond = elapsedSeconds + OrderIntervalSeconds;
        }

        if (missedOrders > 0)
        {
            m_OrdersFailed += missedOrders;
            m_ConsecutiveOrders = 0;
            RefreshScore();
        }
        RefreshOrderList(elapsedSeconds);
    }

    internal bool TryServe(List<IngredientKind> ingredients)
    {
        if (!KitchenSessionController.IsGameplayRunning || m_IsRoundOver)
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
            int tip = TipPoints * ComboMultiplier;
            m_OrdersDelivered++;
            m_Tips += tip;
            m_Score += PointsPerIngredient * ingredients.Count + tip;
            if (FillOpenOrders(elapsedSeconds))
                m_NextOrderSecond = elapsedSeconds + OrderIntervalSeconds;
            RefreshScore();
            RefreshOrderList(elapsedSeconds);
            return true;
        }
        return false;
    }

    bool FillOpenOrders(int elapsedSeconds)
    {
        int minimum = Mathf.Min(MinimumActiveOrders, OrderCapacity);
        if (m_Orders.Count >= minimum)
            return false;

        while (m_Orders.Count < minimum)
            AddOrder(elapsedSeconds);
        return true;
    }

    void AddOrder(int elapsedSeconds)
    {
        int recipe = Random.Range(0, s_Menu.Length);
        int duration = BaseOrderSeconds * s_Menu[recipe].Ingredients.Length / 2;
        m_Orders.Add((recipe, elapsedSeconds + duration));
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
        if (m_ScoreDisplay != null)
            m_ScoreDisplay.text = $"Score\n{m_Score}";
    }

    void RefreshTimer()
    {
        if (m_TimerDisplay != null)
        {
            int totalSeconds = Mathf.CeilToInt(m_RemainingSeconds);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            m_TimerDisplay.text = $"{minutes:00}:{seconds:00}";
        }

        if (m_TimerFillBar != null)
        {
            float ratio = Mathf.Clamp01(m_RemainingSeconds / m_TotalSeconds);
            m_TimerFillBar.fillAmount = ratio;

            if (ratio > 0.5f)
                m_TimerFillBar.color = new Color(0.22f, 0.69f, 0f);      // Green
            else if (ratio > 0.25f)
                m_TimerFillBar.color = new Color(1f, 0.78f, 0f);         // Yellow
            else
                m_TimerFillBar.color = new Color(1f, 0.1f, 0.05f);       // Red
        }
    }

    void RefreshOrderList(int elapsedSeconds)
    {
        if (m_OrderSlots == null)
            return;

        for (int i = 0; i < m_OrderSlots.Length; i++)
        {
            if (m_OrderSlots[i] == null)
                continue;
            if (i < m_Orders.Count)
            {
                int recipeIndex = m_Orders[i].Recipe;
                m_OrderSlots[i].gameObject.SetActive(true);
                if (m_RecipeSprites != null && recipeIndex < m_RecipeSprites.Length)
                    m_OrderSlots[i].sprite = m_RecipeSprites[recipeIndex];
            }
            else
            {
                m_OrderSlots[i].gameObject.SetActive(false);
            }
        }
        RefreshOrderProgress();
    }

    void CreateOrderProgressBars()
    {
        if (m_OrderSlots == null)
            return;

        m_OrderProgressBars = new Image[m_OrderSlots.Length];
        for (int i = 0; i < m_OrderSlots.Length; i++)
        {
            if (m_OrderSlots[i] == null)
                continue;

            // Normalized anchors keep the bar inside the artwork's white header,
            // including on the non-uniformly scaled world-space canvas.
            var track = CreateBarImage("Order Time Track", m_OrderSlots[i].transform,
                new Vector2(0.21f, 0.91f), new Vector2(0.79f, 0.95f));
            track.color = new Color(0.85f, 0.85f, 0.85f);
            m_OrderProgressBars[i] = CreateBarImage("Order Time Remaining", track.transform,
                Vector2.zero, Vector2.one);
        }
    }

    static Image CreateBarImage(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var bar = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bar.layer = parent.gameObject.layer;
        bar.transform.SetParent(parent, false);
        var image = bar.GetComponent<Image>();
        image.raycastTarget = false;
        var rect = image.rectTransform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return image;
    }

    void RefreshOrderProgress()
    {
        if (m_OrderProgressBars == null)
            return;

        double elapsed = Time.timeAsDouble - m_StartedAt;
        for (int i = 0; i < m_OrderProgressBars.Length && i < m_Orders.Count; i++)
        {
            var bar = m_OrderProgressBars[i];
            if (bar == null)
                continue;

            var order = m_Orders[i];
            float duration = BaseOrderSeconds * s_Menu[order.Recipe].Ingredients.Length / 2f;
            float remaining = Mathf.Clamp01((float)(order.ExpiresAt - elapsed) / duration);
            // Resize a solid UI image rather than relying on a sprite's fill mode.
            bar.rectTransform.anchorMax = new Vector2(remaining, 1f);
            bar.color = remaining > 0.5f ? new Color(0.22f, 0.69f, 0f)
                : remaining > 0.25f ? new Color(1f, 0.78f, 0f)
                : new Color(1f, 0.1f, 0.05f);
        }
    }
}
