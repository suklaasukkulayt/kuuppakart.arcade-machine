using UnityEngine;

[DefaultExecutionOrder(1000)]
public class PlayerBasicCarColorApplier : MonoBehaviour
{
    [SerializeField] private CarDatabase carDatabase;

    private void Start()
    {
        string selectedId = PlayerPrefs.GetString(CarSelectionKeys.SelectedCarIdKey, string.Empty);
        CarAIInfo info = GetComponent<CarAIInfo>();
        if (info == null)
            info = gameObject.AddComponent<CarAIInfo>();
        if (carDatabase != null)
            info.carDefinition = carDatabase.FindById(selectedId);

        if (selectedId == "basic")
        {
            Color color = CarColorUtility.GetSelectedColor();
            CarColorUtility.Apply(gameObject, color);
            info.carColor = color;
            info.colorName = CarColorUtility.GetSelectedName();
            info.isBasicCar = true;
        }
        else
        {
            Transform visual = null;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name.Contains("Player Model"))
                {
                    visual = child;
                    break;
                }
            }
            Color color = CarColorUtility.GetMinimapColor(visual != null ? visual.gameObject : gameObject, info.carDefinition, Color.white);
            info.carColor = color;
            info.colorName = CarColorUtility.GetClosestName(color);
            info.isBasicCar = false;
        }
    }
}