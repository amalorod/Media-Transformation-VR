using UnityEngine;

public class PlushRoom : MonoBehaviour
{
    public Transform doorPoint;
    public Transform hidePoint;
    public Transform peekPoint;

    void OnDrawGizmos()
    {
        Draw(doorPoint, Color.yellow);
        Draw(hidePoint, Color.blue);
        Draw(peekPoint, Color.green);
        if (doorPoint != null && hidePoint != null)
            Gizmos.DrawLine(doorPoint.position, hidePoint.position);
    }

    void Draw(Transform point, Color color)
    {
        if (point == null) return;
        Gizmos.color = color;
        Gizmos.DrawSphere(point.position, 0.1f);
    }
}