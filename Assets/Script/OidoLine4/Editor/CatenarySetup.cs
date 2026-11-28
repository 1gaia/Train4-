using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LineFour.Oido.EditorTools
{
    public static class CatenarySetup
    {
        const string Folder="Assets/Blender/Catenary/";
        [MenuItem("Tools/Line 4/Apply supplied catenary")]
        public static void Apply()
        {
            string path=Folder+"Line4_Catenary_100m_Unity.fbx";
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.isReadable=true;importer.importAnimation=false;importer.importCameras=false;importer.importLights=false;importer.addCollider=false;
            importer.SaveAndReimport();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!source)throw new InvalidOperationException("Could not import the supplied catenary model");
            var instance=UnityEngine.Object.Instantiate(source);
            try{
                var parts=instance.GetComponentsInChildren<MeshFilter>(true);
                System.IO.File.WriteAllLines("Library/CatenaryUnityParts.txt",parts.Select(p=>p.name+" / "+p.sharedMesh.name+" / "+p.sharedMesh.vertexCount));
                var contact=parts.FirstOrDefault(p=>(p.name+" "+p.sharedMesh.name).Contains("ContactWire"));
                if(!contact)throw new InvalidOperationException("Contact wire mesh not found; imported parts: "+string.Join(", ",parts.Select(p=>p.name)));
                var contactPoints=contact.sharedMesh.vertices.Select(contact.transform.TransformPoint).ToArray();
                var min=contactPoints.Aggregate(Vector3.Min);var max=contactPoints.Aggregate(Vector3.Max);
                int along=max.x-min.x>max.z-min.z?0:2;
                Vector3 forward=along==0?Vector3.right:Vector3.forward;
                Vector3 across=Vector3.Cross(Vector3.up,forward);
                float minimum=contactPoints.Min(p=>Vector3.Dot(p,forward));
                float length=contactPoints.Max(p=>Vector3.Dot(p,forward))-minimum;
                float unit=100/length;
                float spacing=contactPoints.Where(p=>Vector3.Dot(p,across)>0).Average(p=>Vector3.Dot(p,across))-
                    contactPoints.Where(p=>Vector3.Dot(p,across)<0).Average(p=>Vector3.Dot(p,across));
                float lateralShift=(TrackPath.ParallelOffset-spacing*unit)*.5f;
                float wire=contactPoints.Average(p=>p.y)*unit;
                float lift=5.67f-wire;
                var materials=new List<Material>();
                foreach(var part in parts)foreach(var paint in part.GetComponent<MeshRenderer>().sharedMaterials){
                    if(materials.Any(m=>m.name==paint.name))continue;
                    string materialPath=Folder+paint.name+".mat";
                    var stored=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                    if(!stored){stored=new Material(paint);AssetDatabase.CreateAsset(stored,materialPath);}
                    stored.SetFloat("_Glossiness",paint.name.Contains("Copper")?.38f:.24f);
                    stored.enableInstancing=true;EditorUtility.SetDirty(stored);materials.Add(stored);
                }
                var profile=AssetDatabase.LoadAssetAtPath<CatenaryProfile>("Assets/Resources/Line4Catenary.asset");
                if(!profile){profile=ScriptableObject.CreateInstance<CatenaryProfile>();AssetDatabase.CreateAsset(profile,"Assets/Resources/Line4Catenary.asset");}
                Vector3 Point(Vector3 p){
                    float height=p.y*unit;
                    float t=Mathf.Clamp01(height/2);float smooth=t*t*(3-2*t);
                    float acrossMetres=Vector3.Dot(p,across)*unit;
                    return new Vector3(acrossMetres+lateralShift*Mathf.Clamp(acrossMetres/.5f,-1,1)+2.65f,
                        height+lift-(lift+.66f)*(1-smooth),(Vector3.Dot(p,forward)-minimum)*unit);
                }
                Mesh Bake(bool distant,bool station,string name){
                    var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();
                    var faces=materials.Select(_=>new List<int>()).ToArray();
                    foreach(var part in parts){
                        bool through=part.name.Contains("ContactWire")||part.name.Contains("MessengerWire");
                        if(station&&!through&&!part.name.Contains("Droppers")&&!part.name.Contains("Clamps"))continue;
                        if(distant&&(part.name.Contains("Bolts")||part.name.Contains("Clamps")||part.name.Contains("TechnicalMarker")||part.name.Contains("Gusset")))continue;
                        var mesh=part.sharedMesh;var points=mesh.vertices;var n=mesh.normals;
                        int first=vertices.Count;
                        var matrix=part.transform.localToWorldMatrix;var normalMatrix=matrix.inverse.transpose;
                        for(int i=0;i<points.Length;i++){
                            Vector3 world=matrix.MultiplyPoint3x4(points[i]);Vector3 p=Point(world);
                            Vector3 normal=normalMatrix.MultiplyVector(n[i]);
                            float t=Mathf.Clamp01(world.y*unit/2);float derivative=1+(lift+.66f)*3*t*(1-t);
                            float lateralDerivative=Mathf.Abs(Vector3.Dot(world,across)*unit)<.5f?1+lateralShift/.5f:1;
                            normals.Add(new Vector3(Vector3.Dot(normal,across)/lateralDerivative,normal.y/derivative,Vector3.Dot(normal,forward)).normalized);
                            vertices.Add(p);uv.Add(new Vector2(p.x,p.z));
                        }
                        var paints=part.GetComponent<MeshRenderer>().sharedMaterials;
                        bool reverse=matrix.determinant<0;
                        for(int sub=0;sub<mesh.subMeshCount;sub++){
                            int slot=materials.FindIndex(m=>m.name==paints[sub].name);var triangles=mesh.GetTriangles(sub);
                            for(int i=0;i<triangles.Length;i+=3){
                                int a=first+triangles[i],b=first+triangles[i+1],c=first+triangles[i+2];
                                // The next module owns the complete support at the joint.
                                if(!through&&Mathf.Min(vertices[a].z,vertices[b].z,vertices[c].z)>99.4f)continue;
                                faces[slot].Add(a);faces[slot].Add(reverse?c:b);faces[slot].Add(reverse?b:c);
                            }
                        }
                    }
                    var result=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
                    result.SetVertices(vertices);result.SetNormals(normals);result.SetUVs(0,uv);result.subMeshCount=materials.Count;
                    for(int i=0;i<faces.Length;i++)result.SetTriangles(faces[i],i,false);
                    result.RecalculateBounds();result.RecalculateTangents();
                    string output=Folder+name+".asset";var stored=AssetDatabase.LoadAssetAtPath<Mesh>(output);
                    if(stored){EditorUtility.CopySerialized(result,stored);UnityEngine.Object.DestroyImmediate(result);EditorUtility.SetDirty(stored);}
                    else{stored=result;AssetDatabase.CreateAsset(stored,output);}
                    return stored;
                }
                profile.Materials=materials.ToArray();
                profile.Detail=Bake(false,false,"Catenary detail");profile.Distant=Bake(true,false,"Catenary distant");
                profile.StationDetail=Bake(false,true,"Station wires detail");profile.StationDistant=Bake(true,true,"Station wires distant");
                EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
                Debug.Log("Supplied 100m catenary baked. Source geometry retained; track spacing 5.3m, contact height 5.67m and foundation datum calibrated.");
            }finally{UnityEngine.Object.DestroyImmediate(instance);}
        }
    }
}
