using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class YardSceneTools {
    const string flag="Temp/ShowDesertYard.request",log="Logs/VisibleYard.txt";
    static YardSceneTools(){ EditorApplication.delayCall+=Check; }
    static void Check(){
        if(!File.Exists(flag))return;
        if(EditorApplication.isCompiling||EditorApplication.isUpdating){EditorApplication.delayCall+=Check;return;}
        File.Delete(flag);Bake();
    }
    static void Report(string s){File.AppendAllText(log,s+"\n");}
    [MenuItem("Training/Show yard")]
    static void Focus(){
        var view=SceneView.lastActiveSceneView;
        if(!view)return;
        view.in2DMode=false;view.sceneLighting=true;
        view.LookAt(new Vector3(0,1.65f,2.6f),Quaternion.Euler(16,-58,0),5.6f,false,true);
        view.Focus();Selection.activeObject=null;
    }
    [MenuItem("Training/Show all UI screens")]
    static void UI(){
        var view=SceneView.lastActiveSceneView;
        if(!view)return;
        view.LookAt(new Vector3(0,100,0),Quaternion.identity,14f,true,true);
        view.Focus();
    }
    [MenuItem("Training/Create visible scene")]
    public static void Bake(){
        var scene=EditorSceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.path!="Assets/Scenes/SampleScene.unity"||scene.isDirty||UnityEngine.SceneManagement.SceneManager.sceneCount!=1||Object.FindAnyObjectByType<DesertYard>()){
            Report("Skipped active, changed, or already built scene "+scene.path+" dirty "+scene.isDirty);return;
        }
        try {
            Report("Begin "+System.DateTime.Now);
            var root=new GameObject("Desert Rally - Training Yard");
            var yard=root.AddComponent<DesertYard>();
            var ui=new GameObject("UI - Screens (Training > Show all UI screens)");
            ui.transform.position=new Vector3(0,100,0);
            var rest=yard.BakeYard(ui);
            Report("Geometry ready");
            var dir=AssetDatabase.GenerateUniqueAssetPath("Assets/DesertRally");
            AssetDatabase.CreateFolder("Assets",Path.GetFileName(dir));
            foreach(string sub in new[]{"Meshes","Materials","Textures"})AssetDatabase.CreateFolder(dir,sub);
            int count=0;
            void Save(Object obj,string folder,string name,string ext){
                if(!obj||EditorUtility.IsPersistent(obj))return;
                obj.name=name;
                AssetDatabase.CreateAsset(obj,dir+"/"+folder+"/"+name+"_"+(++count)+ext);
            }
            Save(rest,"Meshes","Boom rest",".asset");
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))Save(f.sharedMesh,"Meshes",f.name,".asset");
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
                var m=r.sharedMaterial;
                if(!m||EditorUtility.IsPersistent(m))continue;
                Save(m.GetTexture("_BaseMap"),"Textures",r.name,".asset");
                Save(m,"Materials",string.IsNullOrEmpty(m.name)?r.name:m.name.Replace("/","-"),".mat");
            }
            Report("Saved assets "+count);
            var range=root.transform.Find("Range");
            var groups=new Dictionary<string,Transform>();
            foreach(var t in range.Cast<Transform>().ToArray()){
                if(t.name=="Site cabin"||t.name=="Coral target")continue;
                var d=t.localScale;
                string key=t.name=="Sandstone"?"Mesas":t.name=="Pipe"?"Pipe stack":d.x>3&&d.z>3?"Ground and pad":
                    Mathf.Abs(t.position.x)>11.9f||Mathf.Abs(t.position.z)>8?"Fence":d.x==.44f?"Track marks":d.x<.14f&&d.z<.14f&&d.y<.14f?"Gravel":"Trench lining and paint";
                if(!groups.TryGetValue(key,out var g)){g=new GameObject(key).transform;g.SetParent(range,false);groups.Add(key,g);}
                t.SetParent(g,true);
            }
            root.transform.Find("Sun").name="Golden hour - Sun";
            var light=GameObject.Find("Directional Light");
            if(light && !light.GetComponent<Light>().enabled)light.SetActive(false);
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            string[] titles={"View selection","Login","Register","Main Menu","Briefing","Cab HUD","Results","Settings","Custom controllers"};
            for(int i=0;i<titles.Length;i++){
                var card=new GameObject((i+1)+" - "+titles[i],typeof(RectTransform),typeof(Canvas));
                card.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
                var c=(RectTransform)card.transform;c.SetParent(ui.transform,false);
                c.sizeDelta=new Vector2(1280,720);c.localScale=Vector3.one*.01f;c.localPosition=new Vector3((i%3-1)*13.4f,(1-i/3)*7.8f,0);
                yard.LayoutPage(i,(rect,text,size,color,title)=>{
                    if(text=="")return;
                    if(rect.width>2000)rect=new Rect(0,0,1280,720);
                    var child=new GameObject(text==null?"Panel":text.Replace("/","-").Replace("\n"," "),typeof(RectTransform));
                    var a=(RectTransform)child.transform;a.SetParent(c,false);
                    a.anchorMin=a.anchorMax=a.pivot=new Vector2(0,1);a.anchoredPosition=new Vector2(rect.x,-rect.y);a.sizeDelta=rect.size;
                    if(text==null)child.AddComponent<Image>().color=color;
                    else{
                        var label=child.AddComponent<Text>();label.font=font;label.fontSize=size;label.color=color;
                        label.fontStyle=title?FontStyle.BoldAndItalic:FontStyle.Normal;label.alignment=TextAnchor.MiddleLeft;
                        label.horizontalOverflow=HorizontalWrapMode.Overflow;label.verticalOverflow=VerticalWrapMode.Overflow;
                        label.text=text;
                    }
                });
            }
            Report("Built UI");
            EditorUtility.SetDirty(yard);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Scene save failed");
            Report("SAVED "+scene.path+" meshes "+root.GetComponentsInChildren<MeshFilter>(true).Length+" screens "+ui.transform.childCount);
            Focus();
        }catch(System.Exception ex){Report(ex.ToString());Debug.LogException(ex);}
    }
}
