using TMPro;
using UnityEngine;

public class HoopScore : MonoBehaviour
{
    const float k_Cooldown = 1f;
    const float k_MinFallSpeed = 0.3f;
    const float k_ShowTime = 1.5f;
    static readonly Color s_LabelColor = new Color(1f, 0.75f, 0.2f);

    int m_Score;
    float m_LastScore = -10f;
    TextMeshPro m_Label;
    AudioSource m_Audio;

    void OnTriggerEnter(Collider other)
    {
        if (!IsBallFallingThrough(other) || Time.time - m_LastScore < k_Cooldown)
            return;
        m_LastScore = Time.time;
        m_Score++;
        Debug.Log("[RA Room] Canasta: ¡canasta! (" + m_Score + ").");
        ShowFeedback();
    }

    static bool IsBallFallingThrough(Collider other)
    {
        if (other.isTrigger)
            return false;
        var body = other.attachedRigidbody;
        if (body == null || body.isKinematic || body.linearVelocity.y > -k_MinFallSpeed)
            return false;
        var placement = body.GetComponent<FurniturePlacement>();
        return placement != null && placement.Rule == PlacementRule.Free;
    }

    void ShowFeedback()
    {
        if (m_Label == null)
        {
            m_Label = RoomUtils.CreateLabel("Texto canasta", 1f, s_LabelColor, 0.2f, Color.black);
            m_Audio = RoomUtils.AddSound(m_Label.gameObject, CreateChime(), 1f);
        }
        m_Label.text = "¡Canasta!  " + m_Score;
        m_Label.gameObject.SetActive(true);
        m_Audio.Play();
    }

    void LateUpdate()
    {
        if (m_Label == null || !m_Label.gameObject.activeSelf)
            return;
        var elapsed = Time.time - m_LastScore;
        if (elapsed > k_ShowTime)
        {
            m_Label.gameObject.SetActive(false);
            return;
        }
        var position = transform.position + Vector3.up * (0.45f + elapsed * 0.1f);
        m_Label.transform.SetPositionAndRotation(position, RoomUtils.FacingCamera(position));
    }

    void OnDestroy()
    {
        if (m_Label != null)
            Destroy(m_Label.gameObject);
    }

    static AudioClip CreateChime()
    {
        const float note = 0.15f;
        return RoomUtils.CreateClip("Canasta", (int)(RoomUtils.SampleRate * note * 2f), t =>
        {
            var isSecondNote = t >= note;
            var local = isSecondNote ? t - note : t;
            var frequency = isSecondNote ? 1318.5f : 987.8f;
            return Mathf.Sin(2f * Mathf.PI * frequency * local) * Mathf.Exp(-local * 12f) * 0.5f;
        });
    }
}
