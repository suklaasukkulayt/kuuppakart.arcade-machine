using UnityEngine;

namespace CityPeople
{
    [System.Serializable]
    public struct CrowdModel
    {
        public enum Motion { Male, Female, Dedicated }
        public GameObject prefab;
        public Motion motion;
        public bool keepPrefabMaterials;
    }

    [CreateAssetMenu(menuName = "City People/Character Set")]
    public sealed class CharacterSet : ScriptableObject
    {
        [Tooltip("Pedestrians are shuffled and used once each before repeating.")]
        public CrowdModel[] cast;

        [Header("Staff (in assignment order)")]
        public CrowdModel[] cafeStaff;
        public CrowdModel[] restaurantStaff;
        public CrowdModel[] constructionCrew;
    }
}
