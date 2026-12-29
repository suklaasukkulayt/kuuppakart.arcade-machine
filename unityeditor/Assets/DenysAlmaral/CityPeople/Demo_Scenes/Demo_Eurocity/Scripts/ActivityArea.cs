using CityPeople;
using UnityEngine;

namespace EuroCity
{
    public sealed class ActivityArea : MonoBehaviour
    {
        public enum Kind { Pause, Work, Exclude }
        public enum StaffRole { Cafe, Restaurant, Construction }

        public Kind kind;
        public Vector2 size = new Vector2(4, 3);
        [Min(1)] public int capacity = 3;
        public Vector2 staySeconds = new Vector2(5, 16);
        [Tooltip("Work areas only. Selects a staff list from the active character set.")]
        public StaffRole staffRole;

        internal int reserved;

        internal CrowdModel[] StaffFrom(CharacterSet set)
        {
            switch (staffRole)
            {
                case StaffRole.Cafe: return set.cafeStaff;
                case StaffRole.Restaurant: return set.restaurantStaff;
                case StaffRole.Construction: return set.constructionCrew;
                default: return null;
            }
        }

        internal Vector3 Point(float x, float z)
        {
            return transform.TransformPoint(x * size.x, 0, z * size.y);
        }

        internal bool Contains(Vector3 point)
        {
            Vector3 p = transform.InverseTransformPoint(point);
            return Mathf.Abs(p.x) <= size.x * 0.5f && Mathf.Abs(p.z) <= size.y * 0.5f;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = kind == Kind.Exclude ? Color.red :
                kind == Kind.Work ? Color.yellow : Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * 0.08f, new Vector3(size.x, 0.16f, size.y));
            Gizmos.DrawRay(Vector3.up * 0.08f, Vector3.forward * 0.7f);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
