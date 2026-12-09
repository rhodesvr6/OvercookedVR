using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Sample the held object every XR frame, independently of network pose updates.
internal sealed class KitchenThrowMotion
{
    const int SampleCount = 20;
    const float MinimumSampleInterval = 0.001f;
    readonly (double Time, Vector3 Linear, Vector3 Angular)[] m_Samples =
        new (double, Vector3, Vector3)[SampleCount];
    Pose m_PreviousPose;
    double m_PreviousTime;
    bool m_HasPreviousPose;
    int m_NextSample;
    int m_Count;

    internal void Reset()
    {
        m_HasPreviousPose = false;
        m_NextSample = 0;
        m_Count = 0;
    }

    internal void Sample(Transform target, double now)
    {
        var pose = new Pose(target.position, target.rotation);
        if (m_HasPreviousPose)
        {
            float elapsed = (float)(now - m_PreviousTime);
            if (elapsed < MinimumSampleInterval)
                return;

            Quaternion rotation = pose.rotation * Quaternion.Inverse(m_PreviousPose.rotation);
            rotation.ToAngleAxis(out float degrees, out Vector3 axis);
            float angle = Mathf.DeltaAngle(0f, degrees) * Mathf.Deg2Rad;
            Vector3 angular = Mathf.Approximately(angle, 0f) ? Vector3.zero : axis * (angle / elapsed);
            m_Samples[m_NextSample] = (now, (pose.position - m_PreviousPose.position) / elapsed, angular);
            m_NextSample = (m_NextSample + 1) % SampleCount;
            m_Count = Mathf.Min(m_Count + 1, SampleCount);
        }
        m_HasPreviousPose = true;
        m_PreviousPose = pose;
        m_PreviousTime = now;
    }

    internal (Vector3 Linear, Vector3 Angular) GetRelease(XRGrabInteractable grab, double now)
    {
        var linear = Vector3.zero;
        var angular = Vector3.zero;
        float totalWeight = 0f;
        float duration = Mathf.Max(MinimumSampleInterval, grab.throwSmoothingDuration);
        for (int i = 0; i < m_Count; i++)
        {
            var sample = m_Samples[(m_NextSample + SampleCount - 1 - i) % SampleCount];
            float age = (float)(now - sample.Time);
            if (age > duration)
                break;

            float weight = grab.throwSmoothingCurve.Evaluate(1f - age / duration);
            linear += sample.Linear * weight;
            angular += sample.Angular * weight;
            totalWeight += weight;
        }
        if (totalWeight <= 0f)
            return default;

        return (linear * (grab.throwVelocityScale / totalWeight),
            angular * (grab.throwAngularVelocityScale / totalWeight));
    }
}
