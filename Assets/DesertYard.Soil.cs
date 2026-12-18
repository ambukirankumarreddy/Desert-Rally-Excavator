using UnityEngine;
using System.Collections.Generic;

public sealed partial class DesertYard {
    const int Cols=101, Rows=67;
    Mesh dirt;
    Vector3[] bed;
    Vector3 lastTeeth;
    float excavated;
    void MakeSoil(){
        var t=Part("Excavatable soil",transform,Vector3.zero);
        dirt=new Mesh{name="Trench surface"};dirt.MarkDynamic();
        bed=new Vector3[Cols*Rows];var uv=new Vector2[bed.Length];
        var faces=new List<int>();
        for(int i=0;i<bed.Length;i++){
            int x=i%Cols,z=i/Cols;
            bed[i]=new(x*.05f-2.5f,0,4+z*.05f);
            uv[i]=new(x/65f,z/65f);
            if(x<Cols-1 && z<Rows-1)faces.AddRange(new[]{i,i+Cols,i+1,i+1,i+Cols,i+Cols+1});
        }
        ResetBed();
        dirt.triangles=faces.ToArray();dirt.uv=uv;dirt.RecalculateNormals();
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=dirt;
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap",aggregate);mat.SetFloat("_Smoothness",.06f);mat.color=Ink("B68154");
        paints["cut soil"]=mat;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }
    void ResetBed(){
        if(!dirt)return;
        for(int i=0;i<bed.Length;i++){
            var p=bed[i];float r=new Vector2(p.x,p.z-5.65f).magnitude;
            bed[i].y=Mathf.Lerp(-.58f,-.23f+.13f*Mathf.PerlinNoise(p.x*2+5,p.z*2),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,1.2f,r)));
        }
        dirt.vertices=bed;dirt.RecalculateNormals();dirt.RecalculateBounds();
        lastTeeth=tip.position;excavated=0;ClearSand();
    }
    void Excavate(){
        Vector3 p=tip.position;
        if((p-lastTeeth).sqrMagnitude<.000001f)return;
        int steps=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(lastTeeth,p)/.055f),1,32);
        bool changed=false;
        for(int j=1;j<=steps;j++){
            var sample=Vector3.Lerp(lastTeeth,p,(float)j/steps);
            if(sample.y>0 || sample.z<3.4f || sample.z>7.9f || Mathf.Abs(sample.x)>3.1f)continue;
            Vector3 lateral=bucket.right;
            for(int i=0;i<bed.Length;i++){
                var v=bed[i];Vector3 d=v-sample;d.y=0;
                float across=Mathf.Clamp(Vector3.Dot(d,lateral),-.47f,.47f);
                float distance=(d-lateral*across).magnitude;
                if(distance>.21f)continue;
                float y=Mathf.Max(-1.25f,sample.y+distance*distance*7);
                if(y>=v.y)continue;
                excavated+=(v.y-y)*.0025f;
                bed[i].y=y;changed=true;
            }
        }
        lastTeeth=p;
        if(changed){dirt.vertices=bed;dirt.RecalculateNormals();dirt.RecalculateBounds();}
    }

    HitachiVertex[] fixedArm,movingArm;
    Mesh armMesh;
    readonly List<int> hose=new(),ram=new();
    float lastPitch=float.NaN;
    void PrepareLinkage(Mesh mesh,HitachiVertex[] vertices){
        armMesh=mesh;fixedArm=vertices;movingArm=(HitachiVertex[])vertices.Clone();
        for(int i=0;i<vertices.Length;i++){
            var v=vertices[i];float z=v.pz+.26f,y=v.py+1.58f;
            if(z>4.42f&&y<3.19f)hose.Add(i);
            if(z>3.02f && y>3.55f && Mathf.Abs(v.px)<.105f)ram.Add(i);
        }
        mesh.MarkDynamic();
    }
    void Flex(){
        if(!usingHitachi||!armMesh||lastPitch==extension)return;
        lastPitch=extension;
        Vector3 pin=HitachiStickPivot-HitachiBoomPivot;
        Quaternion q=stick.localRotation;
        void Move(int i,Vector3 pos,Quaternion rot){
            var v=fixedArm[i];Vector3 n=rot*new Vector3(v.nx,v.ny,v.nz);
            v.px=pos.x;v.py=pos.y;v.pz=pos.z;v.nx=n.x;v.ny=n.y;v.nz=n.z;
            movingArm[i]=v;
        }
        foreach(int i in hose){
            var v=fixedArm[i];var p=new Vector3(v.px,v.py,v.pz);
            float weight=Mathf.InverseLerp(3.19f,2.81f,p.y+1.58f)*Mathf.InverseLerp(4.42f,4.61f,p.z+.26f);
            var bend=Quaternion.Slerp(Quaternion.identity,q,weight);
            Move(i,pin+bend*(p-pin),bend);
        }
        Vector3 foot=new Vector3(.03f,3.66f,3.07f)-HitachiBoomPivot;
        Vector3 end=new Vector3(.03f,3.65f,4.753f)-HitachiBoomPivot;
        Vector3 goal=pin+q*(end-pin);
        Quaternion align=Quaternion.FromToRotation(end-foot,goal-foot);
        float reach=(goal-foot).magnitude-(end-foot).magnitude;
        foreach(int i in ram){
            var v=fixedArm[i];var p=new Vector3(v.px,v.py,v.pz);
            float slide=Mathf.InverseLerp(4.21f,4.73f,p.z+.26f);
            Move(i,foot+align*(p-foot)+(goal-foot).normalized*reach*slide,align);
        }
        armMesh.SetVertexBufferData(movingArm,0,0,movingArm.Length);
    }
}