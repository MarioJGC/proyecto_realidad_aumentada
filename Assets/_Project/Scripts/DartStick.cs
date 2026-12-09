using Oculus.Interaction;
using UnityEngine;

public class DartStick : MonoBehaviour
{
    const float k_MinStickSpeed = 1.2f;
    const float k_AlignSpeed = 1.5f;
    const float k_TipDepth = 0.025f;
    const float k_MinFacingBoard = 0.2f;

    Rigidbody m_Body;
    Grabbable m_Grabbable;
    Collider[] m_Colliders;
    Collider m_StuckIn;
    bool m_Frozen;
    float m_Length = 0.16f;

    bool IsFlying => !m_Frozen && m_Body != null && !m_Body.isKinematic;

    public void Init(float length) => m_Length = length;

    void Start()
    {
        m_Body = GetComponent<Rigidbody>();
        m_Grabbable = GetComponent<Grabbable>();
        m_Colliders = GetComponentsInChildren<Collider>(true);
        Freeze();
    }

    void LateUpdate()
    {
        if (m_Frozen && m_Grabbable != null && m_Grabbable.SelectingPointsCount > 0)
            Unfreeze();
    }

    void FixedUpdate()
    {
        if (!IsFlying)
            return;
        var velocity = m_Body.linearVelocity;
        if (velocity.sqrMagnitude > k_AlignSpeed * k_AlignSpeed)
            m_Body.MoveRotation(Quaternion.LookRotation(velocity));
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!IsFlying)
            return;
        var other = collision.collider;
        var board = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponentInChildren<DartBoard>() : null;
        if (board == null || collision.relativeVelocity.magnitude < k_MinStickSpeed || collision.contactCount == 0)
            return;

        var point = collision.GetContact(0).point;
        StickInto(board, other, point);
        board.Hit(point);
    }

    void StickInto(DartBoard board, Collider boardCollider, Vector3 point)
    {
        var intoBoard = -board.transform.forward;
        var forward = m_Body.linearVelocity.sqrMagnitude > 0.01f ? m_Body.linearVelocity.normalized : transform.forward;
        if (Vector3.Dot(forward, intoBoard) < k_MinFacingBoard)
            forward = intoBoard;

        var position = point - forward * (m_Length * 0.5f - k_TipDepth);
        Freeze();
        RoomUtils.SetPose(m_Body, position, Quaternion.LookRotation(forward));
        m_StuckIn = boardCollider;
        SetIgnoreCollision(boardCollider, true);
    }

    void Freeze()
    {
        if (m_Body == null)
            return;
        m_Frozen = true;
        RoomUtils.Stop(m_Body);
        m_Body.useGravity = false;
        m_Body.constraints = RigidbodyConstraints.FreezeAll;
    }

    void Unfreeze()
    {
        m_Frozen = false;
        m_Body.constraints = RigidbodyConstraints.None;
        m_Body.useGravity = true;
        if (m_StuckIn != null)
            SetIgnoreCollision(m_StuckIn, false);
        m_StuckIn = null;
    }

    void SetIgnoreCollision(Collider other, bool ignore)
    {
        foreach (var own in m_Colliders)
        {
            if (own != null && other != null)
                Physics.IgnoreCollision(own, other, ignore);
        }
    }
}
