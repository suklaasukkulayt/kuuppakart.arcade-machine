using UnityEngine;

public class PlayerWheelieVisual : MonoBehaviour
{
    private Player player;
    private Transform visual;
    private Vector3 pivotLocal;
    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;
    private bool ready;

    public void Initialize(Player targetPlayer, Transform visualRoot, Vector3 pivotInPlayerSpace)
    {
        player = targetPlayer;
        visual = visualRoot;
        pivotLocal = pivotInPlayerSpace;
        if (visual == null)
            return;
        baseLocalPosition = visual.localPosition;
        baseLocalRotation = visual.localRotation;
        ready = true;
    }

    private void LateUpdate()
    {
        if (!ready || visual == null || player == null)
            return;

        visual.localPosition = baseLocalPosition;
        visual.localRotation = baseLocalRotation;
        float pitch = player.WheeliePitchDegrees;
        if (pitch <= 0.01f)
            return;

        visual.RotateAround(player.transform.TransformPoint(pivotLocal), player.transform.right, -pitch);
    }
}