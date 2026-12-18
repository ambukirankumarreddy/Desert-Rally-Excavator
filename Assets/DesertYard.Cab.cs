using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System.Collections.Generic;
using XR=UnityEngine.XR;

public sealed partial class DesertYard {
    bool choosing=true, settings, vr;
    float yaw,pitch,sensitivity=.13f;
    double pauseStart;
    Camera eyes;
    readonly List<XR.XRDisplaySubsystem> displays=new();
    readonly List<XR.InputDevice> headsets=new();
    bool ready;
    float scan;
    string hardware="";
    Vector2 scroll;
    readonly AxisControl[] bindings=new AxisControl[4];
    readonly float[] zeros=new float[4];
    readonly bool[] reverse=new bool[4];
    readonly Dictionary<AxisControl,float> resting=new();
    int listening=-1;

    void InitCab(){
        eyes=Camera.main;
        eyes.nearClipPlane=.035f;eyes.fieldOfView=76;
        sensitivity=PlayerPrefs.GetFloat("Yard.Pan",.13f);
        if(!dirt)MakeSoil();ScanDevices();Center();
    }
    void Center(){yaw=12;pitch=16;}
    void ScanDevices(){
        scan=Time.realtimeSinceStartup+1;
        SubsystemManager.GetSubsystems(displays);
        XR.InputDevices.GetDevicesWithCharacteristics(XR.InputDeviceCharacteristics.HeadMounted,headsets);
        ready=displays.Exists(d=>d.running) && headsets.Exists(h=>h.isValid);
        hardware=WindowsDevices.List();
        if(vr&&!ready){vr=false;SetSettings(true);}
        for(int i=0;i<4;i++)if(bindings[i]!=null&&!bindings[i].device.added)bindings[i]=null;
    }
    void LateUpdate(){
        if(Time.realtimeSinceStartup>=scan)ScanDevices();
        if(!tower || !eyes)return;
        if(!vr && page==Page.Run&&!settings&&!choosing){
            var mouse=Mouse.current;
            if(mouse!=null){
                var delta=mouse.delta.ReadValue()*sensitivity;
                if(mouse.rightButton.isPressed || Cursor.lockState==CursorLockMode.Locked) Pan(delta);
            }
            if(Keyboard.current?.cKey.wasPressedThisFrame==true)Center();
        }
        Vector3 seat=usingHitachi?new Vector3(-.86f,1.50f,.14f):new Vector3(-.74f,1.72f,.64f);
        Vector3 offset=Vector3.zero;
        Quaternion rot=Quaternion.Euler(pitch,yaw,0);
        if(vr&&ready){
            var h=headsets.Find(d=>d.isValid);
            if(h.TryGetFeatureValue(XR.CommonUsages.centerEyeRotation,out Quaternion q))rot=q;
            if(h.TryGetFeatureValue(XR.CommonUsages.centerEyePosition,out Vector3 p)){
                if(!haveOrigin){origin=p;haveOrigin=true;}
                offset=Vector3.ClampMagnitude(p-origin,.32f);
            }
        }
        eyes.transform.SetPositionAndRotation(tower.TransformPoint(seat+offset),tower.rotation*rot);
        if(page==Page.Run&&!settings&&!choosing){SandStep();MeasureSlew();}
    }
    bool haveOrigin;Vector3 origin;
    void Pan(Vector2 delta){
        yaw=Mathf.Clamp(yaw+delta.x,-135,135);pitch=Mathf.Clamp(pitch-delta.y,-62,70);
    }
    void Unlock(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    void SetSettings(bool show){
        if(show==settings)return;
        if(show){if(!choosing)pauseStart=Time.timeAsDouble;Unlock();}
        else if(page==Page.Run)start+=Time.timeAsDouble-pauseStart;
        settings=show;ioPanel=false;listening=-1;
    }
    bool CabButton(float x,float y,float w,string text,bool active=false){
        Rect r=new(x,y,w,42);
        bool hot=!recording&&r.Contains(Event.current.mousePosition);
        Fill(r,hot?Sand:active?Coral:Panel);
        Label(new Rect(x+12,y,w-16,42),text,19,hot||active?Plum:Sand,true);
        return !recording&&GUI.Button(r,"",GUIStyle.none);
    }
    bool CabinUI(){
        var e=Event.current;
        if(!recording&&e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape){
            if(Cursor.lockState==CursorLockMode.Locked) Unlock();
            else SetSettings(!settings);
            e.Use();return true;
        }
        if(settings){
            Fill(new Rect(-3000,-3000,7000,7000),Plum);
            if(ioPanel){IOPage();return true;}
            if(CabButton(637,34,373,"USB serial / Wi-Fi / Ethernet"))ioPanel=true;
            Label(new(65,26,595,54),"SETTINGS   /   INPUT",32,Sand,true);
            if(CabButton(1040,34,175,"Done",true)){SetSettings(false);return true;}
            Label(new(65,97,560,36),"PC mouse sensitivity",21,Sand);
            if(recording){Fill(new(65,154,465,7),Panel);Fill(new(191,149,12,17),Sand);}
            float s=recording?sensitivity:GUI.HorizontalSlider(new Rect(65,150,465,26),sensitivity,.035f,.38f);
            if(s!=sensitivity){sensitivity=s;PlayerPrefs.SetFloat("Yard.Pan",s);}
            Label(new(65,183,590,42),"Hold right mouse to look   /   C to centre",20,Sand);
            Label(new(65,235,560,42),"CONTROLLER AXES",24,Coral,true);
            Label(new(65,278,605,38),"Centre controls, click an axis, then move it.",19,Sand);
            for(int i=0;i<4;i++){
                int y=324+i*62;var a=bindings[i];
                string t=source[i]!=0?channels[source[i]]+"   "+ControlValue(i).ToString("F2"):listening==i?"Move axis...":a==null?"Assign":a.device.deviceId+" / "+a.name+"   "+ControlValue(i).ToString("F2");
                Label(new(65,y,94,42),Axes[i],21,Sand);
                if(CabButton(155,y,256,t,listening==i))Listen(i);
                if(CabButton(421,y,100,"Invert",reverse[i]))reverse[i]=!reverse[i];
                if(CabButton(531,y,82,"Clear")){source[i]=0;bindings[i]=null;listening=-1;}
            }
            Label(new(660,93,555,44),"CONNECTED DEVICES",24,Coral,true);
            if(recording)Label(new(660,155,520,42),"Devices appear in Play Mode",19,Sand);
            else{
            string devices=Status()+"\n";
            foreach(var device in InputSystem.devices)
                devices+="#"+device.deviceId+"   "+device.displayName+"  /  "+device.layout+"\n";
            devices+=hardware;
            var lines=devices.Split('\n');
            scroll=GUI.BeginScrollView(new(660,155,551,382),scroll,new Rect(0,0,515,lines.Length*32));
            for(int j=0;j<lines.Length;j++)Label(new(0,j*32,516,31),lines[j],17,Sand);
            GUI.EndScrollView();}
            if(CabButton(660,556,223,"Refresh devices"))ScanDevices();
            if(CabButton(899,556,306,"PC / VR mode")){choosing=true;settings=false;listening=-1;}
            Label(new(65,620,1160,40),"USB gamepads and joystick axes can be assigned together. Serial devices require a compatible protocol.",19,Sand);
            return true;
        }
        if(choosing){
            Fill(new Rect(-3000,-3000,7000,7000),Plum);
            Fill(new(163,167,7,375),Coral);
            Label(new(213,171,870,62),"EXCAVATOR BASICS",44,Sand,true);
            Label(new(213,257,860,52),"Choose your view",29,Sand);
            if(CabButton(213,336,370,"PC   /   Mouse + keyboard",true))SelectMode(false);
            if(CabButton(613,336,418,ready?"VR   /   Headset ready":"VR   /   Check Quest Link")){
                ScanDevices();if(ready)SelectMode(true);else note="Connect Quest Link and start the Meta OpenXR runtime.";
            }
            Label(new(213,399,930,40),Status(),20,Sand);
            Label(new(213,446,1000,38),note,19,Coral);
            if(CabButton(213,499,200,"Settings"))SetSettings(true);
            return true;
        }
        if(page!=Page.Run){
            if(CabButton(1070,15,160,"Settings"))SetSettings(true);
        }else{
            if(recording)return false;
            if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.C){Center();e.Use();}
            if(!vr&&e.type==EventType.MouseDown&&e.button==0&&!DashFrame.Contains(e.mousePosition)){
                Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;e.Use();
            }
        }
        return false;
    }
    string Status()=>ready?"VR display ready":headsets.Count>0?"Headset detected / XR display inactive":hardware.Contains("Possible VR")?"Headset candidate detected / XR display inactive":"No active VR headset reported by Unity";
    void SelectMode(bool useVR){
        vr=useVR;haveOrigin=false;choosing=false;note="";
        if(page==Page.Run)start+=Time.timeAsDouble-pauseStart;
    }
    void Listen(int i){
        source[i]=0;listening=i;resting.Clear();
        foreach(var d in InputSystem.devices){
            if(d is Keyboard || d is Pointer || d is Sensor)continue;
            foreach(var c in d.allControls)
                if(c is AxisControl a && !(a is ButtonControl) && (a.parent is StickControl || (!a.synthetic && !a.noisy)))resting[a]=a.ReadValue();
        }
    }
    void DetectAxis(){
        if(listening<0)return;
        foreach(var pair in resting){
            var a=pair.Key;if(!a.device.added)continue;
            if(Mathf.Abs(a.ReadValue()-pair.Value)<.42f)continue;
            bindings[listening]=a;zeros[listening]=pair.Value;listening=-1;break;
        }
    }
    float ControlValue(int i){
        if(source[i]!=0)return External(i);
        var a=bindings[i];if(a==null||!a.device.added)return 0;
        float v=a.ReadValue()-zeros[i];
        return Mathf.Abs(v)<.12f?0:Mathf.Clamp(reverse[i]?-v:v,-1,1);
    }
    void DriveAxes(){
        float step=Time.deltaTime*17;
        elevation=Mathf.Clamp(elevation+step*ControlValue(0),0,48);
        extension=Mathf.Clamp(extension+step*ControlValue(1),-115,-55);
        curl=Mathf.Clamp(curl+step*ControlValue(2),-80,15);
        
    }
}

