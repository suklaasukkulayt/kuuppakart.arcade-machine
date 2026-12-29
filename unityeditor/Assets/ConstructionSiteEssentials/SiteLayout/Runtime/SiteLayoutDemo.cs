using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Certainity.Construction.SiteLayout
{
    public sealed class SiteLayoutDemo : MonoBehaviour
    {
        public enum ScreenMode { Plans, Plant, Measure, Accepted, Tools }
        public static readonly string[] Names={"Survey staff","Open reel tape","Timber stake","Mason line spool","Marking paint","Stake mallet"};
        static readonly string[] Uses={"Read the graduated face from the survey tripod.","Pull a baseline or cross-check a diagonal.","The painted crown stays visible once the point enters the ground.","Run bright string between the four pegs.","Transfer a checked corner to the ground.","Seat a peg without splitting its painted head."};
        static readonly Color Ink=new Color32(27,49,51,255), Paper=new Color32(248,243,224,255), Muted=new Color32(181,204,191,255), Card=new Color32(51,78,76,255), Orange=new Color32(255,185,94,255);
        public Camera view;public SurveyField field;public FootprintPlan[] plans;public GameObject[] tools;
        public ScreenMode Mode {get;private set;}
        public int Job {get;private set;}public int Placed {get;private set;}public int Corner {get;private set;}
        public int Tool {get;private set;}public int Angle {get;private set;}public int Adjustments {get;private set;}
        public int Attempts {get;private set;}public string Message {get;private set;}
        public GameObject Exhibit {get;private set;}public FootprintPlan Plan=>plans[Job];
        readonly Button[] markers=new Button[4];VisualElement root,panel;ScrollView scroll;Label feedback;
        ScreenMode resume;int previousFault=-1,width,height;bool overhead,kitClose;
        public static string Metres(float n)=>n.ToString("0.00",CultureInfo.InvariantCulture);
        void Start(){root=GetComponent<UIDocument>().rootVisualElement;root.RegisterCallback<GeometryChangedEvent>(e=>Frame());Display();}
        void LateUpdate(){if(root==null)return;if(width!=Screen.width||height!=Screen.height)Frame();PositionMarkers();}
        void Begin(int job){
            kitClose=false;Job=job;Placed=1;Corner=1;Adjustments=Attempts=0;Message="";overhead=false;
            int fault=previousFault<0?2:1+(previousFault-1+UnityEngine.Random.Range(1,3))%3;
            bool first=previousFault<0;previousFault=fault;
            for(int i=0;i<4;i++)field.Set(i,Plan.Corner(i));
            int sx=first?2:(UnityEngine.Random.value<.5f?-1:1)*UnityEngine.Random.Range(1,4);
            int sz=first?1:(UnityEngine.Random.value<.5f?-1:1)*UnityEngine.Random.Range(1,3);
            field.Set(fault,Plan.Corner(fault)+new Vector3(sx,0,sz)*SurveyField.Step);
            Mode=ScreenMode.Plant;Display();
        }
        void Plant(){if(Mode!=ScreenMode.Plant)return;if(++Placed==4){Mode=ScreenMode.Measure;Corner=1;}Display();}
        void SelectCorner(int i){if(Mode!=ScreenMode.Measure||i==0)return;Corner=i;Message="";Display();}
        void Move(int x,int z){
            if(Mode!=ScreenMode.Measure)return;
            if(field.Move(Plan,Corner,x,z)){Adjustments++;Message="";}else Message="That stake has reached the edge of its adjustment area.";
            Display();
        }
        void Verify(){Attempts++;int count=0;for(int i=0;i<6;i++)if(!field.Matches(Plan,i))count++;
            if(count==0){Mode=ScreenMode.Accepted;Message="";}else Message=count+" lengths are outside tolerance. Recheck the selected stake.";Display();
        }
        void Cabinet(){resume=Mode;Mode=ScreenMode.Tools;Tool=Angle=0;field.gameObject.SetActive(false);Part(0);}
        void Part(int i){if(Exhibit){Exhibit.SetActive(false);Destroy(Exhibit);}Tool=i;Angle=0;Exhibit=Instantiate(tools[i],new Vector3(12,0,10),Quaternion.identity);Display();}
        void Return(){Exhibit.SetActive(false);Destroy(Exhibit);Exhibit=null;field.gameObject.SetActive(true);Mode=resume;Display();}
        void AllPlans(){Job=0;Mode=ScreenMode.Plans;Message="";for(int i=0;i<4;i++)field.Set(i,Plan.Corner(i));Display();}
        Label Caption(VisualElement parent,string value,int size,Color color,bool bold=false){
            var l=new Label(value);parent.Add(l);l.style.color=color;l.style.fontSize=size;l.style.whiteSpace=WhiteSpace.Normal;
            if(bold)l.style.unityFontStyleAndWeight=FontStyle.Bold;l.style.marginBottom=4;return l;
        }
        Button Btn(VisualElement parent,string id,string title,Action action,bool active=false){
            var b=new Button(action){name=id,text=title};parent.Add(b);b.style.height=34;b.style.flexShrink=0;b.style.flexGrow=1;b.style.minWidth=0;
            b.style.marginLeft=b.style.marginRight=1;b.style.marginTop=1;b.style.marginBottom=3;b.style.fontSize=15;
            b.style.borderTopWidth=b.style.borderBottomWidth=b.style.borderLeftWidth=b.style.borderRightWidth=0;
            var normal=active?Orange:Card;var hover=active?Paper:(Color)new Color32(68,96,89,255);b.style.backgroundColor=normal;b.style.color=active?Ink:Paper;
            b.RegisterCallback<PointerEnterEvent>(_=>b.style.backgroundColor=hover);b.RegisterCallback<PointerLeaveEvent>(_=>b.style.backgroundColor=normal);
            b.RegisterCallback<FocusInEvent>(_=>b.style.backgroundColor=hover);b.RegisterCallback<FocusOutEvent>(_=>b.style.backgroundColor=normal);return b;
        }
        VisualElement Row(){var row=new VisualElement();row.style.flexDirection=FlexDirection.Row;panel.Add(row);return row;}
        void Display(){
            if(root==null)return;string focus=(root.focusController?.focusedElement as Button)?.name;root.Clear();Array.Clear(markers,0,4);
            root.pickingMode=PickingMode.Ignore;root.style.unityFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            scroll=new ScrollView(ScrollViewMode.Vertical);root.Add(scroll);scroll.style.position=Position.Absolute;scroll.style.left=scroll.style.top=scroll.style.bottom=0;scroll.style.width=300;
            scroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;scroll.style.backgroundColor=Ink;panel=scroll.contentContainer;panel.style.paddingLeft=panel.style.paddingRight=15;panel.style.paddingBottom=12;panel.style.paddingTop=13;
            Caption(panel,"FIELD BOOK   /   SITE LAYOUT",13,Orange,true);
            if(Mode==ScreenMode.Plans){
                Caption(panel,"Set out a footprint",29,Paper,true);Caption(panel,"Pick a plan. Drive three stakes from a fixed datum, then use side and diagonal readings to square the site.",17,Paper);
                for(int i=0;i<plans.Length;i++){int j=i;Btn(panel,"job"+i,plans[i].jobTitle+"   "+Metres(plans[i].width)+" × "+Metres(plans[i].depth)+" m",()=>Begin(j),i==0);}
                Btn(panel,"kitview",kitClose?"See whole site":"See the survey station",()=>{kitClose=!kitClose;Display();});Btn(panel,"tools","Inspect the six tools",Cabinet);
            }else if(Mode==ScreenMode.Tools){
                Caption(panel,"Survey kit",29,Paper,true);
                for(int i=0;i<tools.Length;i++){int j=i;Btn(panel,"part"+i,Names[i],()=>Part(j),Tool==i);}
                Caption(panel,Uses[Tool],16,Paper);Btn(panel,"turn","Quarter turn",()=>{Angle=(Angle+1)%4;Frame();});Btn(panel,"back","Return to site",Return,true);
            }else{
                Caption(panel,Plan.jobTitle,24,Paper,true);
                Caption(panel,Metres(Plan.width)+" m east–west   ×   "+Metres(Plan.depth)+" m north–south",15,Muted,true);
                if(Mode==ScreenMode.Plant){Caption(panel,Plan.brief,16,Paper);Caption(panel,"A is fixed. Select each marked corner to drive its stake at the rough set-out.",16,Paper);Btn(panel,"plant","Drive stake "+(char)('A'+Placed),Plant,true);}
                else{
                    Caption(panel,Mode==ScreenMode.Accepted?"Footprint accepted":"Check the measurements",20,Mode==ScreenMode.Accepted?Muted:Paper,true);
                    var h=Row();Cell(h,"Line",45);Cell(h,"Plan · m",73);Cell(h,"Site · m",73);Cell(h,"Check",59);
                    for(int i=0;i<6;i++){var row=Row();bool good=field.Matches(Plan,i);Cell(row,SurveyField.Edges[i],45);Cell(row,Metres(field.Target(Plan,i)),73);var l=Cell(row,Metres(field.Measured(i)),73);l.name="reading"+i;Cell(row,good?"OK":"Adjust",59,good?Muted:Orange);}
                    if(Mode==ScreenMode.Measure){
                        Caption(panel,"Adjust the stake shared by the mismatched sides.",14,Muted);
                        var r=Row();for(int i=1;i<4;i++){int j=i;Btn(r,"corner"+i,((char)('A'+i)).ToString(),()=>SelectCorner(j),Corner==i);}
                        Caption(panel,"Move "+(char)('A'+Corner)+" by 0.25 m",15,Paper,true);r=Row();Btn(r,"west","West",()=>Move(-1,0));Btn(r,"east","East",()=>Move(1,0));Btn(r,"north","North",()=>Move(0,1));Btn(r,"south","South",()=>Move(0,-1));
                        if(!string.IsNullOrEmpty(Message))feedback=Caption(panel,Message,14,Orange);
                        Btn(panel,"verify","Check footprint",Verify,true);
                    }else{Caption(panel,Adjustments+" stake moves  ·  "+Attempts+" checks",16,Muted);Btn(panel,"replay","New set-out on this plan",()=>Begin(Job),true);Btn(panel,"plans","Choose another plan",AllPlans);}
                }
                var nav=Row();Btn(nav,"view",overhead?"Site view":"Plan view",()=>{overhead=!overhead;Display();});Btn(nav,"tools","Inspect tools",Cabinet);
            }
            if(Mode!=ScreenMode.Tools){
                field.Show(Plan,Mode==ScreenMode.Plans?4:Placed,Mode==ScreenMode.Measure||Mode==ScreenMode.Accepted);
                if(Mode!=ScreenMode.Plans)for(int i=0;i<(Mode==ScreenMode.Plant?Math.Min(4,Placed+1):4);i++){
                    int j=i;bool next=Mode==ScreenMode.Plant&&i==Placed,selected=Mode==ScreenMode.Measure&&i==Corner;
                    var b=Btn(root,"marker"+i,((char)('A'+i)).ToString(),()=>{if(next)Plant();else SelectCorner(j);},next||selected);
                    b.style.position=Position.Absolute;b.style.width=33;b.style.height=28;b.style.fontSize=15;markers[i]=b;
                }
            }
            Frame();if(focus!=null){var b=panel.Q<Button>(focus)??panel.Q<Button>();if(b!=null)b.schedule.Execute(()=>b.Focus());}
        }
        Label Cell(VisualElement row,string value,int width,Color? color=null){
            var l=Caption(row,value,15,color??Paper);l.style.width=width;l.style.flexShrink=0;l.style.marginBottom=1;return l;
        }
        void PositionMarkers(){
            if(root.panel==null)return;
            for(int i=0;i<4;i++){if(markers[i]==null)continue;var w=field.stakes[i].position+Vector3.up*.69f;var p=view.WorldToScreenPoint(w);
                var at=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(p.x,Screen.height-p.y));markers[i].style.left=at.x-16;markers[i].style.top=at.y-24;}
        }
        public static Bounds BoundsOf(GameObject g){var rs=g.GetComponentsInChildren<MeshRenderer>(true);var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
        void Frame(){
            if(scroll==null||!view)return;width=Screen.width;height=Screen.height;float left=300f*height/(720f*Mathf.Max(1,width));
            if(root.worldBound.width>10&&scroll.resolvedStyle.width>0)left=scroll.resolvedStyle.width/root.worldBound.width;
            left=Mathf.Clamp(left,.1f,.55f);view.rect=new Rect(left,0,1-left,1);float aspect=(1-left)*width/height;
            if(Mode==ScreenMode.Tools&&Exhibit){Fit(view,BoundsOf(Exhibit),Quaternion.Euler(0,90*Angle,0)*new Vector3(.55f,.63f,-1.1f),aspect,1.15f);}
            else if(Mode==ScreenMode.Plans&&kitClose){Fit(view,BoundsOf(field.toolKit.gameObject),new Vector3(.63f,.64f,-1.3f),aspect,1.16f);}else FrameSite(view,aspect,overhead&&Mode!=ScreenMode.Plans);
            PositionMarkers();
        }
        public static void FrameSite(Camera cam,float aspect,bool top){
            Fit(cam,new Bounds(new Vector3(0,.6f,.25f),new Vector3(8.25f,1.65f,6.20f)),top?new Vector3(0,1,-.001f):new Vector3(.12f,.95f,-1.30f),aspect,1.07f);
        }
        public static void Fit(Camera cam,Bounds b,Vector3 dir,float aspect,float margin){
            var rot=Quaternion.LookRotation(-dir);float extent=.025f;
            for(int i=0;i<8;i++){var d=Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));extent=Mathf.Max(extent,Mathf.Abs(Vector3.Dot(d,rot*Vector3.up)),Mathf.Abs(Vector3.Dot(d,rot*Vector3.right))/aspect);}
            cam.orthographic=true;cam.orthographicSize=extent*margin;cam.nearClipPlane=.01f;cam.farClipPlane=100;cam.transform.SetPositionAndRotation(b.center+dir.normalized*(7+b.size.magnitude),rot);
        }
    }
}

