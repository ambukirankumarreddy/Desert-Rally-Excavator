using UnityEngine;
using System;
public sealed partial class DesertYard {
    [Header("Scene references")]
    [SerializeField] MeshFilter trenchSurface, hydraulicBoom;
    [SerializeField] Mesh restBoom;
    [SerializeField] Transform targetCentre;
    [SerializeField] GameObject screenGallery;
    void BindScene(){
        if(screenGallery)screenGallery.SetActive(false);
        hitachiAvailable=hitachiRig.root!=null;
        target=targetCentre.position;
        armMesh=Instantiate(restBoom);
        hydraulicBoom.sharedMesh=armMesh;
        hitachiAssets.Add(armMesh);
        using(var data=Mesh.AcquireReadOnlyMeshData(armMesh)){
            PrepareLinkage(armMesh,data[0].GetVertexData<HitachiVertex>().ToArray());
        }
        SwitchModel(hitachiAvailable);
        dirt=Instantiate(trenchSurface.sharedMesh);
        trenchSurface.sharedMesh=dirt;
        bed=dirt.vertices;
        var soil=new Material(trenchSurface.GetComponent<Renderer>().sharedMaterial);
        paints["cut soil"]=soil;
        ResetBed();
    }
    internal Action<Rect,string,int,Color,bool> drawLayout;
    bool recording=>drawLayout!=null;
#if UNITY_EDITOR
    internal Mesh BakeYard(GameObject ui){
        screenGallery=ui;
        MakeYard();
        if(!hitachiAvailable)throw new Exception("Hitachi rig unavailable");
        ResetPose();MakeSoil();
        trenchSurface=transform.Find("Excavatable soil").GetComponent<MeshFilter>();
        hydraulicBoom=hitachiRig.boom.Find("Mesh_P2_M5").GetComponent<MeshFilter>();
        restBoom=Instantiate(armMesh);restBoom.name="Boom rest geometry";
        restBoom.SetVertexBufferData(fixedArm,0,0,fixedArm.Length);
        var ground=transform.Find("Range");
        targetCentre=Part("Coral target",ground,target);
        for(int i=0;i<49;i++)ground.GetChild(4).SetParent(targetCentre,true);
        return restBoom;
    }
    internal void LayoutPage(int index,Action<Rect,string,int,Color,bool> record){
        drawLayout=record;
        try{
            choosing=index==0;settings=index>=7;ioPanel=index==8;
            page=(Page)Mathf.Clamp(index-1,0,5);
            start=Time.timeAsDouble;
            alias="Demo";id="Trainee ID";
            OnGUI();
        }finally{
            drawLayout=null;alias=id="";page=Page.Login;choosing=true;settings=ioPanel=false;
        }
    }
#endif
}
