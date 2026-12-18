using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using UnityEngine;

public sealed partial class DesertYard {
    bool ioPanel;
    string portName="COM3",sender="127.0.0.1",ioNote="";
    readonly string[] channels={"OFF","USB","UDP"};
    readonly int[] source=new int[4];
    readonly Frame usb=new Frame(),lan=new Frame();
    UdpClient receiver;
    IPAddress allowed;
    readonly SerialInput serial=new SerialInput();
    internal sealed class Frame {
        internal readonly float[] axes=new float[4];
        readonly float[] staging=new float[4];
        internal float last=-100;
        internal bool Live=>Time.realtimeSinceStartup-last<.30f;
        internal bool Parse(string data){
            var fields=data.Trim().Split(',');
            if(fields.Length!=5||fields[0]!="CAB1")return false;
            for(int i=0;i<4;i++){
                if(!float.TryParse(fields[i+1],NumberStyles.Float,CultureInfo.InvariantCulture,out float v)
                    ||float.IsNaN(v)||float.IsInfinity(v)||Mathf.Abs(v)>1)return false;
                staging[i]=v;
            }
            Array.Copy(staging,axes,4);last=Time.realtimeSinceStartup;return true;
        }
    }
    void StopUdp(){receiver?.Close();receiver=null;lan.last=-100;}
    void StopUsb(){serial.Close();usb.last=-100;}
    void PollIO(){
        try{serial.Read(usb);}
        catch(Exception ex){StopUsb();ioNote=ex.Message;}
        if(receiver==null)return;
        try{
            var remote=new IPEndPoint(IPAddress.Any,0);
            for(int i=0;i<24 && receiver.Available>0;i++){
                byte[] packet=receiver.Receive(ref remote);
                if(remote.Address.Equals(allowed)&&packet.Length<=100)lan.Parse(Encoding.ASCII.GetString(packet));
            }
        }catch(Exception ex){StopUdp();ioNote=ex.Message;}
    }
    float External(int i){
        var frame=source[i]==1?usb:lan;
        float v=frame.Live?frame.axes[i]:0;
        return Mathf.Abs(v)<.06f?0:reverse[i]?-v:v;
    }
    void IOPage(){
        Label(new(65,22,900,60),"CUSTOM INPUT   /   USB SERIAL + NETWORK",30,Sand,true);
        if(CabButton(1010,31,194,"Back to settings",true)){ioPanel=false;return;}
        Label(new(65,100,900,36),"Serial port  /  115200 baud, 8N1",20,Sand);
        Label(new(641,100,600,36),"Allowed sender IPv4  /  UDP 45270",20,Sand);
        if(recording){Fill(new(65,152,215,43),Panel);Fill(new(641,152,240,43),Panel);Label(new(65,152,215,43),portName,20,Sand);Label(new(641,152,240,43),sender,20,Sand);}else{
        var field=new GUIStyle(GUI.skin.textField){fontSize=21};
        if(!serial.Open)portName=GUI.TextField(new(65,152,215,43),portName,8,field);
        else Label(new(65,152,215,43),portName,22,Sand);
        if(CabButton(295,152,255,serial.Open?"Disconnect":"Open serial port")){
            ioNote="";
            if(serial.Open)StopUsb();else try{serial.Connect(portName.Trim().ToUpperInvariant());}catch(Exception ex){StopUsb();ioNote=ex.Message;}
        }
        if(receiver==null)sender=GUI.TextField(new(641,152,240,43),sender,15,field);
        else Label(new(641,152,240,43),sender,22,Sand);}
        if(CabButton(903,152,280,receiver==null?"Listen for UDP":"Stop listening")){
            ioNote="";
            if(receiver!=null)StopUdp();
            else if(IPAddress.TryParse(sender,out allowed)&&allowed.AddressFamily==AddressFamily.InterNetwork&&!allowed.Equals(IPAddress.Any)){
                try{
                    receiver=new UdpClient(new IPEndPoint(IPAddress.IsLoopback(allowed)?IPAddress.Loopback:IPAddress.Any,45270));
                    receiver.Client.Blocking=false;
                }catch(Exception ex){StopUdp();ioNote=ex.Message;}
            }else ioNote="Enter the controller's IPv4 address.";
        }
        Label(new(65,208,530,38),usb.Live?"Receiving serial data":serial.Open?"Waiting for CAB1":"Disconnected",20,Coral);
        Label(new(641,208,550,38),lan.Live?"Receiving network data":receiver==null?"Listener off":"Waiting for CAB1",20,Coral);
        Label(new(65,259,1150,36),"Select the source for each joint. OFF keeps the joystick assignment. Keyboard remains available.",20,Sand);
        for(int i=0;i<4;i++){
            int y=313+i*55;
            Label(new(65,y,160,42),Axes[i],22,Sand);
            for(int j=0;j<3;j++)if(CabButton(229+j*142,y,126,channels[j],source[i]==j))source[i]=j;
            Label(new(684,y,495,42),$"Serial  {(usb.Live?usb.axes[i]:0):F2}          UDP  {(lan.Live?lan.axes[i]:0):F2}",19,Sand);
        }
        Label(new(65,545,1130,40),"CAB1,boom,stick,bucket,swing    /    Values from -1 to 1    /    Send at 20 Hz",21,Sand);
        Label(new(65,590,1130,39),"One line per serial frame or one UDP packet. A 300 ms timeout stops external movement.",19,Sand);
        Label(new(65,641,1150,44),ioNote,18,Coral);
    }
    sealed class SerialInput {
        SafeFileHandle handle;
        readonly byte[] buffer=new byte[1024];
        readonly StringBuilder line=new StringBuilder();
        bool discard;
        internal bool Open=>handle!=null&&!handle.IsClosed&&!handle.IsInvalid;
        [StructLayout(LayoutKind.Sequential)] struct Dcb{
            public uint length,baud,flags;
            public ushort reserved,on,off;
            public byte bits,parity,stop,xon,xoff,error,eof,evt;
            public ushort last;
        }
        [StructLayout(LayoutKind.Sequential)] struct Timeouts{public uint interval,readMul,readConst,writeMul,writeConst;}
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr sa,uint mode,uint flags,IntPtr h);
        [DllImport("kernel32.dll")] static extern bool SetCommState(SafeFileHandle h,ref Dcb d);
        [DllImport("kernel32.dll")] static extern bool SetCommTimeouts(SafeFileHandle h,ref Timeouts t);
        [DllImport("kernel32.dll")] static extern bool ReadFile(SafeFileHandle h,[Out] byte[] buf,uint n,out uint read,IntPtr ov);
        internal void Connect(string port){
            if(!System.Text.RegularExpressions.Regex.IsMatch(port,@"^COM[1-9][0-9]{0,3}$"))throw new Exception("Use a Windows port such as COM3.");
            handle=CreateFileW(@"\\.\"+port,0x80000000,0,IntPtr.Zero,3,0,IntPtr.Zero);
            if(!Open)throw new Exception("Cannot open that port. Check the port number and whether it is busy.");
            var d=new Dcb{length=(uint)Marshal.SizeOf<Dcb>(),baud=115200,flags=1,bits=8,xon=17,xoff=19};
            var t=new Timeouts{interval=uint.MaxValue};
            if(!SetCommState(handle,ref d)||!SetCommTimeouts(handle,ref t))throw new Exception("Could not configure serial input.");
        }
        internal void Read(Frame frame){
            if(!Open)return;
            if(!ReadFile(handle,buffer,(uint)buffer.Length,out uint count,IntPtr.Zero))throw new Exception("Serial device disconnected.");
            for(int i=0;i<count;i++){
                char c=(char)buffer[i];
                if(c=='\n'){if(!discard)frame.Parse(line.ToString());line.Clear();discard=false;}
                else if(line.Length>=100)discard=true;
                else if(!discard)line.Append(c);
            }
        }
        internal void Close(){handle?.Dispose();handle=null;line.Clear();discard=false;}
    }
}