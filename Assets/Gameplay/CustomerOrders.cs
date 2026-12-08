using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class CustomerOrders : MonoBehaviour
{
    const int OrderIntervalSeconds = 40;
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
    double m_StartedAt;
    float m_TotalSeconds;
    float m_RemainingSeconds;
    bool m_IsRoundOver;
    int m_NextOrderSecond;
    int m_LastDisplayedSecond = -1;
    int m_Score;
    int m_ConsecutiveOrders;

    int ElapsedSeconds => (int)(Time.timeAsDouble - m_StartedAt);
    int ComboMultiplier => Mathf.Max(1, m_ConsecutiveOrders);
    public int FinalScore => m_Score;

    void Start()
    {
        m_StartedAt = Time.timeAsDouble;
        m_TotalSeconds = Mathf.Max(1f, m_RoundDurationMinutes * 60f);
        m_RemainingSeconds = m_TotalSeconds;

        if (m_EndGamePanel != null)
            m_EndGamePanel.SetActive(false);

        RefreshScore();
        RefreshTimer();
        RefreshOrderList(0);
    }

    void Update()
    {
        if (m_IsRoundOver)
            return;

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
    }

    void EndRound()
    {
        m_IsRoundOver = true;
        if (m_EndGamePanel != null)
            m_EndGamePanel.SetActive(true);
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
        if (m_IsRoundOver)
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
        if (m_ScoreDisplay != null)
            m_ScoreDisplay.text = $"Score: {m_Score}  |  Combo: x{ComboMultiplier}";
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
    }
}