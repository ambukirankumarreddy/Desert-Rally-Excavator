using UnityEngine;

public sealed partial class DesertYard {
    Texture2D aggregate;
    void FinishRange(Transform ground,Transform cabin){
        aggregate=new Texture2D(512,512,TextureFormat.RGB24,true){anisoLevel=8};
        var pixels=new Color32[512*512];
        var random=new System.Random(301);
        float Noise()=>(float)random.NextDouble();
        for(int i=0;i<pixels.Length;i++){
            int x=i%512,y=i/512;
            float v=.49f+.33f*Noise()+.31f*Mathf.PerlinNoise(x*.025f,y*.032f)+.20f*Mathf.PerlinNoise(x*.15f,y*.14f);
            if(Noise()<.055f) v*=.49f;
            pixels[i]=new Color(v,v,v);
        }
        aggregate.SetPixels32(pixels);aggregate.Apply(true,Application.isPlaying);
        foreach(Transform t in ground){
            var r=t.GetComponent<MeshRenderer>();
            if(!r || t.localScale.x<3 || t.localScale.z<3)continue;
            var m=new Material(r.sharedMaterial);
            paints["earth"+t.GetSiblingIndex()]=m;
            m.SetTexture("_BaseMap",aggregate);
            m.SetTextureScale("_BaseMap",new(t.localScale.x/4,t.localScale.z/4));
            m.SetFloat("_Smoothness",.03f);r.sharedMaterial=m;
        }
        foreach(int s in new[]{-1,1}){
            for(int j=0;j<45;j++){
                float z=-5.3f+j*.16f;
                var tread=Block(ground,j%3==0?"92694C":"A07755",new(s*1.03f,z<-2.31f?.004f:.034f,z),new(.44f,.006f,.065f));
                tread.localRotation=Quaternion.Euler(0,3*s,0);
            }
            for(int j=0;j<8;j++){
                float y=.18f+j*.19f;
                Block(ground,"665951",new(12*s,y,3),new(.012f,.012f,24));
                Block(ground,"665951",new(0,y,12*s+3),new(24,.012f,.012f));
            }
            for(int j=0;j<40;j++){
                float z=4.04f+j*.082f;
                Block(ground,j%2==0?"966540":"AA7651",new(s*2.48f,-.31f,z),new(.05f+.13f*Noise(),.55f+.06f*Noise(),.105f));
            }
            for(int j=0;j<55;j++){
                Block(ground,j%3==0?"976744":"A16E48",new(-2.45f+j*.09f,-.31f,5.65f+s*1.64f),new(.101f,.55f+.06f*Noise(),.06f+.12f*Noise()));
            }
        }
        for(int j=0;j<36;j++)
            Block(cabin,"DAC5A4",new(1.504f,1.33f,-2.45f+j*.14f),new(.012f,2.64f,.023f));
        for(int j=0;j<210;j++){
            float x=Noise()*18-9,z=Noise()*16-4;
            if(Mathf.Abs(x)<2.7f && z<7.6f)continue;
            float d=.035f+Noise()*.12f;
            Block(ground,j%2==0?"B68461":"966B4C",new(x,0,z),new(d,d*.65f,d*.7f)).localRotation=Quaternion.Euler(23,j*61,12);
        }
        foreach(var r in ground.GetComponentsInChildren<Renderer>()){
            if(r.transform.localScale.y<.025f)r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
    static readonly Rect DashFrame=new Rect(1018,338,198,242);
    void RallyHUD(){
        var frame=DashFrame;
        void Box(Rect r,Color c,float radius){
            if(recording)Fill(r,c);
            else GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius);
        }
        Box(new Rect(frame.x+3,frame.y+5,198,242),new Color(0,0,0,.46f),14);
        Box(frame,Ink("56535A"),14);
        Box(new Rect(1020,340,194,238),Ink("18171C"),12);
        Box(new Rect(1025,345,184,228),Plum,8);
        void Row(int y,string name,string val,Color color){
            Label(new Rect(1035,y,86,26),name,14,Sand);
            var area=new Rect(1118,y,80,26);
            if(recording)Label(area,val,16,color,true);
            else{
                var style=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.BoldAndItalic,alignment=TextAnchor.MiddleRight,wordWrap=false};
                style.normal.textColor=color;
                GUI.Label(area,val,style);
            }
        }
        Row(352,"TIME",recording?"0.0 s":$"{Time.timeAsDouble-start:F1} s",Sand);
        Row(379,"TIP ERROR",recording?"—":$"{Distance:F2} m",recording||Distance>Radius?Coral:Sand);
        Fill(new Rect(1037,410,160,1),Ink("795969"));
        Row(415,"CUT",$"{excavated:F2} m³",Sand);
        Row(441,"LOAD",$"{cargo:F2} m³",Sand);
        Row(467,"PILED",$"{landed:F2} m³",Sand);
        Row(493,"SWING",$"{(recording?346:Mathf.RoundToInt(Mathf.Repeat(swing,360))%360):000}°",Sand);
        bool ActionKey(Rect r,string text,bool primary){
            bool hot=!recording && r.Contains(Event.current.mousePosition);
            Box(r,hot?Sand:primary?Coral:Panel,4);
            Label(new Rect(r.x+6,r.y,r.width-6,r.height),text,13,hot||primary?Plum:Sand);
            return !recording&&GUI.Button(r,"",GUIStyle.none);
        }
        if(ActionKey(new Rect(1034,529,78,34),"SETTINGS",false))SetSettings(true);
        if(ActionKey(new Rect(1118,529,82,34),"MEASURE",true))Finish();
    }
    static readonly string[] Axes={"Boom","Stick","Bucket","Swing"};

    void CaptureGame(){
        var path=System.IO.Path.Combine(Application.isEditor?System.IO.Path.GetDirectoryName(Application.dataPath):Application.persistentDataPath,"Captures");
        System.IO.Directory.CreateDirectory(path);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(path,page+"_"+System.DateTime.Now.ToString("HHmmssfff")+".png"));
    }

    void RallyPaint(){
        var directory=FindHitachiRigDirectory();
        foreach(var r in hitachiRig.root.GetComponentsInChildren<MeshRenderer>(true)){
            string part=r.name;
            if(part=="Mesh_P4_M4" || part=="Mesh_P0_M5"){
                var metal=new Material(r.sharedMaterial);
                metal.SetColor("_BaseColor",Ink("967F75"));
                metal.SetFloat("_Metallic",.42f);
                r.sharedMaterial=metal;hitachiAssets.Add(metal);
            }
            if(part!="Mesh_P2_M5" && part!="Mesh_P3_M4" && part!="Mesh_P1_M9") continue;
            string file=part.Substring(part.LastIndexOf('_')+1)+".png";
            string path=System.IO.Path.Combine(directory,file);
            if(!System.IO.File.Exists(path))continue;
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,true);
            hitachiAssets.Add(tex);
            tex.LoadImage(System.IO.File.ReadAllBytes(path));
            var pixels=tex.GetPixels32();
            for(int i=0;i<pixels.Length;i++){
                var c=pixels[i];
                if(c.g<29 || c.g>128 || c.g<c.b+2 || c.b>c.r+3 || c.r>c.g+16)continue;
                float paint=Mathf.Clamp01((c.g-26f)/20f)*Mathf.Clamp01((c.g-c.b-1f)/5f);
                float v=Mathf.Clamp01(.56f+c.g*.0065f);
                pixels[i]=Color32.Lerp(c,new Color(v,v*.395f,v*.052f,1),paint);
            }
            tex.SetPixels32(pixels);tex.Apply(true,Application.isPlaying);
            var coat=new Material(r.sharedMaterial);
            coat.SetTexture("_BaseMap",tex);coat.SetFloat("_Smoothness",.32f);
            r.sharedMaterial=coat;hitachiAssets.Add(coat);
        }
    }
    void Ridge(Transform ground,Vector3 p,int seed){
        var rng=new System.Random(301+seed);
        const int n=48;
        var points=new Vector3[n*5];
        var faces=new System.Collections.Generic.List<int>();
        float height=2+seed%5;
        float[] width={11,7,6.7f,6.3f,0};
        float[] level={0,.5f,.58f,.96f,1};
        for(int i=0;i<n;i++){
            float rough=.84f+(float)rng.NextDouble()*.23f;
            var d=Quaternion.Euler(0,360f*i/n,0)*Vector3.forward;
            for(int j=0;j<5;j++){
                int a=i*5+j,b=(i+1)%n*5+j;
                points[a]=d*(rough*width[j])+Vector3.up*(level[j]*height+.22f*(float)rng.NextDouble());
                if(j<4)faces.AddRange(new[]{a,b,a+1,b,b+1,a+1});
            }
        }
        var t=Part("Sandstone",ground,p);
        var mesh=new Mesh{vertices=points,triangles=faces.ToArray()};
        mesh.RecalculateNormals();hitachiAssets.Add(mesh);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color=Ink(seed%2==0?"98523C":"AF6743");m.SetFloat("_Smoothness",0);
        paints["ridge"+seed]=m;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=m;
    }
}

