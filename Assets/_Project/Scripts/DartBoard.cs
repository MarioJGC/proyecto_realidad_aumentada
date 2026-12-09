using TMPro;
using UnityEngine;

public class DartBoard : MonoBehaviour
{
    public const float Bullseye = 0.00635f;
    public const float OuterBull = 0.0159f;
    public const float TripleInner = 0.099f;
    public const float TripleOuter = 0.107f;
    public const float DoubleInner = 0.162f;
    public const float DoubleOuter = 0.170f;

    const float k_ShowTime = 2f;
    const float k_SectorAngle = 18f;
    static readonly int[] s_Sectors = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };
    static readonly Color s_ScoredColor = new Color(1f, 0.85f, 0.3f);
    static readonly Color s_MissedColor = new Color(0.85f, 0.85f, 0.85f);

    int m_Total;
    float m_LastHit = -10f;
    TextMeshPro m_Label;
    AudioSource m_Audio;

    public int Hit(Vector3 worldPoint)
    {
        var local = transform.InverseTransformPoint(worldPoint);
        var points = Score(local.x, local.y, out var description);
        m_Total += points;
        m_LastHit = Time.time;
        Debug.Log("[RA Room] Diana: " + description + " → " + points + " puntos (total " + m_Total + ").");

        var scored = points > 0;
        var headline = scored ? description + "  +" + points : "Fuera";
        Show(headline + "\nTotal " + m_Total, scored);
        return points;
    }

    static int Score(float x, float y, out string description)
    {
        var radius = Mathf.Sqrt(x * x + y * y);
        if (radius <= Bullseye)
        {
            description = "¡Diana!";
            return 50;
        }
        if (radius <= OuterBull)
        {
            description = "25";
            return 25;
        }
        if (radius > DoubleOuter)
        {
            description = "Fuera";
            return 0;
        }

        var sector = SectorAt(x, y);
        if (radius >= TripleInner && radius <= TripleOuter)
        {
            description = "Triple " + sector;
            return sector * 3;
        }
        if (radius >= DoubleInner)
        {
            description = "Doble " + sector;
            return sector * 2;
        }
        description = sector.ToString();
        return sector;
    }

    static int SectorAt(float x, float y)
    {
        var angle = Mathf.Atan2(-x, y) * Mathf.Rad2Deg;
        if (angle < 0f)
            angle += 360f;
        var index = Mathf.FloorToInt((angle + k_SectorAngle * 0.5f) / k_SectorAngle) % s_Sectors.Length;
        return s_Sectors[index];
    }

    void Show(string text, bool scored)
    {
        if (m_Label == null)
        {
            m_Label = RoomUtils.CreateLabel("Puntos diana", 0.7f, Color.white, 0.2f, Color.black);
            m_Audio = RoomUtils.AddSound(m_Label.gameObject, CreateThud(), 1f);
        }
        m_Label.text = text;
        m_Label.color = scored ? s_ScoredColor : s_MissedColor;
        m_Label.gameObject.SetActive(true);
        m_Audio.Play();
    }

    void LateUpdate()
    {
        if (m_Label == null || !m_Label.gameObject.activeSelf)
            return;
        if (Time.time - m_LastHit > k_ShowTime)
        {
            m_Label.gameObject.SetActive(false);
            return;
        }
        var position = transform.position + Vector3.up * 0.35f + transform.forward * 0.05f;
        m_Label.transform.SetPositionAndRotation(position, RoomUtils.FacingCamera(position));
    }

    void OnDestroy()
    {
        if (m_Label != null)
            Destroy(m_Label.gameObject);
    }

    static AudioClip CreateThud()
    {
        var random = new System.Random(7);
        return RoomUtils.CreateClip("Dardo", RoomUtils.SampleRate * 80 / 1000, t =>
        {
            var noise = (float)(random.NextDouble() * 2.0 - 1.0);
            return (noise * 0.5f + Mathf.Sin(2f * Mathf.PI * 180f * t)) * Mathf.Exp(-t * 60f) * 0.6f;
        });
    }
}
