using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EuroCity
{
    // The set is flat. Only paving contributes floor. Project the blocking
    // colliders down to street level so seats and bicycle frames also cut holes.
    internal static class StreetNavigation
    {
        public static NavMeshData Bake(Transform street, ActivityArea[] areas)
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            int paving = 0;
            foreach (Collider collider in street.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger) continue;
                Bounds bounds = collider.bounds;
                if (bounds.min.y > 1.8f) continue;

                // Ground tiles have their top at Y=0. Skip foundations and flush grates.
                if (bounds.max.y < 0.04f)
                {
                    if (bounds.max.y < -0.001f || bounds.size.x < 3f || bounds.size.z < 3f)
                        continue;
                    sources.Add(Box(bounds.center, Quaternion.identity, bounds.size, 0));
                    paving++;
                    continue;
                }

                if (collider is BoxCollider box)
                {
                    Transform t = box.transform;
                    Vector3 size = Vector3.Scale(box.size, t.lossyScale);
                    Block(sources, t.TransformPoint(box.center), t.eulerAngles.y,
                        Mathf.Abs(size.x), Mathf.Abs(size.z));
                }
                else
                {
                    Block(sources, bounds.center, 0, bounds.size.x, bounds.size.z);
                }
            }

            foreach (ActivityArea area in areas)
            {
                if (area.kind != ActivityArea.Kind.Exclude) continue;
                Vector3 scale = area.transform.lossyScale;
                Block(sources, area.transform.position, area.transform.eulerAngles.y,
                    area.size.x * Mathf.Abs(scale.x), area.size.y * Mathf.Abs(scale.z));
            }

            if (paving == 0)
            {
                Debug.LogError("EuroCity: no street paving found under the assigned street.", street);
                return null;
            }

            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.30f;
            settings.agentHeight = 1.8f;
            settings.agentClimb = 0.15f;
            settings.agentSlope = 30f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.075f;
            var volume = new Bounds(new Vector3(0, 1, 40), new Vector3(42, 5, 110));
            return NavMeshBuilder.BuildNavMeshData(settings, sources, volume,
                Vector3.zero, Quaternion.identity);
        }

        static void Block(List<NavMeshBuildSource> sources, Vector3 center,
            float yaw, float width, float depth)
        {
            center.y = 1f;
            sources.Add(Box(center, Quaternion.Euler(0, yaw, 0), new Vector3(width, 3, depth), 1));
        }

        static NavMeshBuildSource Box(Vector3 center, Quaternion rotation, Vector3 size, int area)
        {
            return new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = Matrix4x4.TRS(center, rotation, Vector3.one),
                size = size,
                area = area
            };
        }
    }
}
