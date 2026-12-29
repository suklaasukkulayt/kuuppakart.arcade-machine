using UnityEngine;
namespace Certainity.Construction.SiteLayout
{
    public sealed class SurveyField : MonoBehaviour
    {
        public const float Step=.25f, Embed=.14f, Tolerance=.025f;
        public static readonly int[] From={0,1,2,3,0,1},To={1,2,3,0,2,3};
        public static readonly string[] Edges={"AB","BC","CD","DA","AC","BD"};
        public Transform[] stakes;
        public LineRenderer[] strings;
        public Transform toolKit;
        public float Measured(int i)=>Vector3.Distance(stakes[From[i]].localPosition,stakes[To[i]].localPosition);
        public float Target(FootprintPlan p,int i)=>p.Length(From[i],To[i]);
        public bool Matches(FootprintPlan p,int i)=>Mathf.Abs(Measured(i)-Target(p,i))<=Tolerance;
        public void Set(int i,Vector3 p){stakes[i].localPosition=p+Vector3.down*Embed;}
        public void Show(FootprintPlan p,int placed,bool diagonals)
        {
            for(int i=0;i<stakes.Length;i++)stakes[i].gameObject.SetActive(i<placed);
            for(int i=0;i<strings.Length;i++){
                int a=From[i],b=To[i];var line=strings[i];
                line.gameObject.SetActive(a<placed&&b<placed&&(i<4||diagonals));
                var lift=Vector3.up*(i<4?.41f:.19f);
                line.SetPosition(0,stakes[a].localPosition+lift);line.SetPosition(1,stakes[b].localPosition+lift);
            }
        }
        public bool Move(FootprintPlan p,int corner,int dx,int dz)
        {
            if(corner<1||corner>3||Mathf.Abs(dx)+Mathf.Abs(dz)!=1)return false;
            var point=stakes[corner].localPosition+Vector3.up*Embed+new Vector3(dx,0,dz)*Step;
            var offset=point-p.Corner(corner);
            if(Mathf.Abs(offset.x)>1.001f||Mathf.Abs(offset.z)>1.001f)return false;
            Set(corner,point);return true;
        }
    }
}
