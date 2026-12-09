using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class EndGameReceipt : MonoBehaviour
{
    [SerializeField] Text m_DeliveredText;
    [SerializeField] Text m_TipsText;
    [SerializeField] Text m_FailedText;
    [SerializeField] Text m_TotalText;
    [SerializeField] Button m_Replay;
    [SerializeField] Image[] m_StarImages;
    [SerializeField] Sprite m_YellowStar;
    [SerializeField] Sprite m_BlackStar;
    [SerializeField] int[] m_StarThresholds = { 60, 140, 220 };

    internal void Show(int delivered, int tips, int failed, int score, bool canReplay, UnityAction replay)
    {
        m_DeliveredText.text = $"{delivered} ({score - tips} pts)";
        m_TipsText.text = tips.ToString();
        m_FailedText.text = failed.ToString();
        m_TotalText.text = score.ToString();
        for (int i = 0; i < m_StarImages.Length && i < m_StarThresholds.Length; i++)
            m_StarImages[i].sprite = score >= m_StarThresholds[i] ? m_YellowStar : m_BlackStar;
        m_Replay.interactable = canReplay;
        m_Replay.onClick.AddListener(replay);
    }
}
