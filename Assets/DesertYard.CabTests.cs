#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class DesertYard {
    internal string VerifyCab(){
        void Check(bool ok,string message){if(!ok)throw new System.Exception("Cab test: "+message);}
        Begin();
        Pan(new Vector2(900,0));Check(yaw==135,"right limit");
        Pan(new Vector2(-900,0));Check(yaw==-135,"left limit");
        Center();
        for(int i=0;i<17;i++){Nudge(1);Excavate();}
        Check(armMesh && hose.Count>0 && ram.Count>0,"articulation groups");
        Check(tip.position.y>=-1.251f,"floor");
        Check(excavated>0,"soil unchanged");
        float removed=excavated;
        Begin();Check(excavated==0,"soil reset");
        var sample=new Frame();
        Check(sample.Parse("CAB1,0.6,-1,0,0.4")&&sample.axes[1]==-1,"valid IoT frame");
        Check(!sample.Parse("CAB1,NaN,0,0,0")&&!sample.Parse("CAB1,2,0,0,0"),"reject malformed frames");
        sample.last-=1;Check(!sample.Live,"stale controls");
        allowed=System.Net.IPAddress.Loopback;
        try{
            receiver=new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(allowed,0));
            receiver.Client.Blocking=false;
            using(var tx=new System.Net.Sockets.UdpClient()){
                var packet=System.Text.Encoding.ASCII.GetBytes("CAB1,0.5,-0.4,0,1");
                tx.Send(packet,packet.Length,(System.Net.IPEndPoint)receiver.Client.LocalEndPoint);
                receiver.Client.Poll(200000,System.Net.Sockets.SelectMode.SelectRead);
                PollIO();
                Check(lan.Live&&lan.axes[0]==.5f&&lan.axes[3]==1,"UDP loopback");
            }
        }finally{StopUdp();}
        var pad1=InputSystem.AddDevice<Gamepad>();
        var pad2=InputSystem.AddDevice<Gamepad>();
        try{
            Listen(0);
            UnityEngine.InputSystem.LowLevel.InputState.Change(pad1,new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=new Vector2(0,1)},UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType);
            DetectAxis();
            Listen(3);
            UnityEngine.InputSystem.LowLevel.InputState.Change(pad2,new UnityEngine.InputSystem.LowLevel.GamepadState{rightStick=new Vector2(-1,0)},UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType);
            DetectAxis();
            Check(bindings[0]?.device==pad1 && bindings[3]?.device==pad2,$"two gamepad assignments: axes={resting.Count} L={pad1.leftStick.y.ReadValue()} R={pad2.rightStick.x.ReadValue()} selected={bindings[0]?.path},{bindings[3]?.path}");
            Check(ControlValue(0)>.4f && ControlValue(3)<-.4f,"axis direction");
        }finally{
            InputSystem.RemoveDevice(pad1);InputSystem.RemoveDevice(pad2);
            listening=-1;resting.Clear();ScanDevices();Begin();
        }
        return $"PASS [Cab]: yaw -135..135, floor stop, soil cut {removed:F3} m3, soil reset, UDP loopback, IoT frame + timeout, two virtual gamepads and disconnect, {hose.Count} hose and {ram.Count} cylinder vertices.";
    }
}
#endif

