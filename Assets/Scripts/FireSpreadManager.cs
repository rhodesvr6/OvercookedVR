using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FireSpreadManager : MonoBehaviour
{
    public static FireSpreadManager Instance { get; private set; }

    [Header("Spread Settings")]
    [SerializeField] List<GameObject> m_FireObjects = new List<GameObject>();
    [Min(0.5f)] [SerializeField] float m_SpreadInterval = 5f;

    Coroutine m_SpreadRoutine;

    void Awake()
    {
        Instance = this;
    }

    public void StartSpreading()
    {
        if (m_SpreadRoutine == null)
            m_SpreadRoutine = StartCoroutine(SpreadFireRoutine());
    }

    public void StopSpreading()
    {
        if (m_SpreadRoutine != null)
        {
            StopCoroutine(m_SpreadRoutine);
            m_SpreadRoutine = null;
        }
    }

    IEnumerator SpreadFireRoutine()
    {
        foreach (GameObject fire in m_FireObjects)
        {
            yield return new WaitForSeconds(m_SpreadInterval);

            if (fire != null)
                fire.SetActive(true);
        }
    }
}