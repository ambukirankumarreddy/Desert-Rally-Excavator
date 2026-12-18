using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CabinWindowsBuild {
    public static void Stage(){
        string dir="Builds/Cabin-Windows-x64";
        if(Directory.Exists(dir))throw new IOException("Choose a fresh player output folder.");
        Directory.CreateDirectory(dir);
        var old=PlayerSettings.fullScreenMode;
        int w=PlayerSettings.defaultScreenWidth,h=PlayerSettings.defaultScreenHeight;
        string art="Assets/CabinBuildMaterials";
        if(Directory.Exists(art))throw new IOException("Build materials already exist");
        try {
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth=1280;
            PlayerSettings.defaultScreenHeight=720;
            AssetDatabase.CreateFolder("Assets","CabinBuildMaterials");
            AssetDatabase.CreateFolder(art,"Resources");
            foreach(var shaderName in new[]{"Lit","Unlit"}){
                var shader=Shader.Find("Universal Render Pipeline/"+shaderName);
                if(shader==null)throw new InvalidOperationException(shaderName);
                AssetDatabase.CreateAsset(new Material(shader),art+"/Resources/Cabin"+shaderName+".mat");
            }
            AssetDatabase.SaveAssets();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{"Assets/Scenes/SampleScene.unity"},
                locationPathName=dir+"/DesertRally.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None
            });
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Windows player failed: "+report.summary.result);
            File.Copy("CABIN-CONTROLS.md",dir+"/CONTROLS.txt");
            Debug.Log("DESERT_RALLY_WIN64_OK");
        }finally{
            PlayerSettings.fullScreenMode=old;
            PlayerSettings.defaultScreenWidth=w;PlayerSettings.defaultScreenHeight=h;
            AssetDatabase.DeleteAsset(art);
            AssetDatabase.SaveAssets();
        }
    }
}