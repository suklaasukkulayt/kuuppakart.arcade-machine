using System.Collections.Generic;
using CityPeople;
using UnityEngine;
using UnityEngine.AI;

namespace EuroCity
{
    public sealed class CityCrowd : MonoBehaviour
    {
        [Min(1)] public int population = 120;
        public int seed = 483;
        [Range(0, 1)] public float initialPauseFraction = 0.26f;
        [Range(0, 1)] public float northboundFraction = 0.5f;
        public bool showRoutes;
        public Transform street;
        [Tooltip("Optional for player builds. Leave empty to build navigation at startup. Editor Play always uses the current street.")]
        public NavMeshData bakedStreet;
        public RuntimeAnimatorController male;
        public RuntimeAnimatorController female;
        [Tooltip("Set this to MegaPack if City People Mega-Pack is installed.")]
        public CharacterSet characterSet;
        public Material[] palettes;

        readonly List<Pedestrian> people = new List<Pedestrian>();
        readonly List<ActivityArea> stops = new List<ActivityArea>();
        System.Random random;
        NavMeshDataInstance navigation;
        NavMeshData generatedStreet;

        internal float Range(float low, float high)
        {
            return Mathf.Lerp(low, high, (float)random.NextDouble());
        }

        internal bool Chance(float probability) => random.NextDouble() < probability;

        void Start()
        {
            var areas = ActiveAreas();
            enabled = false;
            if (!ValidateSet(areas)) return;

            NavMeshData data = bakedStreet;
            if (Application.isEditor || !data)
            {
                generatedStreet = StreetNavigation.Bake(street, areas);
                data = generatedStreet;
            }
            if (!data)
            {
                Debug.LogError("EuroCity: could not build street navigation. Check the paving and exclusions.", this);
                return;
            }
            navigation = NavMesh.AddNavMeshData(data);
            if (!navigation.valid)
            {
                Debug.LogError("EuroCity: failed to register street navigation.", this);
                return;
            }

            random = new System.Random(seed);
            foreach (ActivityArea area in areas)
            {
                area.reserved = 0;
                if (area.kind == ActivityArea.Kind.Pause) stops.Add(area);
                if (area.kind != ActivityArea.Kind.Work) continue;
                CrowdModel[] staff = area.StaffFrom(characterSet);
                for (int i = 0; i < area.capacity; i++)
                {
                    if (!TryAreaPoint(area, out Vector3 p))
                    {
                        Debug.LogError($"EuroCity: no room for staff in {area.name}. Check capacity and exclusions.", area);
                        return;
                    }
                    if (!Spawn(staff[i % staff.Length], p, area)) return;
                }
            }

            // Shuffle a full cast before repeating any model.
            var pool = (CrowdModel[])characterSet.cast.Clone();
            int remaining = 0;
            int pauses = Mathf.RoundToInt((population - people.Count) * initialPauseFraction);
            while (people.Count < population)
            {
                if (remaining == 0) remaining = pool.Length;
                int index = random.Next(remaining);
                CrowdModel model = pool[index];
                pool[index] = pool[--remaining];
                pool[remaining] = model;

                ActivityArea start = null;
                Vector3 point;
                if (pauses > 0 && TryStop(out start, out point))
                    pauses--;
                else if (!TryStreetPoint(out point))
                {
                    Debug.LogError($"EuroCity: placed {people.Count} of {population}. Check floor coverage or crowd density.", this);
                    return;
                }
                if (!Spawn(model, point, start)) return;
            }

            // Everyone is present before routes are assigned.
            foreach (Pedestrian person in people) person.Begin();
            enabled = true;
        }

        ActivityArea[] ActiveAreas()
        {
            return System.Array.FindAll(GetComponentsInChildren<ActivityArea>(), a => a.enabled);
        }

        static bool HasModels(CrowdModel[] models)
        {
            return models != null && models.Length > 0 && !System.Array.Exists(models, m => !m.prefab);
        }

        bool ValidateSet(ActivityArea[] areas)
        {
            if (!characterSet || !HasModels(characterSet.cast))
            {
                Debug.LogError("EuroCity: assign a Character Set with a nonempty cast and valid prefabs.", this);
                return false;
            }
            if (!street || !male || !female || palettes.Length == 0 || System.Array.Exists(palettes, p => !p))
            {
                Debug.LogError("EuroCity: check street, crowd controllers and palette references.", this);
                return false;
            }
            int workers = 0;
            foreach (ActivityArea a in areas)
            {
                if (a.size.x <= 0 || a.size.y <= 0 || a.staySeconds.x < 0 || a.staySeconds.y < a.staySeconds.x)
                {
                    Debug.LogError($"EuroCity: invalid area size or stay duration on {a.name}.", a);
                    return false;
                }
                if (a.kind != ActivityArea.Kind.Work) continue;
                if (!HasModels(a.StaffFrom(characterSet)))
                {
                    Debug.LogError($"EuroCity: check {a.staffRole} staff in {characterSet.name} for {a.name}.", a);
                    return false;
                }
                workers += a.capacity;
            }
            if (workers <= population) return true;
            Debug.LogError("EuroCity: staff count exceeds population.", this);
            return false;
        }

        bool Spawn(CrowdModel model, Vector3 position, ActivityArea area)
        {
            GameObject actor = Instantiate(model.prefab, position, Quaternion.identity, transform);
            // Disable the package's random playback and click collider before Start.
            if (actor.TryGetComponent(out global::CityPeople.CityPeople demo)) demo.enabled = false;
            if (!actor.TryGetComponent(out Animator animator) || !animator.avatar || !animator.avatar.isValid)
            {
                Debug.LogError($"EuroCity: invalid root Animator or Avatar on {model.prefab.name}.", actor);
                return false;
            }

            // Keep the seeded sequence identical even when the prefab keeps its colors.
            Material palette = palettes[random.Next(palettes.Length)];
            if (!model.keepPrefabMaterials)
            {
                foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    Material[] slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                        if (slots[i] && slots[i].name.StartsWith("people_pal", System.StringComparison.Ordinal))
                            slots[i] = palette;
                    renderer.sharedMaterials = slots;
                }
            }

            animator.applyRootMotion = false;
            if (model.motion == CrowdModel.Motion.Male) animator.runtimeAnimatorController = male;
            if (model.motion == CrowdModel.Motion.Female) animator.runtimeAnimatorController = female;
            bool dedicated = model.motion == CrowdModel.Motion.Dedicated;
            if (!animator.runtimeAnimatorController || !animator.HasState(0,
                Animator.StringToHash(dedicated ? "Base Layer.forward" : "Base Layer.Walk")))
            {
                Debug.LogError($"EuroCity: wrong motion profile for {model.prefab.name}.", actor);
                return false;
            }
            float forwardSpeed = 0;
            if (dedicated)
            {
                string controller = animator.runtimeAnimatorController.name;
                forwardSpeed = PedestrianAnimation.ForwardSpeed(controller);
                if (forwardSpeed <= 0)
                {
                    Debug.LogError($"EuroCity: no forward speed defined for {controller}.", actor);
                    return false;
                }
                if (controller == "wheelchair_man" || controller == "wheelchair_teen")
                {
                    if (!actor.AddComponent<WheelchairWheels>().Bind()) return false;
                }
            }
            var agent = actor.AddComponent<NavMeshAgent>();
            if (!agent.isOnNavMesh)
            {
                Debug.LogError($"EuroCity: {actor.name} could not bind to the street.", actor);
                return false;
            }
            people.Add(new Pedestrian(this, agent, animator, forwardSpeed, area));
            return true;
        }

        bool TryStreetPoint(out Vector3 point)
        {
            for (int i = 0; i < 80; i++)
            {
                Vector3 sample;
                if (Chance(0.14f))
                    sample = new Vector3(Range(-15, 15), 0, (Chance(0.5f) ? -6 : 86) + Range(-2, 2));
                else
                    sample = new Vector3(Range(-5.4f, 5.4f), 0, Range(4, 79));
                if (Sample(sample, out point) && Free(point)) return true;
            }
            point = default;
            return false;
        }

        internal bool TryStop(out ActivityArea chosen, out Vector3 point)
        {
            int first = random.Next(stops.Count);
            for (int i = 0; i < stops.Count; i++)
            {
                ActivityArea a = stops[(first + i) % stops.Count];
                if (a.reserved >= a.capacity) continue;
                if (!TryAreaPoint(a, out point)) continue;
                chosen = a;
                return true;
            }
            chosen = null;
            point = default;
            return false;
        }

        internal bool TryAreaPoint(ActivityArea area, out Vector3 point)
        {
            for (int i = 0; i < 24; i++)
            {
                Vector3 sample = area.Point(Range(-0.48f, 0.48f), Range(-0.48f, 0.48f));
                if (Sample(sample, out point) && area.Contains(point) && Free(point)) return true;
            }
            point = default;
            return false;
        }

        bool Free(Vector3 point)
        {
            foreach (var p in people)
                if ((p.Position - point).sqrMagnitude < 1.15f ||
                    (p.ReservedPoint - point).sqrMagnitude < 1.15f) return false;
            return true;
        }

        internal static bool Sample(Vector3 p, out Vector3 point)
        {
            bool found = NavMesh.SamplePosition(p, out NavMeshHit hit, 0.48f, 1);
            point = hit.position;
            return found;
        }

        void Update()
        {
            foreach (Pedestrian p in people) p.Tick(Time.deltaTime);
        }

        void OnDestroy()
        {
            if (navigation.valid) navigation.Remove();
            if (generatedStreet) Destroy(generatedStreet);
        }

#if UNITY_EDITOR
        [ContextMenu("Bake street for player build")]
        void BakeForBuild()
        {
            if (Application.isPlaying || !street) return;
            string directory = System.IO.Path.GetDirectoryName(gameObject.scene.path).Replace('\\', '/');
            string path = directory + "/" + gameObject.scene.name + "_Navigation.asset";
            var data = StreetNavigation.Bake(street, ActiveAreas());
            if (!data)
            {
                Debug.LogError("EuroCity: navigation bake failed.", this);
                return;
            }
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (existing)
            {
                UnityEditor.EditorUtility.CopySerialized(data, existing);
                UnityEditor.EditorUtility.SetDirty(existing);
                DestroyImmediate(data);
                bakedStreet = existing;
            }
            else
            {
                UnityEditor.AssetDatabase.CreateAsset(data, path);
                bakedStreet = data;
            }
            UnityEditor.AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("EuroCity: baked navigation. Save the scene before building.", this);
        }
#endif
    }
}
