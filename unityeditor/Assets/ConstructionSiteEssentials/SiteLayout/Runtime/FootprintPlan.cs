using UnityEngine;
namespace Certainity.Construction.SiteLayout
{
    [CreateAssetMenu(menuName="Construction Site/Footprint plan")]
    public sealed class FootprintPlan : ScriptableObject
    {
        public string jobTitle;
        [Min(1)] public float width=4, depth=3;
        [TextArea] public string brief;
        public Vector3 Corner(int i)
        {
            return new Vector3((i==1||i==2?.5f:-.5f)*width,0,(i>=2?.5f:-.5f)*depth);
        }
        public float Length(int a,int b)=>Vector3.Distance(Corner(a),Corner(b));
    }
}
