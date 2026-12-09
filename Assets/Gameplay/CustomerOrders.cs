using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class CustomerOrders : MonoBehaviour
{
    const int OrderIntervalSeconds = 40;
    const int BaseOrderSeconds = 50;
    const int BaseOrderPoints = 20;
    const int BaseTipPoints = 8;
    const int FailedOrderPenalty = 10;
    const int MaxCombo = 4;
    const int MaxActiveOrders = 6;
    const float MissedFlashDuration = 2f;

    static readonly Color s_EmptyBarColor = new Color(0.23f, 0.23f, 0.23f);   // Dark Gray
    static readonly Color s_TipBarColor = new Color(0.72f, 0.89f, 0.98f);     // Light Blue
    static readonly Color s_TipTextColor = new Color(0.17f, 0.42f, 0.56f);    // Teal Blue
    static readonly Color s_MissedBarColor = new Color(0.90f, 0.18f, 0.18f);  // Red

    static readonly Color s_GreenBar = new Color(0.35f, 0.78f, 0.15f);
    static readonly Color s_YellowBar = new Color(1f, 0.84f, 0f);
    static readonly Color s_OrangeBar = new Color(1f, 0.52f, 0.10f);
    static readonly Color s_RedBar = new Color(0.95f, 0.15f, 0.10f);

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
    [SerializeField] GameObject m_TimesUpUI;
    [SerializeField] GameObject m_EndGamePanel;

    [Header("Score & Tip UI")]
    [SerializeField] Text m_ScoreDisplay;
    [SerializeField] Image m_TipBarBackground;
    [SerializeField] Text m_TipBarText;
    [SerializeField] GameObject m_CoinFire;

    [Header("Wall Orders")]
    [SerializeField] Sprite[] m_RecipeSprites;
    [SerializeField] Image[] m_OrderSlots;
    [SerializeField] Image[] m_OrderTimerBars;

    readonly List<(int Recipe, float StartedAt, float ExpiresAt)> m_Orders = new List<(int, float, float)>();
    double m_StartedAt;
    float m_TotalSeconds;
    float m_RemainingSeconds;
    float m_MissedFlashTimer;
    bool m_IsRoundOver;
    int m_NextOrderSecond;
    int m_LastDisplayedSecond = -1;

    int m_Score;
    int m_ConsecutiveOrders;
    int m_OrdersDelivered;
    int m_TotalTips;
    int m_OrdersFailed;

    float ElapsedTime => (float)(Time.timeAsDouble - m_StartedAt);
    int ElapsedSeconds => (int)ElapsedTime;
    int ComboMultiplier => Mathf.Max(1, m_ConsecutiveOrders);

    public int FinalScore => m_Score;
    public int OrdersDelivered => m_OrdersDelivered;
    public int TotalTips => m_TotalTips;
    public int OrdersFailed => m_OrdersFailed;

    void Start()
    {
        Time.timeScale = 1f;
        m_StartedAt = Time.timeAsDouble;
        m_TotalSeconds = Mathf.Max(1f, m_RoundDurationMinutes * 60f);
        m_RemainingSeconds = m_TotalSeconds;

        if (m_TimesUpUI != null)
            m_TimesUpUI.SetActive(false);

        if (m_EndGamePanel != null)
            m_EndGamePanel.SetActive(false);

        RefreshScore();
        RefreshTimer();
        RefreshOrderList();
        RefreshOrderBars();
    }

    void Update()
    {
        if (m_IsRoundOver)
            return;

        if (m_MissedFlashTimer > 0f)
        {
            m_MissedFlashTimer -= Time.deltaTime;
            if (m_MissedFlashTimer <= 0f)
                RefreshScore();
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
        RefreshOrderBars();
    }

    void EndRound()
    {
        m_IsRoundOver = true;
        //Time.timeScale = 0f;
        StartCoroutine(ShowEndSequence());
    }

    IEnumerator ShowEndSequence()
    {
        if (m_TimesUpUI != null)
            m_TimesUpUI.SetActive(true);

        yield return new WaitForSecondsRealtime(2f);

        if (m_TimesUpUI != null)
            m_TimesUpUI.SetActive(false);

        if (m_EndGamePanel != null)
            m_EndGamePanel.SetActive(true);
    }

    void UpdateOrdersIfNeeded(int elapsedSeconds)
    {
        if (elapsedSeconds == m_LastDisplayedSecond)
            return;

        m_LastDisplayedSecond = elapsedSeconds;
        int expiredCount = m_Orders.RemoveAll(order => order.ExpiresAt <= elapsedSeconds);

        while (m_NextOrderSecond <= elapsedSeconds)
        {
            if (m_Orders.Count < MaxActiveOrders)
            {
                int recipe = Random.Range(0, s_Menu.Length);
                float duration = BaseOrderSeconds * s_Menu[recipe].Ingredients.Length / 2f;
                float expiresAt = m_NextOrderSecond + duration;
                if (expiresAt > elapsedSeconds)
                    m_Orders.Add((recipe, m_NextOrderSecond, expiresAt));
                else
                    expiredCount++;
            }
            m_NextOrderSecond += OrderIntervalSeconds;
        }

        if (expiredCount > 0)
        {
            m_OrdersFailed += expiredCount;
            m_Score = Mathf.Max(0, m_Score - (FailedOrderPenalty * expiredCount));
            m_ConsecutiveOrders = 0;
            m_MissedFlashTimer = MissedFlashDuration;
            RefreshScore();
        }
        RefreshOrderList();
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
            m_OrdersDelivered++;
            m_ConsecutiveOrders = i == 0 ? Mathf.Min(m_ConsecutiveOrders + 1, MaxCombo) : 1;

            int tipEarned = BaseTipPoints * ComboMultiplier;
            m_TotalTips += tipEarned;
            m_Score += BaseOrderPoints + tipEarned;
            m_MissedFlashTimer = 0f;

            RefreshScore();
            RefreshOrderList();
            RefreshOrderBars();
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
            m_ScoreDisplay.text = m_Score.ToString();

        if (m_CoinFire != null)
            m_CoinFire.SetActive(ComboMultiplier >= 2 && m_MissedFlashTimer <= 0f);

        if (m_TipBarBackground == null || m_TipBarText == null)
            return;

        if (m_MissedFlashTimer > 0f)
        {
            m_TipBarBackground.color = s_MissedBarColor;
            m_TipBarText.color = Color.white;
            m_TipBarText.text = $"MISSED -{FailedOrderPenalty}";
        }
        else if (ComboMultiplier >= 2)
        {
            m_TipBarBackground.color = s_TipBarColor;
            m_TipBarText.color = s_TipTextColor;
            m_TipBarText.text = $"TIP X {ComboMultiplier}";
        }
        else
        {
            m_TipBarBackground.color = s_EmptyBarColor;
            m_TipBarText.text = "";
        }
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
            m_TimerFillBar.color = GetBarColor(ratio);
        }
    }

    void RefreshOrderList()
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

    void RefreshOrderBars()
    {
        if (m_OrderTimerBars == null)
            return;

        float now = ElapsedTime;
        for (int i = 0; i < m_OrderTimerBars.Length; i++)
        {
            if (m_OrderTimerBars[i] == null || i >= m_Orders.Count)
                continue;

            var order = m_Orders[i];
            float duration = Mathf.Max(1f, order.ExpiresAt - order.StartedAt);
            float ratio = Mathf.Clamp01((order.ExpiresAt - now) / duration);
            m_OrderTimerBars[i].fillAmount = ratio;
            m_OrderTimerBars[i].color = GetBarColor(ratio);
        }
    }

    static Color GetBarColor(float ratio)
    {
        if (ratio > 0.6f) return s_GreenBar;
        if (ratio > 0.35f) return s_YellowBar;
        if (ratio > 0.15f) return s_OrangeBar;
        return s_RedBar;
    }
}