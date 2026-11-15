using UnityEngine;

/// <summary>Creates and controls a small steam/smoke effect above a pan.</summary>
[DisallowMultipleComponent]
public class PanSmokeEffect : MonoBehaviour
{
    [SerializeField] Transform m_EmitPoint;
    ParticleSystem m_Particles;
    Material m_ParticleMaterial;

    void Awake()
    {
        var emitter = new GameObject("Patty Smoke");
        emitter.transform.SetParent(m_EmitPoint != null ? m_EmitPoint : transform, false);
        emitter.transform.localPosition = new Vector3(0f, 0.07f, 0f);
        m_Particles = emitter.AddComponent<ParticleSystem>();
        m_Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = m_Particles.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.09f, 0.17f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;

        var emission = m_Particles.emission;
        emission.rateOverTime = 7f;
        var shape = m_Particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.07f;
        var size = m_Particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));
        var color = m_Particles.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.2f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader != null)
        {
            m_ParticleMaterial = new Material(shader);
            var renderer = m_Particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = m_ParticleMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
        }
    }

    public void SetSmoke(bool emitting, bool burned)
    {
        if (m_Particles == null)
            return;
        var main = m_Particles.main;
        main.startColor = burned ? new Color(0.22f, 0.22f, 0.22f, 0.8f) :
            new Color(0.8f, 0.8f, 0.8f, 0.5f);
        var emission = m_Particles.emission;
        emission.rateOverTime = burned ? 13f : 7f;
        if (emitting && !m_Particles.isPlaying)
            m_Particles.Play();
        else if (!emitting && m_Particles.isPlaying)
            m_Particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void OnDestroy()
    {
        if (m_ParticleMaterial != null)
            Destroy(m_ParticleMaterial);
    }
}
