using System;
using System.Text;
using System.Runtime.InteropServices;
internal static class WindowsDevices {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_List_SizeW(out uint size,string filter,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_ListW(string filter,IntPtr buffer,uint size,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_DevNode_Registry_PropertyW(uint node,uint property,out uint type,byte[] data,ref uint length,uint flags);
    static string Name(uint node,uint property){
        var buf=new byte[1024];uint size=(uint)buf.Length;
        return CM_Get_DevNode_Registry_PropertyW(node,property,out _,buf,ref size,0)==0?
            Encoding.Unicode.GetString(buf,0,(int)size).TrimEnd('\0'):"";
    }
#endif
    public static string List(){
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        const uint Present=0x100;
        IntPtr memory=IntPtr.Zero;
        try{
            if(CM_Get_Device_ID_List_SizeW(out uint n,null,Present)!=0||n>2000000)return "";
            memory=Marshal.AllocHGlobal((int)n*2);
            if(CM_Get_Device_ID_ListW(null,memory,n,Present)!=0)return "";
            var lines=new System.Collections.Generic.HashSet<string>();
            foreach(string id in Marshal.PtrToStringUni(memory,(int)n).Split('\0')){
                if(!id.StartsWith("USB\\")&&!id.StartsWith("HID\\")&&!id.StartsWith("BTHENUM\\"))continue;
                if(CM_Locate_DevNodeW(out uint node,id,0)!=0)continue;
                string label=Name(node,14);if(label=="")label=Name(node,1);
                string lower=(label+" "+Name(node,13)).ToLowerInvariant();
                if(lower.Contains("meta platforms")||lower.Contains("meta quest")||lower.Contains("oculus")||lower.Contains("quest")||lower.Contains("vive")||lower.Contains("openxr")||lower.Contains("head mounted")||lower.Contains("vr headset")||lower.Contains("pico ")||lower.Contains("valve index"))
                    lines.Add("Possible VR device / "+label);
                else if(lower.Contains("(com")||lower.Contains("arduino")||lower.Contains("serial")||lower.Contains("esp32"))
                    lines.Add("Serial / "+label);
                else if(lower.Contains("joystick")||lower.Contains("game controller")||lower.Contains("gamepad")||lower.Contains("custom")||lower.Contains("vendor-defined"))
                    lines.Add("HID / "+label);
            }
            return string.Join("\n",lines);
        }catch(Exception){return "Windows device list unavailable";}
        finally{if(memory!=IntPtr.Zero)Marshal.FreeHGlobal(memory);}
#else
        return "";
#endif
    }
}
