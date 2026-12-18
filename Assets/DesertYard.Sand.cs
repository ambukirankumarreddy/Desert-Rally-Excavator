using System.Collections.Generic;
using UnityEngine;

public sealed partial class DesertYard {
    const float ScoopCapacity=.75f;
    float cargo, previousCurl, pourClock, landed;
    bool pouring;
    Mesh heapShape;
    Transform load;
    class Parcel {
        public Transform body;
        public Vector3 velocity;
        public float volume;
    }
    class Deposit {
        public Transform body;
        public float volume;
    }
    readonly List<Parcel> flight=new();
    readonly Stack<Transform> spare=new();
    readonly List<Deposit> piles=new();

    void ClearSand(){
        if(load)load.gameObject.SetActive(false);
        foreach(var p in flight){p.body.gameObject.SetActive(false);spare.Push(p.body);}
        flight.Clear();
        foreach(var p in piles)Destroy(p.body.gameObject);
        piles.Clear();
        cargo=landed=pourClock=0;previousCurl=curl;pouring=false;
    }
    Transform SandBody(string title){
        if(!heapShape){
            // Unit radius, rounded crown and a buried skirt for uneven ground.
            const int sides=32;
            var vertices=new List<Vector3>{Vector3.up};
            var uv=new List<Vector2>{Vector2.one*.5f};
            var tri=new List<int>();
            for(int row=1;row<=11;row++)for(int i=0;i<sides;i++){
                float a=i*2*Mathf.PI/sides,r=Mathf.Min(row*.1f,1);
                float x=r*Mathf.Cos(a),z=r*Mathf.Sin(a);
                float rough=Mathf.PerlinNoise(5+x*4,5+z*4)-.5f;
                float y=row==11?-.28f:1-Mathf.Pow(r,1.42f)+rough*.15f*r;
                vertices.Add(new Vector3(x*(1+.12f*rough),y,z*(1+.12f*rough)));
                uv.Add(new Vector2(x+1,z+1)*.5f);
                int j=1+(row-1)*sides+i,k=1+(row-1)*sides+(i+1)%sides;
                if(row==1)tri.AddRange(new[]{0,k,j});
                else tri.AddRange(new[]{j-sides,k,j,j-sides,k-sides,k});
            }
            heapShape=new Mesh{name="Loose ochre soil"};
            heapShape.SetVertices(vertices);heapShape.SetUVs(0,uv);heapShape.SetTriangles(tri,0);heapShape.RecalculateNormals();
            var mat=new Material(paints["cut soil"]);mat.color=Ink("D19250");paints["loose"]=mat;
        }
        var t=Part(title,transform,Vector3.zero);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=heapShape;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paints["loose"];
        return t;
    }
    float BedAt(Vector3 p){
        if(Mathf.Abs(p.x)>2.5f||p.z<4||p.z>7.3f)return 0;
        return bed[Mathf.RoundToInt((p.z-4)*20)*Cols+Mathf.RoundToInt((p.x+2.5f)*20)].y;
    }
    Deposit Nearby(Vector3 p){
        foreach(var h in piles){
            var d=h.body.position-p;d.y=0;
            if(d.sqrMagnitude<.68f*.68f)return h;
        }
        return null;
    }
    void Settle(Parcel grain,Deposit h){
        if(h==null){
            var t=SandBody("Dumped soil");
            var p=grain.body.position;p.y=BedAt(p)-.012f;t.position=p;
            h=new Deposit{body=t};piles.Add(h);
        }
        landed+=grain.volume;h.volume+=grain.volume;
        float radius=Mathf.Pow(h.volume/.82f,1f/3);
        h.body.localScale=new Vector3(radius,.63f*radius,.96f*radius);
        grain.body.gameObject.SetActive(false);spare.Push(grain.body);
    }
    void Spill(float amount){
        for(int i=0;i<5;i++){
            var t=spare.Count==0?SandBody("Falling sand"):spare.Pop();
            t.gameObject.SetActive(true);
            float side=(i-2)*.126f+Random.Range(-.045f,.045f);
            t.position=tip.position+bucket.right*side+Vector3.up*Random.Range(.01f,.11f);
            float width=Random.Range(.044f,.091f);
            t.localScale=new Vector3(width,width*2.3f,width);
            t.rotation=Quaternion.Euler(Random.Range(-15f,15f),Random.Range(0,360),Random.Range(-15f,15f));
            flight.Add(new Parcel{body=t,volume=amount/5,velocity=Vector3.down*Random.Range(.8f,1.6f)+bucket.right*side*.38f+tower.forward*Random.Range(.04f,.32f)});
        }
    }
    void SandStep(){
        float before=excavated;
        Excavate();
        cargo=Mathf.Min(ScoopCapacity,cargo+(excavated-before));
        // Only a deliberate opening stroke can start a discharge above the bed.
        float dt=Time.deltaTime;
        if(cargo>0 && curl>previousCurl && curl>=-12 && tip.position.y>BedAt(tip.position)+.06f)pouring=true;
        previousCurl=curl;
        if(curl< -16 || cargo<=0)pouring=false;
        if(pouring){
            pourClock+=dt;
            while(pourClock>=.028f && cargo>0){
                float amount=Mathf.Min(cargo,.013f);
                Spill(amount);cargo-=amount;pourClock-=.028f;
            }
        }else pourClock=0;
        if(cargo>0){
            if(!load)load=SandBody("Bucket contents");
            load.gameObject.SetActive(true);
            float f=Mathf.Pow(cargo/ScoopCapacity,.33f);
            Vector3 lip=(tip.position-bucket.position).normalized;
            Vector3 normal=Vector3.Cross(bucket.right,lip).normalized;
            load.position=Vector3.Lerp(bucket.position,tip.position,.56f)-normal*(.16f-.15f*f);
            load.rotation=Quaternion.LookRotation(lip,normal);
            load.localScale=new Vector3(.435f*f,.42f*f,.63f*f);
        }else if(load)load.gameObject.SetActive(false);
        for(int i=flight.Count-1;i>=0;i--){
            var g=flight[i];g.velocity+=Vector3.down*9.81f*dt;
            g.body.position+=g.velocity*dt;
            var p=g.body.position;var h=Nearby(p);float y=BedAt(p);
            if(h!=null){
                var d=h.body.position-p;d.y=0;
                y=Mathf.Max(y,h.body.position.y+Mathf.Max(0,h.body.localScale.x-d.magnitude)*.63f);
            }
            if(p.y<=y){Settle(g,h);flight.RemoveAt(i);}
        }
    }
}
