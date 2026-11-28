using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineFour.Oido.EditorTools
{
    [InitializeOnLoad] public static class VisualSetup
    {
        const string Folder="Assets/Resources/RouteMaterials";
        static VisualSetup(){EditorApplication.update+=()=>{
            const string request="Library/VisualQuality.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            string command;
            try{command=File.ReadAllText(request).Trim();File.Delete(request);}
            catch(IOException){return;}
            try{
                if(command=="apply")Apply();
                else if(command=="review")LineFour.Streets.VisualQualityReview.After();
                else if(command=="check")LineFour.Streets.VisualGeometryCheck.Run();
                else if(command=="catenary")CatenarySetup.Apply();
                else if(command=="preview")RouteScenePreview.Show();
                else if(command=="preview-check")RouteScenePreviewCheck.Run();
                File.WriteAllText("Library/VisualQuality.command.txt",command+" completed");
            }catch(Exception error){File.WriteAllText("Library/VisualQuality.command.txt",error.ToString());Debug.LogException(error);}
        };}
        [MenuItem("Tools/Line 4/Apply coherent route graphics")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play mode first");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Resources","RouteMaterials");
            var shader=Shader.Find("LineFour/Route surface metres");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Route surface shader failed");
            Material Paint(string name,Color color,float scale,float variation,float smooth= .12f,float metal=0){
                string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m){m=new Material(shader){name=name};AssetDatabase.CreateAsset(m,path);}
                m.shader=shader;m.color=color;m.SetFloat("_Scale",scale);m.SetFloat("_Variation",variation);m.SetFloat("_Glossiness",smooth);m.SetFloat("_Metallic",metal);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
            }
            Material Special(string name,string shaderName){
                var s=Shader.Find(shaderName);if(!s||ShaderUtil.ShaderHasError(s))throw new InvalidOperationException("Shader failed: "+shaderName);
                string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m){m=new Material(s){name=name};AssetDatabase.CreateAsset(m,path);}m.shader=s;EditorUtility.SetDirty(m);return m;
            }
            var style=AssetDatabase.LoadAssetAtPath<RouteVisualStyle>("Assets/Resources/RouteVisualStyle.asset");
            if(!style){style=ScriptableObject.CreateInstance<RouteVisualStyle>();AssetDatabase.CreateAsset(style,"Assets/Resources/RouteVisualStyle.asset");}
            style.Concrete=Paint("Route concrete",new Color(.29f,.31f,.30f),14,.15f);
            style.Ballast=Paint("Route ballast",new Color(.22f,.225f,.21f),16,.42f);
            style.Rail=Paint("Route steel",new Color(.43f,.45f,.44f),20,.04f,.48f,.75f);
            style.Sleeper=Paint("Route sleepers",new Color(.35f,.34f,.30f),12,.20f);
            style.Ground=Paint("Route verge",new Color(.26f,.31f,.19f),20,.32f);
            style.Wire=Paint("Route contact copper",new Color(.25f,.19f,.14f),1,0,.35f,.65f);
            style.Asphalt=Paint("Route asphalt",new Color(.14f,.15f,.15f),28,.22f);
            style.Street=Special("District surfaces","LineFour/District surfaces");
            style.Street.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/StationShops/DistrictAtlas.png");
            style.Grade=Special("Route highlight rolloff","Hidden/LineFour/Route grade");
            EditorUtility.SetDirty(style);AssetDatabase.SaveAssets();
            CatenarySetup.Apply();
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");
            if(!scene.IsValid()||!scene.isLoaded)scene=EditorSceneManager.OpenScene("Assets/Scene/Oido_Run.unity",OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            AssetDatabase.StartAssetEditing();
            try{LineFour.Streets.StationShopBuilder.Build();}
            finally{AssetDatabase.StopAssetEditing();}
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Route graphics, continuous street surfaces and supplied catenary applied.");
        }
    }
}
