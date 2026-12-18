using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public sealed partial class DesertYard : MonoBehaviour
{
    internal enum Page { Login, Register, Menu, Brief, Run, Results }
    Page page;
    string id="", alias="", note="";
    string Key => "AJ.Yard."+id.Trim().ToUpperInvariant();
    const string Controls="W / S   Boom up / down      I / K   Stick out / in      J / L   Bucket curl / open      A / D   Swing left / right";
    const float Radius=.45f;
    double start, elapsed;
    float error, elevation, extension, curl, swing;
    float boomRestDeg, stickRestDeg, bucketRestDeg;
    Transform tower, boom, stick, bucket, tip;
    Vector3 target;
    float Distance => Vector3.Distance(tip.position,target);

    internal Page CurrentPage => page;
    internal float CurrentDistance => Distance;
    internal float LastError => error;
    internal double LastElapsed => elapsed;
    internal double CurrentRunTime => page==Page.Run ? Time.timeAsDouble-start : elapsed;
    internal Vector3 TipWorldPosition => tip ? tip.position : Vector3.zero;
    internal Vector3 TargetWorldPosition => target;
    internal float TargetRadius => Radius;
    internal (float elevation, float extension, float curl, float swing) CurrentJointAngles => (elevation, extension, curl, swing);
    internal (Transform tower, Transform boom, Transform stick, Transform bucket, Transform tip) ActiveJoints => (tower, boom, stick, bucket, tip);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch(){if(!FindAnyObjectByType<DesertYard>())new GameObject("Desert training yard").AddComponent<DesertYard>();}

    void Awake(){
        if(trenchSurface)BindScene();else MakeYard();InitCab();
        ResetPose();
    }
    internal void ResetPose(){
        elevation=36; extension=-82; curl=-29; swing=-14;slewRate=0;
        Pose();
    }
    Vector4 previous;
    bool havePose;
    internal void Pose(){
        ApplyPose();
        var p=tip.position;
        bool inside=Mathf.Abs(p.x)<2.03f && p.z>4.07f && p.z<7.23f;
        if(havePose && page==Page.Run && p.y<(inside?-1.25f:0f)){
            elevation=previous.x;extension=previous.y;curl=previous.z;swing=previous.w;slewRate=0;
            ApplyPose();
        }
        previous=new Vector4(elevation,extension,curl,swing);
        havePose=true;
        Flex();
    }
    void ApplyPose(){
        tower.localRotation=Quaternion.Euler(0,swing,0);
        boom.localRotation=Quaternion.Euler(-(elevation-boomRestDeg),0,0);
        stick.localRotation=Quaternion.Euler(-(extension-stickRestDeg),0,0);
        bucket.localRotation=Quaternion.Euler(-(curl-bucketRestDeg),0,0);
    }
    internal void Go(Page next){
        page=next; note="";
        if(Event.current!=null) GUI.FocusControl(null);
    }
    internal void Begin(){
        ResetPose();ResetBed();Center();
        elapsed=0; error=float.NaN;
        start=Time.timeAsDouble;
        Go(Page.Run);
    }
    internal void Finish(){
        elapsed=Time.timeAsDouble-start;
        error=Distance;
        PlayerPrefs.SetFloat(Key+".error",error);
        PlayerPrefs.SetFloat(Key+".time",(float)elapsed);
        PlayerPrefs.Save();
        Unlock();Go(Page.Results);
    }
    void Update(){
        PollIO();
        if(settings){DetectAxis();return;}
        if(page!=Page.Run||choosing)return;
        DriveAxes();
        var k=Keyboard.current;
        DriveSlew(k);if(k==null){Pose();return;}
        float Axis(bool pos,bool neg)=> ((pos?1:0)-(neg?1:0))*Time.deltaTime*17;
        elevation=Mathf.Clamp(elevation+Axis(k.wKey.isPressed,k.sKey.isPressed),0,48);
        extension=Mathf.Clamp(extension+Axis(k.iKey.isPressed,k.kKey.isPressed),-115,-55);
        curl=Mathf.Clamp(curl+Axis(k.lKey.isPressed,k.jKey.isPressed),-80,15);
        
        Pose();
        if(k.spaceKey.wasPressedThisFrame) Finish();
    }

    static Color Ink(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
    static readonly Color Plum=Ink("24162F"), Sand=Ink("F8DEB3"), Coral=Ink("FF626A"), Panel=Ink("402B49");
    void Fill(Rect r,Color c){if(recording){drawLayout(r,null,0,c,false);return;}GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
    void Label(Rect r,string s,int size,Color c,bool title=false){
        if(recording){drawLayout(r,s,size,c,title);return;}
        var style=new GUIStyle(GUI.skin.label){fontSize=size,fontStyle=title?FontStyle.BoldAndItalic:FontStyle.Normal,alignment=TextAnchor.MiddleLeft};
        style.normal.textColor=c;
        GUI.Label(r,s,style);
    }
    internal void Nudge(int index){
        switch(index){
            case 0: case 1: elevation=Mathf.Clamp(elevation+(index==0?2:-2),0,48);break;
            case 2: case 3: extension=Mathf.Clamp(extension+(index==2?2:-2),-115,-55);break;
            case 4: case 5: curl=Mathf.Clamp(curl+(index==4?-2:2),-80,15);break;
            case 6: case 7: swing=Heading(swing+(index==6?-2:2));break;
        }
        Pose();
    }
    void Instruments(float scale){
        const string keys="wsikjlad";
        var e=Event.current;
        if(e.type==EventType.KeyDown){
            if(e.keyCode==KeyCode.Space){e.Use();Finish();return;}
            int n=keys.IndexOf(char.ToLowerInvariant(e.character));
            if(n<0 && e.keyCode!=KeyCode.None) n=keys.IndexOf((char)e.keyCode);
            if(n>=0){if(n<6)Nudge(n);else SlewTap(n);e.Use();}
        }
        
        if(e.type!=EventType.Repaint) return;
        var cam=Camera.main;
        Vector2 Project(Vector3 p){
            var q=cam.WorldToScreenPoint(p);
            return new Vector2(640+(q.x-Screen.width*.5f)/scale,360-(q.y-Screen.height*.5f)/scale);
        }
        if(cam.WorldToScreenPoint(target).z<.05f)return;
        var center=Project(target);
        for(int j=0;j<60;j++){
            var point=Project(target+Quaternion.Euler(0,j*6,0)*Vector3.forward*Radius);
            Fill(new Rect(point.x-3,point.y-3,6,6),Coral);
        }
        Fill(new Rect(center.x-4,center.y-4,8,8),Sand);
        if(cam.WorldToScreenPoint(tip.position).z<.05f)return;
        var marker=Project(tip.position);
        Fill(new Rect(marker.x-8,marker.y-8,16,16),Plum);
        Fill(new Rect(marker.x-5,marker.y-5,10,10),Sand);
    }
    void OnGUI(){

        if(!recording && Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.F8){CaptureGame();Event.current.Use();}

        float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        if(!recording)GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)/2,(Screen.height-720*scale)/2),Quaternion.identity,Vector3.one*scale);
        if(page==Page.Run){
            if(CabinUI())return;
            RallyHUD();
            if(!recording)Instruments(scale);
            return;
        }
        Fill(new Rect(-3000,-3000,7000,7000),Plum);
        if(CabinUI())return;
        Fill(new Rect(95,79,9,557),Coral);
        Label(new Rect(147,78,530,55),"CAB TRAINING",43,Sand,true);
        Label(new Rect(148,138,520,48),"DESERT RALLY    /    TRAINING YARD",21,Coral);
        Label(new Rect(142,246,534,100),"EXCAVATOR",73,Sand,true);
        Label(new Rect(142,329,520,96),"BASICS",73,Coral,true);
        Label(new Rect(148,559,530,56),"01    /    Trench positioning",25,Sand);
        Fill(new Rect(687,78,504,558),Panel);
        int y=119;
        void Line(string s,int size=22,bool title=false){
            Label(new Rect(726,y,444,title?62:40),s,size,title?Coral:Sand,title); y+=title?79:43;
        }
        bool Button(string s,bool main=false){
            var r=new Rect(726,y,424,54);y+=66;
            Fill(r,(!recording&&r.Contains(Event.current.mousePosition))?Sand:main?Coral:Plum);
            Label(new Rect(r.x+18,r.y,400,54),s,23,main||(!recording&&r.Contains(Event.current.mousePosition))?Plum:Sand,true);
            return !recording && GUI.Button(r,"",GUIStyle.none);
        }
        string Field(string s){
            var r=new Rect(726,y,424,47);y+=53;
            if(recording){Fill(r,Ink("130D1B"));return s;}
            var style=new GUIStyle(GUI.skin.textField){fontSize=23,alignment=TextAnchor.MiddleLeft};
            return GUI.TextField(r,s,18,style);
        }
        switch(page){
            case Page.Login:
            case Page.Register:
                bool reg=page==Page.Register;
                Line(reg?"REGISTER":"LOGIN",37,true);
                Line("Local demo only. Use fictional details.",20);
                if(reg){Line("Display name");alias=Field(alias);}
                Line("Trainee ID");id=Field(id);
                if(Button(reg?"Create profile":"Login",true)){
                    if(!System.Text.RegularExpressions.Regex.IsMatch(id.Trim(),"^[a-zA-Z0-9_-]{1,18}$")) note="Use letters, digits, - or _ for ID.";
                    else if(reg && PlayerPrefs.HasKey(Key)) note="ID already registered.";
                    else if(reg && alias.Trim()=="") note="Enter a display name.";
                    else if(!reg && !PlayerPrefs.HasKey(Key)) note="Register this ID first.";
                    else{
                        if(reg){PlayerPrefs.SetString(Key,alias.Trim());PlayerPrefs.Save();}
                        alias=PlayerPrefs.GetString(Key);Go(Page.Menu);
                    }
                }
                if(Button(reg?"Back to Login":"Register")) Go(reg?Page.Login:Page.Register);
                break;
            case Page.Menu:
                Line("MAIN MENU",37,true);Line(alias+"   /   "+id,18);y+=20;
                if(Button("Start Training",true)) Go(Page.Brief);
                if(Button("Last Result")){
                    if(!PlayerPrefs.HasKey(Key+".time")) note="No completed attempts yet.";
                    else {elapsed=PlayerPrefs.GetFloat(Key+".time");error=PlayerPrefs.GetFloat(Key+".error");Go(Page.Results);}
                }
                if(Button(usingHitachi?"Model: Hitachi  (Switch)":"Model: Placeholder  (Switch)")){
                    if(!SwitchModel(!usingHitachi)) note="Hitachi model files not found.";
                }
                if(Button("Sign Out")){id=alias="";choosing=true;Go(Page.Login);}
                break;
            case Page.Brief:
                Line("EXCAVATOR BASICS",33,true);
                Line("Place the tip within 0.45 m of centre.",21);
                Line("Dig inside the white boundary.",21);
                foreach(var control in Controls.Split(new[]{"      "},System.StringSplitOptions.None)) Line(control);
                Line("SPACE   Measure   /   C   Centre view",20);
                if(Button("Begin Exercise",true)) Begin();
                if(Button("Back to Menu")) Go(Page.Menu);
                break;
            case Page.Results:
                Line("RESULTS",37,true);
                Line(recording?"Placement status":error<=Radius?"On target":"Outside ring",29);
                Line(recording?"Time     —":$"Time     {elapsed:F2} s");
                Line(recording?"Tip error     —":$"Tip error     {error:F3} m");
                Line("Target radius     0.45 m");y+=30;
                if(Button("Retry",true)) Begin();
                if(Button("Back to Menu")) Go(Page.Menu);
                break;
        }
        Label(new Rect(726,581,430,42),note,20,Coral);
    }
}
public sealed partial class DesertYard
{
    readonly Dictionary<string,Material> paints=new();
    const string Steel="34303B", Yellow="F6A331", Glass="395164", White="FFF1CD", Red="FF626A";

    Transform Part(string n,Transform parent,Vector3 p){
        var t=new GameObject(n).transform;
        t.SetParent(parent,false);t.localPosition=p;
        return t;
    }
    Transform Block(Transform parent,string color,Vector3 p,Vector3 size,bool round=false){
        var obj=GameObject.CreatePrimitive(round?PrimitiveType.Cylinder:PrimitiveType.Cube);
        if(Application.isPlaying)Destroy(obj.GetComponent<Collider>());else DestroyImmediate(obj.GetComponent<Collider>());
        var t=obj.transform;
        t.SetParent(parent,false);t.localPosition=p;t.localScale=size;
        if(!paints.TryGetValue(color,out var m)){
            m=new Material(Shader.Find(color==Red?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit"));
            m.color=Ink(color);paints[color]=m;
        }
        obj.GetComponent<Renderer>().sharedMaterial=m;
        return t;
    }
    void OnDestroy(){
        if(!Application.isPlaying)return;
        StopUsb();StopUdp();
        foreach(var m in paints.Values) if(m) Destroy(m);
        paints.Clear();
        Unlock();if(dirt)Destroy(dirt);if(heapShape)Destroy(heapShape);
        if(aggregate)Destroy(aggregate);
        DisposeHitachiAssets();
    }
    internal bool SwitchModel(bool useHitachi){
        if(useHitachi && !hitachiAvailable) return false;
        usingHitachi=useHitachi;
        if(placeholderRig.root) placeholderRig.root.SetActive(!usingHitachi);
        if(hitachiRig.root) hitachiRig.root.SetActive(usingHitachi);
        havePose=false;var active=usingHitachi ? hitachiRig : placeholderRig;
        tower=active.tower; boom=active.boom; stick=active.stick; bucket=active.bucket; tip=active.tip;
        boomRestDeg=active.boomRestDeg; stickRestDeg=active.stickRestDeg; bucketRestDeg=active.bucketRestDeg;
        Pose();
        return true;
    }
    RigHandle BuildPlaceholderRig(){
        var root=Part("PlaceholderRig",transform,Vector3.zero);
        foreach(int s in new[]{-1,1}){
            Block(root,Steel,new(s*.98f,.42f,0),new(.57f,.77f,3.55f));
            for(int i=-7;i<=7;i++) Block(root,"53474A",new(s*.98f,.78f,i*.24f),new(.62f,.13f,.2f));
            for(int i=-2;i<=2;i++) Block(root,"756460",new(s*1.28f,.42f,i*.68f),new(.55f,.04f,.55f),true).localRotation=Quaternion.Euler(0,0,90);
        }
        var pTower=Part("Swing",root,new(0,.86f,0));
        Block(pTower,Steel,new(0,-.19f,0),new(1.68f,.24f,2.6f));
        Block(pTower,Yellow,new(0,.27f,-.28f),new(2.48f,.56f,2.6f));
        Block(pTower,Yellow,new(0,.8f,-1),new(2.5f,.65f,1.14f));
        Block(pTower,Steel,new(0,.75f,-1.59f),new(2.2f,.21f,.06f));
        Block(pTower,Glass,new(-.74f,1.37f,.34f),new(.92f,1.64f,1.42f));
        Block(pTower,Yellow,new(-.74f,2.21f,.34f),new(1.04f,.13f,1.56f));
        for(int i=0;i<6;i++) Block(pTower,Steel,new(1.26f,.86f,-1.4f+i*.14f),new(.03f,.34f,.075f));
        var pBoom=Part("Boom",pTower,new(0,.74f,.5f));
        var pStick=Part("Stick",pBoom,new(0,0,4));
        var pBucket=Part("Bucket",pStick,new(0,0,3));
        var pTip=Part("Tip",pBucket,new(0,0,.9f));
        foreach(var arm in new[]{pBoom,pStick}){
            float d=arm==pBoom?4:3;
            Block(arm,Yellow,new(0,0,d/2),new(.43f,.48f,d));
            Block(arm,Steel,new(0,.29f,d*.38f),new(.16f,.16f,d*.58f));
            Block(arm,"CBC0AE",new(0,.29f,d*.79f),new(.09f,.09f,d*.25f));
        }
        foreach(var joint in new[]{pBoom,pStick,pBucket}) Block(joint,Steel,Vector3.zero,new(.41f,.29f,.41f),true).localRotation=Quaternion.Euler(0,0,90);
        Block(pBucket,Steel,new(0,.26f,.35f),new(1,.22f,.8f));
        Block(pBucket,Steel,new(0,.1f,.71f),new(1,.55f,.16f));
        foreach(float x in new[]{-.45f,.45f}) Block(pBucket,Steel,new(x,0,.4f),new(.1f,.58f,.65f));
        for(int i=-2;i<=2;i++) Block(pBucket,White,new(i*.2f,0,.82f),new(.12f,.14f,.16f));
        Block(pTip,Red,Vector3.zero,new(.16f,.09f,.16f),true);
        return new RigHandle{
            root=root.gameObject, tower=pTower, boom=pBoom, stick=pStick, bucket=pBucket, tip=pTip,
            boomRestDeg=0, stickRestDeg=0, bucketRestDeg=0
        };
    }
    void MakeYard(){
        var cam=Camera.main;
        if(!cam){cam=Part("Camera",transform,Vector3.zero).gameObject.AddComponent<Camera>();cam.tag="MainCamera";}
        cam.transform.position=new(8.95f,4.25f,-3.32f);
        cam.transform.LookAt(new Vector3(0,1.72f,2.48f));
        cam.fieldOfView=39;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Ink("EDDCCF");
        foreach(var l in FindObjectsByType<Light>()) l.enabled=false;
        var sun=Part("Sun",transform,Vector3.zero).gameObject.AddComponent<Light>();
        sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(32,-108,0);
        sun.color=Ink("FFE2BF");sun.intensity=2.25f;sun.shadows=LightShadows.Soft;sun.shadowStrength=.68f;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=Ink("C8BDCA");
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogStartDistance=17;RenderSettings.fogEndDistance=65;RenderSettings.fogColor=cam.backgroundColor;
        var ground=Part("Range",transform,Vector3.zero);
        const string Dirt="CB945F";
        Block(ground,Dirt,new(0,-.5f,-48),new(200,1,104));
        Block(ground,Dirt,new(0,-.5f,57.3f),new(200,1,100));
        Block(ground,"82573F",new(0,-1.38f,5.65f),new(5,.2f,3.3f));
        Block(ground,"BC9068",new(0,.015f,0),new(4,.03f,4.6f));
        target=new(0,-.57f,5.65f);
        for(int i=0;i<48;i++){
            var rot=Quaternion.Euler(0,i*7.5f,0);
            Block(ground,Red,target+rot*Vector3.forward*.45f,new(.07f,.02f,.09f)).rotation=rot;
        }
        Block(ground,Red,target,new(.13f,.012f,.13f),true);
        foreach(int s in new[]{-1,1}){
            Block(ground,Dirt,new(51.25f*s,-.5f,5.65f),new(97.5f,1,3.3f));
            Block(ground,White,new(2.56f*s,.01f,5.65f),new(.12f,.02f,3.54f));
            Block(ground,White,new(0,.01f,5.65f+s*1.71f),new(5,.02f,.12f));
            for(int i=-12;i<=12;i+=3){
                Block(ground,"655C56",new(12*s,.82f,i+3),new(.065f,1.64f,.065f));
                Block(ground,"655C56",new(i,.82f,12*s+3),new(.065f,1.64f,.065f));
            }
            foreach(float y in new[]{.45f,1.1f}){
                Block(ground,"6A625B",new(12*s,y,3),new(.045f,.045f,24));
                Block(ground,"6A625B",new(0,y,12*s+3),new(24,.045f,.045f));
            }
        }
        for(int i=0;i<19;i++){
            var pos=Quaternion.Euler(0,i*19,0)*Vector3.forward*(32+i%4*4);
            Ridge(ground,pos,i);
        }
        var cabin=Part("Site cabin",ground,new(-9,0,1));
        Block(cabin,White,new(0,1.35f,0),new(3,2.7f,5));
        Block(cabin,Steel,new(0,2.76f,0),new(3.3f,.14f,5.3f));
        Block(cabin,Glass,new(1.51f,1.55f,-.85f),new(.05f,.86f,2.5f));
        Block(cabin,"844F39",new(1.51f,1.1f,1.4f),new(.06f,2.2f,1));
        for(int i=0;i<5;i++){
            var pipe=Part("Pipe",ground,new(i<3?i-1:i-3.5f,i<3?.5f:1.36f,12));
            pipe.localRotation=Quaternion.Euler(90,0,0);
            Block(pipe,"948577",Vector3.zero,new(1,1.65f,1),true);
            Block(pipe,Steel,Vector3.zero,new(.8f,1.66f,.8f),true);
        }
        FinishRange(ground,cabin);
        placeholderRig=BuildPlaceholderRig();
        try{
            hitachiAvailable=TryBuildHitachiRig(out hitachiRig);
        }catch(System.Exception ex){
            Debug.LogWarning($"[DesertYard] Failed to load Hitachi rig, falling back to Placeholder: {ex.Message}");
            hitachiAvailable=false;
        }
        SwitchModel(hitachiAvailable);
        if(hitachiAvailable)RallyPaint();
    }
}

