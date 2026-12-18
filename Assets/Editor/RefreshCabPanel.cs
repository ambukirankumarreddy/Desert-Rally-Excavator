using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using System.IO;
using Object=UnityEngine.Object;
[InitializeOnLoad]
public static class RefreshCabPanel {
    static RefreshCabPanel(){EditorApplication.delayCall+=Apply;}
    [MenuItem("Training/Refresh cab dashboard preview")]
    static void Refresh(){UpdatePreview();}
    static void Apply(){
        const string request="Temp/CabPanel.request";
        if(!File.Exists(request))return;
        if(EditorApplication.isCompiling||EditorApplication.isUpdating){EditorApplication.delayCall+=Apply;return;}
        File.Delete(request);
        UpdatePreview();
    }
    static void UpdatePreview(){
        var scene=EditorSceneManager.GetActiveScene();
        bool dirty=scene.isDirty;
        if(scene.path!="Assets/Scenes/SampleScene.unity"||EditorApplication.isPlayingOrWillChangePlaymode)return;
        var yard=Object.FindAnyObjectByType<DesertYard>();
        var gallery=GameObject.Find("6 - Cab HUD");
        if(!yard || !gallery || gallery.scene!=scene)return;
        var c=(RectTransform)gallery.transform;
        Undo.IncrementCurrentGroup();
        int undo=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Refresh cab dashboard preview");
        var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        int old=c.childCount;
        yard.LayoutPage(5,(rect,text,size,color,title)=>{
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
                        if(rect.x==1118 && rect.width==80)label.alignment=TextAnchor.MiddleRight;
                    }
                });
            
        if(c.childCount<=old)return;
        for(int j=old;j<c.childCount;j++)Undo.RegisterCreatedObjectUndo(c.GetChild(j).gameObject,"Dashboard");
        for(int j=0;j<old;j++)Undo.DestroyObjectImmediate(c.GetChild(0).gameObject);
        Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(scene);
        if(dirty)File.WriteAllText("Logs/CabPanel.txt","Updated preview in memory. Existing unsaved edits preserved.");
        else if(EditorSceneManager.SaveScene(scene))File.WriteAllText("Logs/CabPanel.txt","Saved dashboard with "+c.childCount+" elements");
    }
}
