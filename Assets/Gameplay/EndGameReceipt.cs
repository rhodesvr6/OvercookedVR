using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class EndGameReceipt : MonoBehaviour
{
    [Header("References")]
    [SerializeField] CustomerOrders m_CustomerOrders;
    [SerializeField] Text m_DeliveredText;
    [SerializeField] Text m_TipsText;
    [SerializeField] Text m_FailedText;
    [SerializeField] Text m_TotalText;
    [SerializeField] NearFarInteractor[] m_Interactors;

    [Header("Stars")]
    [SerializeField] Image[] m_StarImages;
    [SerializeField] Sprite m_YellowStar;
    [SerializeField] Sprite m_BlackStar;
    [SerializeField] int[] m_StarThresholds = { 60, 140, 220 };

    void OnEnable()
    {
        if (m_Interactors != null)
        {
            foreach (var interactor in m_Interactors)
            {
                if (interactor != null)
                    interactor.enableFarCasting = true;
            }
        }

        if (m_CustomerOrders == null)
            return;

        int delivered = m_CustomerOrders.OrdersDelivered;
        int tips = m_CustomerOrders.TotalTips;
        int failed = m_CustomerOrders.OrdersFailed;
        int total = m_CustomerOrders.FinalScore;

        if (m_DeliveredText != null)
            m_DeliveredText.text = $"{delivered} x 20 = {delivered * 20}";
        if (m_TipsText != null)
            m_TipsText.text = tips.ToString();
        if (m_FailedText != null)
            m_FailedText.text = $"{failed} x 10 = {failed * 10}";
        if (m_TotalText != null)
            m_TotalText.text = total.ToString();

        for (int i = 0; i < m_StarImages.Length && i < m_StarThresholds.Length; i++)
        {
            if (m_StarImages[i] != null)
                m_StarImages[i].sprite = total >= m_StarThresholds[i] ? m_YellowStar : m_BlackStar;
        }
    }

    public void ReplayLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}