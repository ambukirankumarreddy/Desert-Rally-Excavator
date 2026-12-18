using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class DesertYard {
    // Integrate in degrees and wrap only the scalar. The transform uses a quaternion.
    float slewRate;
    int lastTapFrame=-1;
    void SlewTap(int index){
        var keys=Keyboard.current;
        if(checkSlew || lastTapFrame==Time.frameCount || (keys!=null && (keys.aKey.isPressed || keys.dKey.isPressed)))return;
        lastTapFrame=Time.frameCount;
        Nudge(index);
    }
    static float Heading(float angle)=>Mathf.Repeat(angle+180f,360f)-180f;
    void DriveSlew(Keyboard keys){
        float command=ControlValue(3);
        if(keys!=null){
            int held=(keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0);
            command+=held;

        }
        if(checkSlew)command=checkLeg==0?1:checkLeg==3?0:-1;
        float dt=Mathf.Min(Time.deltaTime,.08f);
        float speed=Mathf.Clamp(command,-1,1)*36;
        float old=slewRate;
        slewRate=Mathf.MoveTowards(old,speed,dt*(speed==0?180:120));
        swing=Heading(swing+(old+slewRate)*.5f*dt);
    }

    // Optional one-shot standalone diagnostic. Only drives the axis in a marked QA launch.
    bool checkSlew=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-slewCheck")>=0;
    int checkLeg;
    float lastYaw=-14,totalYaw,peakDelta,maxBaseMotion,maxAxisMotion,maxSeatMotion,maxTipMotion;
    Transform fixedBase;
    Vector3 fixedPos,axisPos,tipLocal;
    Quaternion fixedRot;
    void MeasureSlew(){
        if(!checkSlew || !usingHitachi)return;
        if(!fixedBase){
            fixedBase=tower.parent.Find("Undercarriage");
            fixedPos=fixedBase.position;fixedRot=fixedBase.rotation;
            axisPos=tower.position;tipLocal=tower.InverseTransformPoint(tip.position);
            Debug.Log($"SLEW start axis {axisPos:F4} lower meshes {fixedBase.GetComponentsInChildren<MeshRenderer>().Length} upper meshes {tower.GetComponentsInChildren<MeshRenderer>().Length} bucket linked {bucket.IsChildOf(tower)}");
        }
        float now=Heading(tower.eulerAngles.y),delta=Mathf.DeltaAngle(lastYaw,now);
        totalYaw+=delta;lastYaw=now;
        peakDelta=Mathf.Max(peakDelta,Mathf.Abs(delta));
        maxBaseMotion=Mathf.Max(maxBaseMotion,Vector3.Distance(fixedBase.position,fixedPos)+Quaternion.Angle(fixedRot,fixedBase.rotation));
        maxAxisMotion=Mathf.Max(maxAxisMotion,Vector3.Distance(axisPos,tower.position));
        maxSeatMotion=Mathf.Max(maxSeatMotion,Vector3.Distance(tower.InverseTransformPoint(eyes.transform.position),new Vector3(-.86f,1.5f,.14f)));
        maxTipMotion=Mathf.Max(maxTipMotion,Vector3.Distance(tower.InverseTransformPoint(tip.position),tipLocal));
        if((checkLeg==0 && totalYaw>=380)||(checkLeg==1 && slewRate<=0)||(checkLeg==2 && totalYaw<=3.6f)||(checkLeg==3 && slewRate==0)){
            Debug.Log($"SLEW leg {checkLeg} net {totalYaw:F3} heading {now:F3} peakStep {peakDelta:F3} baseMotion {maxBaseMotion:F6} pivotDrift {maxAxisMotion:F6} seatDrift {maxSeatMotion:F6} tipDrift {maxTipMotion:F6}");
            if(++checkLeg==4)checkSlew=false;
        }
    }
}
