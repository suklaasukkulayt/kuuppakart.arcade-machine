using UnityEngine;

namespace EuroCity
{
    public sealed class WheelchairWheels : MonoBehaviour
    {
        // Both rigs have identity wheel rotations, local X axles and hubs at ground + radius.
        const float Radius = 0.298453f;
        const float HalfTrack = 0.24f;
        Transform left, right;
        Vector3 lastPosition, lastForward;
        float leftAngle, rightAngle;

        internal bool Bind()
        {
            left = transform.Find("rig_CharRoot/rig_wheelL");
            right = transform.Find("rig_CharRoot/rig_wheelR");
            if (left && right) return true;

            Debug.LogError($"EuroCity: missing rig_wheelL or rig_wheelR under {name}/rig_CharRoot.", this);
            enabled = false;
            return false;
        }

        // Apply after the Animator has written the pose. Ignore the initial spawn heading.
        void LateUpdate()
        {
            Vector3 forward = transform.forward;
            Vector3 position = transform.position;
            if (lastForward != Vector3.zero)
            {
                float travel = Vector3.Dot(position - lastPosition, (lastForward + forward).normalized);
                float yaw = Vector3.SignedAngle(lastForward, forward, Vector3.up) * Mathf.Deg2Rad;
                float bend = yaw * HalfTrack;
                leftAngle = (leftAngle + (travel + bend) / Radius * Mathf.Rad2Deg) % 360f;
                rightAngle = (rightAngle + (travel - bend) / Radius * Mathf.Rad2Deg) % 360f;
            }
            left.localRotation = Quaternion.AngleAxis(leftAngle, Vector3.right);
            right.localRotation = Quaternion.AngleAxis(rightAngle, Vector3.right);
            lastPosition = position;
            lastForward = forward;
        }
    }
}
