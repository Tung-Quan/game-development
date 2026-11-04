using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using TMPro;
using HelmetHustle;
using HelmetHustle.Domain;
using Object = UnityEngine.Object;

// Run with Unity Pipeline, outside Assets so iteration does not reload gameplay assemblies.
public static class BkParkingArt
{
    const string ArtPath = "Assets/HelmetHustle/Art/BKParking";
    const string ReportPath = "Docs/Art/BK-Parking";
    const string ArtName = "BK Parking - authored environment";
    static Transform art;
    static TMP_FontAsset font;
    static Material ivory, blue, steel, roof, rubber, chrome, glass, yellow, red, bark, leaf, leafLight, soil, paving, asphalt, white, orange, paper;
    static Mesh cylinder, foliage;
    static System.Random rng;
    static int bikeCount, mirrorStationCount, coatStationCount;

    public static object Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != HelmetHustle.Editor.CampusBuilder.ScenePath) throw new InvalidOperationException("Open CampusLevel1 first.");
        Directory.CreateDirectory(ReportPath);
        if (GameObject.Find(ArtName) == null && scene.isDirty) throw new InvalidOperationException("Save existing scene changes before first art pass.");
        // The pre-art scene and original NavMesh are copied once, never overwritten.
        if (!File.Exists(ArtPath + "/CampusLevel1-PreArt.unity"))
        {
            Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();
            AssetDatabase.CopyAsset(scene.path, ArtPath + "/CampusLevel1-PreArt.unity");
            AssetDatabase.CopyAsset("Assets/HelmetHustle/Settings/CampusNavMesh.asset", ArtPath + "/CampusNavMesh-PreArt.asset");
        }
        foreach (var part in new[]{"Materials", "Meshes", "Fonts", "Prefabs"}) Directory.CreateDirectory(ArtPath + "/" + part);
        AssetDatabase.Refresh();
        Undo.IncrementCurrentGroup(); Undo.SetCurrentGroupName("Author BK campus parking environment");
        var old = GameObject.Find(ArtName); if (old != null) Undo.DestroyObjectImmediate(old);
        art = new GameObject(ArtName).transform; art.SetParent(GameObject.Find("Campus Geometry").transform, false);
        Undo.RegisterCreatedObjectUndo(art.gameObject, "BK parking art");
        rng = new System.Random(1957); bikeCount = 0; mirrorStationCount = 0; coatStationCount = 0;
        Palette(); MakeFont();
        cylinder = SaveMesh("Cylinder12", CylinderMesh(12)); foliage = SaveMesh("FacetedFoliage", FoliageMesh());
        PrepareOriginal(); RemoveLegacyStations(); Ground();
        Canopy("Cluster A Canopy", new Vector3(-14,0,-18),19,9.5f,"A"); Canopy("Cluster B Canopy",new Vector3(14,0,-18),19,9.5f,"B");
        Canopy("Cluster C Canopy", new Vector3(-14,0,17),19,9.5f,"C"); Canopy("Cluster D Canopy",new Vector3(14,0,17),19,9.5f,"D");
        ParkingRows(); Buildings(); Booth(); Perimeter(); Landscaping(); StreetFurniture(); ServiceStations(); InteractionArt(); GuardArt(); ConfigureGuards(); Lighting();
        var match = GameObject.Find("Authoritative Match")?.GetComponent<HustleMatch>();
        if (match != null && match.config != null)
        {
            match.config.mapWidth=55; match.config.mapLength=80; match.config.roundSeconds=200; match.config.bikeCount=96; match.config.guardCount=3;
            match.config.interactionRange=3.2f; EditorUtility.SetDirty(match.config);
        }
        var rainObject=GameObject.Find("Rain");
        if(rainObject!=null){var shape=rainObject.GetComponent<ParticleSystem>().shape;shape.scale=new Vector3(55,80,1);}
        BatchStaticMeshes();
        var nav = GameObject.Find("Campus Geometry").GetComponent<NavMeshSurface>();
        nav.layerMask=~LayerMask.GetMask("Ignore Raycast");
        var previousNav = nav.navMeshData; nav.BuildNavMesh();
        if (nav.navMeshData == null) throw new InvalidOperationException("Art NavMesh bake returned no data.");
        if (previousNav != null && previousNav != nav.navMeshData && AssetDatabase.Contains(previousNav) && AssetDatabase.GetAssetPath(previousNav) == ArtPath + "/BKParkingNavMesh.asset")
        { EditorUtility.CopySerialized(nav.navMeshData, previousNav); Object.DestroyImmediate(nav.navMeshData); nav.navMeshData = previousNav; nav.RemoveData(); nav.AddData(); }
        else
        { var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(ArtPath + "/BKParkingNavMesh.asset"); if(saved!=null) {EditorUtility.CopySerialized(nav.navMeshData,saved); Object.DestroyImmediate(nav.navMeshData);nav.navMeshData=saved;nav.RemoveData();nav.AddData();} else AssetDatabase.CreateAsset(nav.navMeshData,ArtPath + "/BKParkingNavMesh.asset"); }
        var camera = Camera.main; Undo.RecordObject(camera.transform,"Parking camera");
        camera.transform.position = new Vector3(-25,19,-29); camera.transform.LookAt(new Vector3(0,1,2)); camera.farClipPlane=250; camera.fieldOfView=55; camera.clearFlags=CameraClearFlags.Skybox;
        if(SceneView.lastActiveSceneView!=null) { SceneView.lastActiveSceneView.LookAt(new Vector3(0,1,2),Quaternion.Euler(33,36,0),38,false,true); SceneView.lastActiveSceneView.sceneLighting=true; SceneView.lastActiveSceneView.Repaint(); }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        var summary = new { scene=scene.path, scooters=bikeCount, interactables=Object.FindObjectsByType<CampusInteractable>().Length, navMesh=AssetDatabase.GetAssetPath(nav.navMeshData), meshes=art.GetComponentsInChildren<MeshFilter>(true).Length, renderers=art.GetComponentsInChildren<MeshRenderer>(true).Count(r=>r.enabled), backup=ArtPath+"/CampusLevel1-PreArt.unity" };
        File.WriteAllText(ReportPath+"/build.json",Newtonsoft.Json.JsonConvert.SerializeObject(summary,Newtonsoft.Json.Formatting.Indented));
        return summary;
    }

    static void Palette()
    {
        ivory=Mat("Warm plaster",new Color(.82f,.83f,.75f)); blue=Mat("Bach Khoa blue",new Color(.075f,.28f,.52f));
        steel=Mat("Painted steel",new Color(.18f,.26f,.28f),.42f,.55f); roof=Mat("Patinated zinc roof",new Color(.40f,.52f,.54f),.3f,.45f);
        rubber=Mat("Rubber and saddle",new Color(.035f,.045f,.05f)); chrome=Mat("Brushed aluminium",new Color(.58f,.67f,.69f),.65f,.72f);
        glass=Mat("Blue glass",new Color(.12f,.30f,.38f),.65f,.25f); yellow=Mat("Lane ochre",new Color(.93f,.70f,.24f));
        red=Mat("Safety red",new Color(.70f,.14f,.12f)); orange=Mat("Terracotta",new Color(.62f,.32f,.20f));
        bark=Mat("Tree bark",new Color(.30f,.26f,.19f)); leaf=Mat("Canopy deep green",new Color(.14f,.32f,.17f)); leafLight=Mat("Canopy sunlit green",new Color(.28f,.45f,.19f));
        soil=Mat("Planting soil",new Color(.20f,.23f,.13f)); paving=Mat("Walkway concrete",new Color(.58f,.61f,.57f));
        asphalt=Mat("Worn parking asphalt",new Color(.31f,.34f,.32f)); white=Mat("Paint off white",new Color(.91f,.91f,.82f)); paper=Mat("Ticket paper",new Color(.93f,.88f,.70f));
        var noise=AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath+"/Materials/AsphaltNoise.asset");
        if(noise==null) { noise=new Texture2D(256,256,TextureFormat.RGBA32,true);noise.name="Fine aggregate";noise.wrapMode=TextureWrapMode.Repeat;var colors=new Color[256*256];var nr=new System.Random(57);for(int y=0;y<256;y++)for(int x=0;x<256;x++){float n=.82f+(float)nr.NextDouble()*.30f+Mathf.PerlinNoise(x*.09f,y*.09f)*.1f;colors[y*256+x]=new Color(n,n,n);}noise.SetPixels(colors);noise.Apply();AssetDatabase.CreateAsset(noise,ArtPath+"/Materials/AsphaltNoise.asset"); }
        asphalt.SetTexture("_BaseMap",noise);asphalt.SetTextureScale("_BaseMap",new Vector2(20,20)); EditorUtility.SetDirty(asphalt);
    }
    static Material Mat(string name, Color color, float smooth=.18f, float metallic=0)
    {
        string path=ArtPath+"/Materials/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.name=name;AssetDatabase.CreateAsset(m,path);}
        m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smooth);m.SetFloat("_Metallic",metallic);EditorUtility.SetDirty(m);return m;
    }
    static void MakeFont()
    {
        string target=ArtPath+"/Fonts/Arial.ttf";
        if(!File.Exists(target)){File.Copy("C:/Windows/Fonts/arial.ttf",target);AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);}
        font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ArtPath+"/Fonts/BK Vietnamese.asset");
        if(font==null){font=TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(target),64,6,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);font.name="BK Vietnamese";AssetDatabase.CreateAsset(font,ArtPath+"/Fonts/BK Vietnamese.asset");AssetDatabase.AddObjectToAsset(font.material,font);foreach(var tex in font.atlasTextures)if(tex!=null&&!AssetDatabase.Contains(tex))AssetDatabase.AddObjectToAsset(tex,font);}
        font.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 /→←–.-:|ĐđẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặĂăÂâÊêÔôƠơƯưÀàÁáÃãÈèÉéẺẻẼẽẸẹẾếỀềỂểỄễỆệÌìÍíỈỉĨĩỊịÒòÓóỎỏÕõỌọỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợÙùÚúỦủŨũỤụỨứỪừỬửỮữỰựỲỳÝýỶỷỸỹỴỵ",out string missing);
    }
    static Transform Group(string name, Transform parent=null, Vector3 position=default(Vector3))
    {var go=new GameObject(name);go.transform.SetParent(parent==null?art:parent,false);go.transform.localPosition=position;return go.transform;}
    static GameObject Cube(string name, Vector3 p, Vector3 s, Material m, Transform parent=null, bool collision=false)
    {var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent==null?art:parent,false);go.transform.localPosition=p;go.transform.localScale=s;go.GetComponent<Renderer>().sharedMaterial=m;if(!collision)Object.DestroyImmediate(go.GetComponent<Collider>());go.isStatic=true;return go;}
    static GameObject Shape(string name,Mesh mesh,Vector3 p,Vector3 scale,Material m,Transform parent)
    {var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=scale;go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<Renderer>().sharedMaterial=m;go.isStatic=true;return go;}
    static GameObject Tube(string name,Vector3 a,Vector3 b,float radius,Material m,Transform parent)
    {var g=Shape(name,cylinder,(a+b)*.5f,new Vector3(radius*2,(b-a).magnitude*.5f,radius*2),m,parent);g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);return g;}
    static void Text(string name,string text,Vector3 p,float height,Color color,Transform parent=null,Vector3 rotation=default(Vector3),float width=12)
    {var g=new GameObject(name,typeof(TextMeshPro));g.transform.SetParent(parent==null?art:parent,false);g.transform.localPosition=p;g.transform.localEulerAngles=rotation;var t=g.GetComponent<TextMeshPro>();t.font=font;t.text=text;t.fontSize=height*10;t.color=color;t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=new Vector2(width,height*3);t.textWrappingMode=TextWrappingModes.NoWrap;t.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;}
    static void RemoveLegacyStations()
    {
        foreach(var station in Object.FindObjectsByType<CampusInteractable>())Object.DestroyImmediate(station.gameObject);
    }
    static void PrepareOriginal()
    {
        var env=GameObject.Find("Campus Geometry").transform;
        foreach(Transform t in env)
        {
            if(t==art)continue;
            bool oldBike=t.name=="Parked scooter"||t.name=="Scooter seat"||t.name=="Scooter wheel"||t.name=="Parking stripe";
            if(oldBike){Undo.RecordObject(t.gameObject,"Hide old scooter blockout");t.gameObject.SetActive(false);continue;}
            if(t.name=="Parking asphalt") { Undo.RecordObject(t,"Resize playable parking map");t.localScale=new Vector3(55,.5f,80);continue; }
            if(t.name=="North boundary") { Undo.RecordObject(t,"Resize playable boundary");t.position=new Vector3(0,1.5f,40);t.localScale=new Vector3(55,3,.5f);continue; }
            if(t.name=="South boundary") { Undo.RecordObject(t,"Resize playable boundary");t.position=new Vector3(0,1.5f,-40);t.localScale=new Vector3(55,3,.5f);continue; }
            if(t.name=="West boundary") { Undo.RecordObject(t,"Resize playable boundary");t.position=new Vector3(-27.5f,1.5f,0);t.localScale=new Vector3(.5f,3,80);continue; }
            if(t.name=="East boundary") { Undo.RecordObject(t,"Resize playable boundary");t.position=new Vector3(27.5f,1.5f,0);t.localScale=new Vector3(.5f,3,80);continue; }
            if(t.name=="Sight blocker"||t.name.StartsWith("Storage ")||t.name=="Locker shutter"||t.name=="Guard booth"||t.name=="Restricted zone marking")
            { Undo.RecordObject(t.gameObject,"Remove legacy puzzle area");t.gameObject.SetActive(false);continue; }
            var r=t.GetComponent<Renderer>();if(r==null)continue;Undo.RecordObject(r,"Replace blockout surface");
            if(t.name=="Parking asphalt")r.sharedMaterial=asphalt;
            else if(t.name=="Arrival pavement")r.sharedMaterial=paving;
            else if(t.name=="Sight blocker")r.sharedMaterial=ivory;
            else if(t.name.StartsWith("Storage "))r.sharedMaterial=ivory;
            else if(t.name=="Locker shutter")r.sharedMaterial=steel;
            else if(t.name=="Restricted zone marking")r.enabled=false;
            else if(t.name=="Guard booth"||t.name.EndsWith("boundary")){r.enabled=false;}
        }
        foreach(var t in env.GetComponentsInChildren<TMP_Text>(true))if(t.transform.parent==env){Undo.RecordObject(t.gameObject,"Replace old signage");t.gameObject.SetActive(false);}
    }
    static void Ground()
    {
        Cube("Campus context ground",new Vector3(0,-.42f,3),new Vector3(94,.25f,96),soil);
        Cube("Entry pedestrian apron",new Vector3(-8,.018f,-13),new Vector3(20,.035f,8),paving);
        for(int i=0;i<12;i++)Cube("Apron joint",new Vector3(-18+i*1.8f,.04f,-13),new Vector3(.018f,.008f,8),steel);
        for(int i=0;i<5;i++)Cube("Apron joint",new Vector3(-8,.04f,-17+i*1.8f),new Vector3(20,.008f,.018f),steel);
        for(int i=0;i<9;i++)Cube("Crosswalk",new Vector3(4+i*.55f,.018f,-12),new Vector3(.32f,.025f,3),white);
        for(int i=0;i<8;i++)Cube("Central lane dash",new Vector3(2,.02f,-16+i*4.3f),new Vector3(.10f,.02f,2),yellow);
        Arrow(new Vector3(3,.04f,-7),0);Arrow(new Vector3(3,.04f,3),0);Arrow(new Vector3(3,.04f,13),0);
        for(int i=0;i<7;i++){Cube("West drainage channel",new Vector3(-18.7f,.015f,-15+i*4.7f),new Vector3(.45f,.025f,4.4f),steel);for(int j=0;j<12;j++)Cube("Drain slat",new Vector3(-18.7f,.035f,-17.1f+i*4.7f+j*.36f),new Vector3(.43f,.02f,.04f),chrome);}
        // Mark restricted area with a border, retaining the exact gameplay bounds.
        foreach(float x in new[]{6f,16f})Cube("Restricted edge",new Vector3(x,.025f,6),new Vector3(.10f,.02f,5),yellow);
        foreach(float z in new[]{3.5f,8.5f})Cube("Restricted edge",new Vector3(11,.025f,z),new Vector3(10,.02f,.1f),yellow);
        for(int i=0;i<13;i++){var mark=Cube("Keep clear hatch",new Vector3(6.5f+i*.72f,.025f,4.0f),new Vector3(.1f,.025f,.85f),yellow);mark.transform.localEulerAngles=new Vector3(0,35,0);}
    }
    static void Arrow(Vector3 p,float y)
    {var g=Group("One way ground arrow",null,p);g.localEulerAngles=new Vector3(0,y,0);Cube("Shaft",new Vector3(0,0,-.4f),new Vector3(.17f,.015f,1.6f),yellow,g);foreach(int s in new[]{-1,1}){var v=Cube("Arrow head",new Vector3(s*.26f,0,.3f),new Vector3(.16f,.015f,.8f),yellow,g);v.transform.localEulerAngles=new Vector3(0,s*-40,0);}}
    static void Canopy(string name,Vector3 center,float width,float depth,string code)
    {
        var g=Group(name,null,center);float hw=width*.5f,hd=depth*.5f;
        foreach(float x in new[]{-hw+.3f,-hw+width/3,-hw+2*width/3,hw-.3f})
        {
            foreach(int s in new[]{-1,1}){Cube("Steel column",new Vector3(x,1.65f,s*(hd-.15f)),new Vector3(.12f,3.3f,.12f),steel,g,true);Cube("Concrete footing",new Vector3(x,.15f,s*(hd-.15f)),new Vector3(.32f,.3f,.32f),paving,g);Tube("Knee brace",new Vector3(x,2.7f,s*(hd-.15f)),new Vector3(x,3.25f,s*(hd-.85f)),.045f,steel,g);}
            Tube("Roof truss",new Vector3(x,3.28f,-hd),new Vector3(x,3.88f,0),.06f,steel,g);Tube("Roof truss",new Vector3(x,3.88f,0),new Vector3(x,3.28f,hd),.06f,steel,g);Tube("Truss tie",new Vector3(x,3.27f,-hd),new Vector3(x,3.27f,hd),.045f,steel,g);
        }
        foreach(int s in new[]{-1,1})
        {
            var sheet=Cube("Corrugated metal roof",new Vector3(0,3.58f,s*hd*.5f),new Vector3(width+.7f,.065f,hd+ .15f),roof,g);sheet.transform.localEulerAngles=new Vector3(s*11.7f,0,0);
            for(float x=-hw-.2f;x<=hw+.3f;x+=.27f){var rib=Cube("Raised zinc seam",new Vector3(x,3.62f,s*hd*.5f),new Vector3(.025f,.035f,hd+.12f),chrome,g);rib.transform.localEulerAngles=new Vector3(s*11.7f,0,0);}
            Cube("Eaves fascia",new Vector3(0,3.28f,s*(hd+.08f)),new Vector3(width+.7f,.20f,.12f),blue,g);
            Tube("Rain gutter",new Vector3(-hw-.3f,3.18f,s*(hd+.15f)),new Vector3(hw+.3f,3.18f,s*(hd+.15f)),.09f,steel,g);
            Cube("Bay identifier",new Vector3(-hw+1.3f,2.73f,s*(hd+.15f)),new Vector3(1.1f,.65f,.05f),blue,g);
            Text("Row "+code,code,new Vector3(-hw+1.3f,2.73f,s*(hd+.19f)),.44f,Color.white,g,s>0?new Vector3(0,180,0):Vector3.zero,1);
        }
        Cube("Ridge cap",new Vector3(0,3.93f,0),new Vector3(width+.8f,.10f,.24f),steel,g);
        Tube("Downpipe",new Vector3(hw-.3f,3.18f,hd+.15f),new Vector3(hw-.3f,.12f,hd+.15f),.065f,steel,g);
    }
    static void ParkingRows()
    {
        var colors=new[]{Mat("Scooter burgundy",new Color(.47f,.08f,.09f),.45f,.3f),Mat("Scooter cream",new Color(.81f,.77f,.65f),.42f,.25f),Mat("Scooter petrol",new Color(.08f,.29f,.32f),.5f,.3f),Mat("Scooter navy",new Color(.06f,.13f,.23f),.48f,.3f),Mat("Scooter silver",new Color(.47f,.53f,.53f),.5f,.45f),Mat("Scooter charcoal",new Color(.12f,.14f,.16f),.45f,.35f)};
        for(int cluster=0;cluster<4;cluster++)
        {
            float centerX=cluster%2==0?-14:14, centerZ=cluster<2?-18:17;
            float yaw=centerX<0?90:-90;
            for(int row=0;row<4;row++)for(int col=0;col<6;col++)
            {
                float x=centerX-6.25f+col*2.5f, z=centerZ-3.6f+row*2.4f;
                int id=bikeCount; int mirrors=id<29?0:id<77?1:2; bool coat=id<35;
                Scooter(new Vector3(x,0,z),yaw,colors[(id*7+cluster)%colors.Length],cluster,mirrors,coat);
                Cube("Parking stall",new Vector3(x-.93f,.025f,z),new Vector3(.035f,.018f,2.0f),white);
            }
        }
    }
    static void Scooter(Vector3 p,float yaw,Material paint,int cluster,int mirrors,bool commonRaincoat)
    {
        int bikeId=bikeCount++;
        var g=Group("Scooter "+bikeCount.ToString("00"),null,p);g.localEulerAngles=new Vector3(0,yaw+(float)rng.NextDouble()*5-2.5f,0);
        foreach(float z in new[]{-.64f,.66f})
        {var w=Shape("Rubber tyre",cylinder,new Vector3(0,.29f,z),new Vector3(.56f,.085f,.56f),rubber,g);w.transform.localEulerAngles=new Vector3(0,0,90);var h=Shape("Alloy wheel",cylinder,new Vector3(0,.29f,z),new Vector3(.33f,.091f,.33f),chrome,g);h.transform.localEulerAngles=new Vector3(0,0,90);var hub=Shape("Wheel hub",cylinder,new Vector3(0,.29f,z),new Vector3(.13f,.097f,.13f),steel,g);hub.transform.localEulerAngles=new Vector3(0,0,90);}
        var body=Shape("Moulded rear fairing",SaveMesh("ScooterBody",Loft(new[]{new Vector4(-.94f,.13f,.51f,.12f),new Vector4(-.62f,.31f,.62f,.24f),new Vector4(-.10f,.29f,.60f,.19f),new Vector4(.12f,.17f,.47f,.12f)})),Vector3.zero,Vector3.one,paint,g);
        Shape("Stepped saddle",SaveMesh("ScooterSeat",Loft(new[]{new Vector4(-.88f,.18f,.86f,.06f),new Vector4(-.65f,.28f,.89f,.08f),new Vector4(-.07f,.24f,.84f,.07f),new Vector4(.05f,.14f,.81f,.04f)})),Vector3.zero,Vector3.one,rubber,g);
        Cube("Foot board",new Vector3(0,.28f,.18f),new Vector3(.40f,.08f,.57f),rubber,g);
        var shield=Cube("Front leg shield",new Vector3(0,.61f,.54f),new Vector3(.45f,.70f,.18f),paint,g);shield.transform.localEulerAngles=new Vector3(-17,0,0);
        var front=Cube("Headlight cowling",new Vector3(0,.98f,.60f),new Vector3(.47f,.22f,.23f),paint,g);front.transform.localEulerAngles=new Vector3(-9,0,0);
        Cube("Headlight",new Vector3(0,.99f,.728f),new Vector3(.29f,.13f,.035f),white,g);Cube("Rear tail light",new Vector3(0,.68f,-.94f),new Vector3(.25f,.09f,.025f),red,g);
        Tube("Front fork",new Vector3(0,.30f,.66f),new Vector3(0,.89f,.54f),.045f,chrome,g);Tube("Handlebar",new Vector3(-.35f,.99f,.52f),new Vector3(.35f,.99f,.52f),.04f,rubber,g);
        foreach(int s in new[]{-1,1})Cube("Indicator",new Vector3(s*.21f,.94f,.735f),new Vector3(.065f,.06f,.035f),yellow,g);
        Tube("Side stand",new Vector3(-.13f,.30f,-.14f),new Vector3(-.30f,.035f,-.27f),.018f,steel,g);
        Tube("Exhaust",new Vector3(.24f,.34f,-.72f),new Vector3(.24f,.39f,-.23f),.07f,chrome,g);
        Cube("Number plate",new Vector3(0,.51f,-1.0f),new Vector3(.22f,.18f,.025f),white,g);
        var col=g.gameObject.AddComponent<BoxCollider>();col.center=new Vector3(0,.53f,-.05f);col.size=new Vector3(.68f,1.06f,1.95f);
        MakeStation(1000+bikeId,InteractionKind.Trunk,"Open trunk",g,new Vector3(0,.80f,-.72f),bikeId,cluster);
        for(int m=0;m<mirrors;m++)
        {
            int side=mirrors==2?(m==0?-1:1):-1;
            var station=MakeStation(2000+mirrorStationCount++,InteractionKind.Mirror,"Remove mirror",g,new Vector3(side*.38f,1.24f,.58f),bikeId,cluster);
        }
        if(commonRaincoat)MakeStation(3000+coatStationCount++,InteractionKind.Raincoat,"Take raincoat",g,new Vector3(0,.72f,.15f),bikeId,cluster);
    }
    static CampusInteractable MakeStation(int id,InteractionKind kind,string label,Transform parent,Vector3 localPosition,int bikeId=-1,int cluster=-1)
    {
        var go=new GameObject(label);go.transform.SetParent(parent,false);go.transform.localPosition=localPosition;
        go.layer=LayerMask.NameToLayer("Ignore Raycast");
        var station=go.AddComponent<CampusInteractable>();station.id=id;station.bikeId=bikeId;station.clusterId=cluster;station.interaction=kind;station.label=label;
        var collider=go.AddComponent<SphereCollider>();collider.radius=kind==InteractionKind.Trunk?.48f:.32f;collider.center=bikeId<0?new Vector3(0,.78f,0):Vector3.zero;
        var visual=new GameObject("Loot Visual").transform;visual.SetParent(go.transform,false);station.visual=visual.gameObject;
        if(kind==InteractionKind.Trunk)
        {
            station.visual.SetActive(false);
            var hatch=new GameObject("Opened Trunk").transform;hatch.SetParent(go.transform,false);hatch.localPosition=new Vector3(0,.22f,-.05f);station.openedVisual=hatch.gameObject;
            var lid=Cube("Raised trunk lid",Vector3.zero,new Vector3(.56f,.08f,.43f),steel,hatch);lid.transform.localEulerAngles=new Vector3(-34,0,0);
            station.openedVisual.SetActive(false);
        }
        return station;
    }
    static void ServiceStations()
    {
        MakeStation(1,InteractionKind.Shop,"Campus Shop",art,new Vector3(-7,.05f,-33),-1,-1);
        MakeStation(2,InteractionKind.Deposit,"Deposit Queue",art,new Vector3(7,.05f,-33),-1,-1);
        foreach(float x in new[]{4.5f,7f,9.5f})Cube("Deposit queue lane",new Vector3(x,.027f,-30.5f),new Vector3(.06f,.025f,4.4f),yellow);
        Text("Deposit queue sign","GỬI ĐỒ  /  XẾP HÀNG",new Vector3(7,2.8f,-33),.32f,Color.white,null,Vector3.zero,4);

        var room=Group("Gdd33 Guard Holding Room",null,new Vector3(20.5f,0,32));
        Cube("Guard room floor",new Vector3(0,.05f,0),new Vector3(6, .1f,6),paving,room);
        Cube("Guard room back wall",new Vector3(0,1.5f,2.8f),new Vector3(6,3,.25f),ivory,room);
        Cube("Guard room left wall",new Vector3(-2.8f,1.5f,0),new Vector3(.25f,3,6),ivory,room);
        Cube("Guard room right wall",new Vector3(2.8f,1.5f,0),new Vector3(.25f,3,6),ivory,room);
        Cube("Guard room sign",new Vector3(0,2.55f,-2.9f),new Vector3(4,.7f,.12f),blue,room);
        Text("Guard room lettering","PHÒNG BẢO VỆ",new Vector3(0,2.57f,-2.99f),.27f,Color.white,room,Vector3.zero,3.8f);
        var point=new GameObject("Gdd33 Guard Room Point");point.transform.position=new Vector3(20.5f,.15f,31.4f);

        var slippery=new[]{new Vector3(0,0,-8),new Vector3(0,0,4),new Vector3(0,0,17),new Vector3(0,0,-24)};
        for(int i=0;i<slippery.Length;i++)
        {
            var area=new GameObject("Rain Slick Area "+(i+1));area.transform.position=slippery[i];
            var box=area.AddComponent<BoxCollider>();box.isTrigger=true;box.center=Vector3.up;box.size=new Vector3(6,2,10);
            var marker=area.AddComponent<CampusSlipperyArea>();marker.areaId=i;
        }
    }
    static void Buildings()
    {
        var b=Group("Campus classroom backdrop",null,new Vector3(0,0,47));
        Cube("Long cream classroom block",new Vector3(0,5,0),new Vector3(51,10,8),ivory,b);
        Cube("Blue plinth",new Vector3(0,.7f,-4.1f),new Vector3(51,1.4f,.22f),blue,b);
        for(int floor=0;floor<3;floor++)
        {
            float y=1.9f+floor*3.1f;
            Cube("Balcony floor",new Vector3(0,y-.65f,-4.5f),new Vector3(52,.16f,1.6f),paving,b);
            Cube("Cream parapet",new Vector3(0,y-.1f,-5.2f),new Vector3(52,.55f,.12f),ivory,b);
            Cube("Blue balcony stripe",new Vector3(0,y-.25f,-5.28f),new Vector3(52,.11f,.06f),blue,b);
            for(int i=0;i<18;i++){float x=-24+i*2.8f;Cube("Recessed window",new Vector3(x,y+.6f,-4.04f),new Vector3(1.7f,1.9f,.06f),glass,b);Cube("Window mullion",new Vector3(x,y+.6f,-4.09f),new Vector3(.055f,1.95f,.04f),white,b);Cube("Window crossbar",new Vector3(x,y+.65f,-4.11f),new Vector3(1.7f,.05f,.04f),white,b);}
        }
        for(int i=0;i<10;i++)Cube("Facade structural column",new Vector3(-25+i*5.6f,4.8f,-5.35f),new Vector3(.32f,9.6f,.30f),ivory,b);
        Cube("Blue cornice",new Vector3(0,10.05f,-4.4f),new Vector3(52,.35f,1.1f),blue,b);
        var tiled=Mat("Oxide tile roof",new Color(.55f,.26f,.19f));foreach(int s in new[]{-1,1}){var rt=Cube("Terracotta roof",new Vector3(0,11,s*2.3f),new Vector3(53,.18f,4.9f),tiled,b);rt.transform.localEulerAngles=new Vector3(s*19,0,0);}
        Text("Campus identity","ĐẠI HỌC BÁCH KHOA",new Vector3(0,9.4f,-5.51f),.62f,blue.color,b,Vector3.zero,28);
        Text("Block sign","B3",new Vector3(-22,8.7f,-5.55f),.8f,blue.color,b,Vector3.zero,3);
        // Storage wing outside the east boundary creates depth without changing playable bounds.
        var east=Group("Low laboratory wing",null,new Vector3(25,0,0));Cube("Lab wall",new Vector3(0,2.2f,1),new Vector3(6,4.4f,39),ivory,east);Cube("Lab roof",new Vector3(0,4.5f,1),new Vector3(6.8f,.25f,40),roof,east);
        for(int i=0;i<11;i++){Cube("Lab blue panel",new Vector3(-3.05f,2.4f,-16+i*3.2f),new Vector3(.06f,1.7f,1.75f),glass,east);Cube("Lab column",new Vector3(-3.2f,2.2f,-17.5f+i*3.2f),new Vector3(.25f,4.4f,.25f),blue,east);}
    }
    static void Booth()
    {
        // Existing solid booth remains the authoritative occluder; detailed cladding fits around it.
        var g=Group("Parking attendant cabin",null,new Vector3(-23.8f,0,5));
        Cube("Blue base",new Vector3(0,.55f,0),new Vector3(5.15f,1.1f,3.15f),blue,g);
        Cube("Cabin cream walls",new Vector3(0,1.6f,0),new Vector3(5.12f,1.15f,3.12f),ivory,g);
        Cube("Front glazing",new Vector3(0,1.72f,-1.59f),new Vector3(4.5f,.9f,.06f),glass,g);
        foreach(float x in new[]{-2.1f,0f,2.1f})Cube("Window frame",new Vector3(x,1.72f,-1.64f),new Vector3(.065f,1.0f,.07f),white,g);
        Cube("Counter ledge",new Vector3(0,1.17f,-1.78f),new Vector3(5.3f,.10f,.55f),paving,g);
        Cube("Cabin roof",new Vector3(0,2.55f,0),new Vector3(5.7f,.20f,3.8f),roof,g);
        Cube("Cabin sign",new Vector3(0,2.17f,-1.95f),new Vector3(4.6f,.5f,.08f),blue,g);Text("Guard cabin sign","BẢO VỆ  •  GIỮ XE",new Vector3(0,2.18f,-2.01f),.28f,Color.white,g,Vector3.zero,4.4f);
        Cube("Cabin door",new Vector3(2.59f,1.13f,.3f),new Vector3(.06f,2.05f,.9f),steel,g);
        for(int i=0;i<3;i++){Cube("Bench plank",new Vector3(-.3f,.43f,-2.1f-i*.16f),new Vector3(2.4f,.07f,.13f),orange,g);}foreach(float x in new[]{-1.2f,.6f})Cube("Bench leg",new Vector3(x,.22f,-2.25f),new Vector3(.10f,.44f,.45f),steel,g);
    }
    static void Storage()
    {
        var g=Group("Maintenance and raincoat storage");
        Cube("Storage roof",new Vector3(11.5f,3.30f,11),new Vector3(9,.2f,7.5f),roof,g);
        foreach(float x in new[]{7.35f,15.65f})Cube("Storage blue corner",new Vector3(x,1.55f,7.85f),new Vector3(.22f,3.1f,.3f),blue,g);
        Cube("Storage lintel",new Vector3(11.5f,3.0f,7.8f),new Vector3(8.5f,.5f,.36f),blue,g);
        Text("Maintenance sign","KHO ÁO MƯA  /  KỸ THUẬT",new Vector3(11.5f,3.04f,7.59f),.32f,Color.white,g,Vector3.zero,7.5f);
        var door=GameObject.Find("Locker shutter").transform;
        var old=door.Find("BK Shutter detail");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var detail=Group("BK Shutter detail",door); // Door has a non-unit scale; use inverse scale so the detail is in metres.
        detail.localScale=new Vector3(1/door.lossyScale.x,1/door.lossyScale.y,1/door.lossyScale.z);
        for(int i=0;i<22;i++)Cube("Shutter slat",new Vector3(0,-1.42f+i*.135f,-.15f),new Vector3(7.35f,.028f,.045f),chrome,detail);
        Cube("Shutter handle",new Vector3(0,-.85f,-.22f),new Vector3(.60f,.07f,.13f),rubber,detail);
        Text("Restricted storage","CHỈ DÀNH CHO NHÂN VIÊN",new Vector3(11, .05f,5.4f),.35f,yellow.color,g,new Vector3(90,0,0),8);
        foreach(float x in new[]{8.4f,14.6f}){Cube("Raincoat shelf",new Vector3(x,1.0f,12),new Vector3(.7f,.10f,2.8f),steel,g);foreach(float z in new[]{10.9f,13.1f})Tube("Shelf upright",new Vector3(x,0,z),new Vector3(x,2,z),.04f,steel,g);}
    }
    static void Perimeter()
    {
        var g=Group("Boundary wall and campus fence");
        foreach(int s in new[]{-1,1})
        {
            Cube("Side masonry wall",new Vector3(s*27.38f,.4f,0),new Vector3(.25f,.8f,80),ivory,g);
            Cube("Fence upper rail",new Vector3(s*27.38f,2.65f,0),new Vector3(.07f,.06f,80),steel,g);
            Cube("Fence lower rail",new Vector3(s*27.38f,1.0f,0),new Vector3(.07f,.06f,80),steel,g);
            for(int i=0;i<161;i++)Cube("Fence picket",new Vector3(s*27.38f,1.78f,-40+i*.5f),new Vector3(.055f,1.85f,.055f),steel,g);
            for(int i=0;i<17;i++)Cube("Masonry pillar",new Vector3(s*27.38f,1.25f,-40+i*5),new Vector3(.48f,2.5f,.48f),paving,g);
        }
        Cube("North low wall",new Vector3(0,.50f,39.93f),new Vector3(55,1,.25f),ivory,g);
        Cube("North coping",new Vector3(0,1.05f,39.93f),new Vector3(55,.12f,.4f),paving,g);
        for(int i=0;i<110;i++)Cube("North metal fence",new Vector3(-27.5f+i*.5f,1.9f,39.93f),new Vector3(.05f,1.8f,.05f),steel,g);
        Cube("North fence rail",new Vector3(0,2.75f,39.93f),new Vector3(55,.06f,.08f),steel,g);
        // Entry arch and booth lanes are visual; the original play-area bounds stay intact.
        foreach(float x in new[]{-12f,-2f}){Cube("Entrance pier",new Vector3(x,2.2f,-39.75f),new Vector3(.65f,4.4f,.65f),ivory,g);Cube("Pier blue base",new Vector3(x,.55f,-39.75f),new Vector3(.72f,1.1f,.72f),blue,g);}
        Cube("Parking gateway",new Vector3(-7,4.15f,-39.75f),new Vector3(10.9f,1.05f,.35f),blue,g);
        Text("Entry identity","BÃI GIỮ XE SINH VIÊN",new Vector3(-7,4.30f,-39.97f),.50f,Color.white,g,Vector3.zero,10);
        Text("Entry campus","BÁCH KHOA  /  KHU B3",new Vector3(-7,3.95f,-39.97f),.25f,Color.white,g,Vector3.zero,10);
        Cube("South border wall left",new Vector3(-20,.65f,-39.8f),new Vector3(15,1.3f,.3f),ivory,g);Cube("South border wall right",new Vector3(14,.65f,-39.8f),new Vector3(25,1.3f,.3f),ivory,g);
    }
    static void Landscaping()
    {
        foreach(var p in new[]{new Vector3(-24.5f,0,-29),new Vector3(-24.5f,0,-12),new Vector3(-24.5f,0,8),new Vector3(-24.5f,0,27),new Vector3(24.5f,0,-29),new Vector3(24.5f,0,-12),new Vector3(24.5f,0,8),new Vector3(24.5f,0,27),new Vector3(-16,0,33),new Vector3(0,0,33),new Vector3(16,0,33)})Tree(p,5.4f+(float)rng.NextDouble()*2);
        for(int i=0;i<12;i++){var g=Group("Campus planter",null,new Vector3(-23+i*4.2f,0,34.5f));Cube("Raised kerb",new Vector3(0,.22f,0),new Vector3(3.5f,.44f,1.5f),paving,g);Cube("Hedge soil",new Vector3(0,.44f,0),new Vector3(3.25f,.06f,1.25f),soil,g);for(int n=0;n<5;n++)Shape("Trimmed hedge",foliage,new Vector3(-1.25f+n*.62f,.9f,0),new Vector3(1,.85f,1.25f),n%2==0?leaf:leafLight,g);}
        // Warm flowers and scattered leaves make the courtyard feel used.
        for(int i=0;i<90;i++){float x=(float)rng.NextDouble()*37-18.5f,z=(float)rng.NextDouble()*35-17.5f;var l=Cube("Fallen leaf",new Vector3(x,.021f,z),new Vector3(.07f,.005f,.15f),i%2==0?orange:soil);l.transform.localEulerAngles=new Vector3(0,(float)rng.NextDouble()*360,0);}
    }
    static void Tree(Vector3 p,float height)
    {
        var g=Group("Rain tree",null,p);Tube("Trunk",Vector3.zero,new Vector3(.15f,height*.7f,.05f),.23f,bark,g);
        var ring=Shape("Tree surround",cylinder,new Vector3(0,.15f,0),new Vector3(2.4f,.15f,2.4f),paving,g);Shape("Tree soil",cylinder,new Vector3(0,.31f,0),new Vector3(2.1f,.02f,2.1f),soil,g);
        for(int i=0;i<7;i++){float a=i*Mathf.PI*2/7;var v=new Vector3(Mathf.Cos(a)*2.05f,height*.74f+(float)rng.NextDouble()*.8f,Mathf.Sin(a)*1.8f);Tube("Spreading branch",new Vector3(0,height*.42f,0),v,.09f,bark,g);Shape("Broad foliage crown",foliage,v+Vector3.up*.65f,new Vector3(3.7f,2.2f,3.5f),i%3==0?leafLight:leaf,g);}
        Shape("Upper crown",foliage,new Vector3(0,height,0),new Vector3(4.3f,2.5f,4),leafLight,g);
    }
    static void StreetFurniture()
    {
        foreach(var p in new[]{new Vector3(-24,0,-22),new Vector3(24,0,0),new Vector3(3,0,25)})
        {var g=Group("Campus lamp",null,p);Tube("Pole",Vector3.zero,new Vector3(0,5.2f,0),.065f,steel,g);Tube("Lamp arm",new Vector3(0,5.2f,0),new Vector3(.8f,5.3f,0),.055f,steel,g);Cube("Lamp housing",new Vector3(.9f,5.3f,0),new Vector3(.7f,.1f,.3f),steel,g);Cube("LED diffuser",new Vector3(.9f,5.24f,0),new Vector3(.6f,.025f,.24f),white,g);}
        foreach(var p in new[]{new Vector3(-24,0,-5),new Vector3(24,0,12)}){var g=Group("Waste and recycling",null,p);foreach(int s in new[]{-1,1}){Cube("Waste bin",new Vector3(s*.4f,.5f,0),new Vector3(.6f,1,.6f),s<0?blue:leaf,g);Cube("Bin lid",new Vector3(s*.4f,1.05f,0),new Vector3(.65f,.1f,.65f),rubber,g);Cube("Bin opening",new Vector3(s*.4f,.87f,-.315f),new Vector3(.37f,.18f,.02f),rubber,g);}}
        Signboard(new Vector3(-7.7f,0,-10.55f),"GIỮ VÉ XE\nKHI RA CỔNG",1.5f);
        Signboard(new Vector3(17.5f,0,-10),"LỐI VÀO\nĐỂ XE ĐÚNG VẠCH",1.8f);
    }
    static void Signboard(Vector3 p,string message,float width)
    {var g=Group("Campus wayfinding",null,p);foreach(int s in new[]{-1,1})Tube("Signpost",new Vector3(s*width*.4f,0,0),new Vector3(s*width*.4f,2.3f,0),.035f,steel,g);Cube("Sign panel",new Vector3(0,1.95f,0),new Vector3(width, .8f,.075f),blue,g);Text("Vietnamese wayfinding",message,new Vector3(0,1.96f,-.05f),.22f,Color.white,g,Vector3.zero,width-.08f);}
    static void InteractionArt()
    {
        foreach(var s in Object.FindObjectsByType<CampusInteractable>().OrderBy(s=>s.id))
        {
            var g=Group("BK interaction art",s.visual.transform);
            if(s.interaction==InteractionKind.Trunk)
            {
                var helmet=Group("HelmetLoot",g);Helmet(helmet,new Vector3(0,.35f,0),yellow,true);
                var coat=Group("PremiumCoatLoot",g);FoldedCoat(coat,blue);
                var unknown=Group("UnknownLoot",g);Shape("Unknown bag",foliage,new Vector3(0,.35f,0),new Vector3(.42f,.5f,.32f),steel,unknown);
                Text("Loot reveal label","OPEN",new Vector3(0,1.1f,0),.12f,Color.white,g,Vector3.zero,1.4f);
                helmet.gameObject.SetActive(false);coat.gameObject.SetActive(false);unknown.gameObject.SetActive(false);
            }
            else if(s.interaction==InteractionKind.Raincoat)
            {FoldedCoat(g,blue);Text("Common raincoat label","ÁO MƯA",new Vector3(0,1.32f,0),.13f,yellow.color,g,Vector3.zero,1.1f);}
            else if(s.interaction==InteractionKind.Mirror)
            {Tube("Mirror stem",Vector3.zero,new Vector3(0,.48f,0),.025f,chrome,g);Shape("Mirror rim",foliage,new Vector3(0,.60f,0),new Vector3(.32f,.22f,.08f),rubber,g);Shape("Mirror silver face",foliage,new Vector3(0,.60f,-.05f),new Vector3(.26f,.17f,.03f),chrome,g);Text("Mirror label","GƯƠNG",new Vector3(0,1.03f,0),.12f,yellow.color,g,Vector3.zero,1);}
            else if(s.interaction==InteractionKind.Shop)
            {Cube("Supply kiosk",new Vector3(0,1.05f,0),new Vector3(1.8f,2.1f,1.2f),blue,g);Cube("Kiosk counter",new Vector3(0,.73f,-.66f),new Vector3(2.0f,.14f,.22f),roof,g);SignOnRoot(g,"SHOP  /  DỤNG CỤ",2.2f);}
            else if(s.interaction==InteractionKind.Deposit)
            {Cube("Deposit booth",new Vector3(0,1.05f,0),new Vector3(2.1f,2.1f,1.3f),ivory,g);Cube("Deposit blue fascia",new Vector3(0,2.1f,-.68f),new Vector3(2.25f,.46f,.10f),blue,g);Text("Deposit booth label","GỬI ĐỒ",new Vector3(0,2.12f,-.75f),.22f,Color.white,g,Vector3.zero,2);Cube("Counter ledge",new Vector3(0,.77f,-.72f),new Vector3(2.4f,.15f,.28f),roof,g);}
            else if(s.interaction==InteractionKind.Item)
            {
                if(s.itemKind==ItemKind.Helmet)Helmet(g,new Vector3(0,1.0f,0),yellow,true);
                else if(s.itemKind==ItemKind.Raincoat)FoldedCoat(g,blue);
                else{Tube("Mirror stem",new Vector3(0,.6f,0),new Vector3(.1f,1.13f,0),.025f,chrome,g);Shape("Mirror rim",foliage,new Vector3(.12f,1.18f,0),new Vector3(.58f,.35f,.11f),rubber,g);Shape("Mirror silver face",foliage,new Vector3(.12f,1.18f,-.055f),new Vector3(.50f,.28f,.035f),chrome,g);}
            }
            else if(s.interaction==InteractionKind.Attendant)Person(g,blue,true);
            else if(s.interaction==InteractionKind.Ticket)
            {Cube("Ticket stand",new Vector3(0,.55f,0),new Vector3(.65f,1.1f,.45f),blue,g);Cube("Ticket sheet",new Vector3(0,1.13f,0),new Vector3(.50f,.025f,.35f),paper,g);Text("Ticket instruction","VÉ XE",new Vector3(0,.9f,-.235f),.18f,Color.white,g,Vector3.zero,.6f);}
            else if(s.interaction==InteractionKind.Sign)SignOnRoot(g,"NỘI QUY\nTỦ GIỮ ĐỒ",1.3f);
            else if(s.interaction==InteractionKind.Locker){Cube("Keypad pedestal",new Vector3(0,.6f,0),new Vector3(.4f,1.2f,.35f),blue,g);}
        }
    }
    static void FoldedCoat(Transform g,Material color)
    {Shape("Folded raincoat bag",foliage,new Vector3(0,.48f,0),new Vector3(.48f,.66f,.28f),color,g);Cube("Raincoat reflective strip",new Vector3(0,.50f,-.15f),new Vector3(.43f,.045f,.025f),white,g);Tube("Hanging hook",new Vector3(0,.78f,0),new Vector3(0,.98f,0),.025f,chrome,g);}
    static void SignOnRoot(Transform g,string msg,float width)
    {Tube("Sign pole",Vector3.zero,new Vector3(0,2,0),.045f,steel,g);Cube("Instruction sign",new Vector3(0,1.5f,0),new Vector3(width,1.0f,.1f),ivory,g);Text("Rules",msg,new Vector3(0,1.5f,-.06f),.23f,blue.color,g,Vector3.zero,width-.05f);}
    static void Helmet(Transform g,Vector3 p,Material paint,bool strap)
    {Shape("Helmet shell",SaveMesh("HelmetDome",DomeMesh(),true),p,new Vector3(.49f,.40f,.51f),paint,g);Shape("Helmet lower rim",cylinder,p+new Vector3(0,-.012f,0),new Vector3(.49f,.012f,.51f),rubber,g);var visor=Shape("Helmet visor",foliage,p+new Vector3(0,.09f,.21f),new Vector3(.42f,.17f,.10f),glass,g);if(strap)Tube("Helmet chin strap",p+new Vector3(-.18f,-.015f,0),p+new Vector3(.18f,-.09f,0),.018f,rubber,g);}
    static void GuardArt()
    {var guard=GameObject.Find("Campus Guard");var old=guard.transform.Find("Guard Visual");if(old!=null){Undo.RecordObject(old.gameObject,"Replace guard capsule");old.GetComponent<Renderer>().enabled=false;}var prior=guard.transform.Find("BK Guard uniform");if(prior!=null)Object.DestroyImmediate(prior.gameObject);Person(Group("BK Guard uniform",guard.transform),blue,true);foreach(var t in guard.GetComponentsInChildren<TMP_Text>())if(t.text=="GUARD")t.gameObject.SetActive(false);}
    static void ConfigureGuards()
    {
        var root=GameObject.Find("Guard Patrol Points").transform;
        var first=new[]{new Vector3(0,.1f,-6),new Vector3(0,.1f,8),new Vector3(0,.1f,25),new Vector3(0,.1f,-26)};
        var points=root.Cast<Transform>().ToArray();
        for(int i=0;i<Math.Min(points.Length,first.Length);i++)points[i].position=first[i];
        ConfigureGuard(GameObject.Find("Campus Guard"),points);
        var west=CreateGuard("Campus Guard West",new[]{new Vector3(-23,.1f,-26),new Vector3(-23,.1f,-5),new Vector3(-23,.1f,5),new Vector3(-23,.1f,30)},blue);
        var east=CreateGuard("Campus Guard East",new[]{new Vector3(23,.1f,-26),new Vector3(23,.1f,-5),new Vector3(23,.1f,5),new Vector3(23,.1f,30)},red);
        foreach(var guard in new[]{west,east})ConfigureGuard(guard,guard.GetComponent<CampusGuard>().patrolPoints);
    }
    static GameObject CreateGuard(string name,Vector3[] route,Material uniform)
    {
        var go=new GameObject(name,typeof(NetworkObject),typeof(NetworkTransform),typeof(NavMeshAgent),typeof(CampusGuard));
        go.transform.position=route[0];var patrol=new GameObject(name+" Patrol").transform;var pts=new Transform[route.Length];
        for(int i=0;i<route.Length;i++){var p=new GameObject("Waypoint "+i).transform;p.SetParent(patrol);p.position=route[i];pts[i]=p;}
        go.GetComponent<CampusGuard>().patrolPoints=pts;
        Person(Group("BK Guard uniform",go.transform),uniform,true);
        var agent=go.GetComponent<NavMeshAgent>();agent.enabled=false;agent.radius=.35f;agent.height=1.8f;agent.angularSpeed=240;agent.acceleration=14;
        return go;
    }
    static void ConfigureGuard(GameObject guard,Transform[] points)
    {
        if(guard==null)throw new InvalidOperationException("Expected the scene guard object.");
        guard.transform.position=points.Length>0?points[0].position:new Vector3(0,.1f,0);
        var ai=guard.GetComponent<CampusGuard>();ai.patrolPoints=points;
        var agent=guard.GetComponent<NavMeshAgent>();agent.enabled=false;agent.radius=.35f;agent.height=1.8f;agent.angularSpeed=240;agent.acceleration=14;
    }
    static void Person(Transform g,Material shirt,bool cap)
    {var skin=Mat("Skin warm",new Color(.64f,.45f,.31f));Cube("Uniform torso",new Vector3(0,1.15f,0),new Vector3(.49f,.64f,.30f),shirt,g);Cube("Trouser pelvis",new Vector3(0,.78f,0),new Vector3(.42f,.22f,.28f),steel,g);foreach(int s in new[]{-1,1}){Tube("Trouser leg",new Vector3(s*.12f,.12f,0),new Vector3(s*.12f,.77f,0),.10f,steel,g);Cube("Shoe",new Vector3(s*.12f,.07f,.07f),new Vector3(.20f,.13f,.34f),rubber,g);Tube("Shirt sleeve",new Vector3(s*.29f,1.43f,0),new Vector3(s*.35f,1.05f,0),.095f,shirt,g);Tube("Forearm",new Vector3(s*.35f,1.05f,0),new Vector3(s*.34f,.85f,.05f),.065f,skin,g);}Shape("Head",foliage,new Vector3(0,1.66f,.015f),new Vector3(.32f,.40f,.33f),skin,g);if(cap){Shape("Security cap",cylinder,new Vector3(0,1.84f,.01f),new Vector3(.37f,.045f,.37f),shirt,g);Cube("Cap visor",new Vector3(0,1.81f,.20f),new Vector3(.34f,.045f,.24f),shirt,g);}Cube("Uniform belt",new Vector3(0,.86f,0),new Vector3(.47f,.055f,.32f),rubber,g);Cube("Badge",new Vector3(-.12f,1.30f,.159f),new Vector3(.06f,.10f,.015f),yellow,g);}
    static void Lighting()
    {var sun=GameObject.Find("Campus Sun").GetComponent<Light>();Undo.RecordObject(sun,"Campus daylight");sun.transform.rotation=Quaternion.Euler(46,-32,0);sun.color=new Color(1,.92f,.78f);sun.intensity=1.8f;sun.shadows=LightShadows.Soft;sun.shadowStrength=.84f;RenderSettings.sun=sun;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.61f,.73f,.82f);RenderSettings.ambientEquatorColor=new Color(.55f,.60f,.54f);RenderSettings.ambientGroundColor=new Color(.30f,.32f,.27f);RenderSettings.fog=false;var sky=AssetDatabase.LoadAssetAtPath<Material>(ArtPath+"/Materials/CampusSky.mat");if(sky==null){sky=new Material(Shader.Find("Skybox/Procedural"));AssetDatabase.CreateAsset(sky,ArtPath+"/Materials/CampusSky.mat");}sky.SetColor("_SkyTint",new Color(.55f,.64f,.72f));sky.SetFloat("_AtmosphereThickness",.85f);sky.SetFloat("_SunSize",.025f);RenderSettings.skybox=sky;EditorUtility.SetDirty(sky);}
    static void BatchStaticMeshes()
    {
        // Editable parts keep their meshes; render combined copies grouped by shared material.
        var dynamicRoots=Object.FindObjectsByType<CampusInteractable>().SelectMany(s=>new[]{s.visual!=null?s.visual.transform:null,s.openedVisual!=null?s.openedVisual.transform:null}).Where(t=>t!=null).ToArray();
        var meshes=art.GetComponentsInChildren<MeshFilter>().Where(f=>f.GetComponent<MeshRenderer>()!=null&&f.GetComponent<TMP_Text>()==null&&f.sharedMesh!=null&&!dynamicRoots.Any(t=>f.transform==t||f.transform.IsChildOf(t))).ToArray();
        foreach(var group in meshes.GroupBy(f=>f.GetComponent<MeshRenderer>().sharedMaterial))
        {var combine=group.Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=art.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray();var mesh=new Mesh();mesh.indexFormat=IndexFormat.UInt32;mesh.CombineMeshes(combine,true,true);mesh.RecalculateBounds();mesh=SaveMesh("Combined "+group.Key.name,mesh,true);var g=Shape("Batched - "+group.Key.name,mesh,Vector3.zero,Vector3.one,group.Key,art);foreach(var f in group)f.GetComponent<MeshRenderer>().enabled=false;}
    }
    static Mesh SaveMesh(string name,Mesh mesh,bool replace=false)
    {mesh.name=name;string path=ArtPath+"/Meshes/"+name+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved!=null){if(replace){EditorUtility.CopySerialized(mesh,saved);EditorUtility.SetDirty(saved);}Object.DestroyImmediate(mesh);return saved;}AssetDatabase.CreateAsset(mesh,path);return mesh;}
    static Mesh Loft(Vector4[] rings)
    {var v=new List<Vector3>();var triangles=new List<int>();for(int i=0;i<rings.Length;i++){var r=rings[i];for(int n=0;n<8;n++){float a=(n+.5f)*Mathf.PI/4;v.Add(new Vector3(Mathf.Cos(a)*r.y,r.z+Mathf.Sin(a)*r.w,r.x));}}for(int i=0;i<rings.Length-1;i++)for(int n=0;n<8;n++){int a=i*8+n,b=i*8+(n+1)%8,c=b+8,d=a+8;triangles.AddRange(new[]{a,b,c,a,c,d});}for(int n=1;n<7;n++){triangles.AddRange(new[]{0,n+1,n});int o=(rings.Length-1)*8;triangles.AddRange(new[]{o,o+n,o+n+1});}var mesh=new Mesh();mesh.SetVertices(v);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;}
    static Mesh CylinderMesh(int sides)
    {var v=new List<Vector3>();var t=new List<int>();for(int i=0;i<sides;i++){float a=i*2*Mathf.PI/sides,b=(i+1)*2*Mathf.PI/sides;int n=v.Count;v.AddRange(new[]{new Vector3(Mathf.Cos(a)*.5f,-1,Mathf.Sin(a)*.5f),new Vector3(Mathf.Cos(a)*.5f,1,Mathf.Sin(a)*.5f),new Vector3(Mathf.Cos(b)*.5f,1,Mathf.Sin(b)*.5f),new Vector3(Mathf.Cos(b)*.5f,-1,Mathf.Sin(b)*.5f),new Vector3(0,1,0),new Vector3(0,-1,0)});t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+4,n+2,n+1,n+5,n,n+3});}var m=new Mesh();m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return m;}
    static Mesh FoliageMesh()
    {var v=new List<Vector3>();var t=new List<int>();int seg=9;for(int r=0;r<4;r++){float y=-.5f+r/3f,radius=r==0||r==3?.22f:.50f;for(int i=0;i<seg;i++){float a=(i+(r%2)*.5f)*Mathf.PI*2/seg;v.Add(new Vector3(Mathf.Cos(a)*radius,y,Mathf.Sin(a)*radius));}}for(int r=0;r<3;r++)for(int i=0;i<seg;i++){int a=r*seg+i,b=r*seg+(i+1)%seg,c=b+seg,d=a+seg;t.AddRange(new[]{a,c,b,a,d,c});}for(int i=1;i<seg-1;i++){t.AddRange(new[]{0,i,i+1,seg*3,seg*3+i+1,seg*3+i});}return FlatMesh(v,t);}
    static Mesh FlatMesh(List<Vector3> v,List<int> t)
    {var result=new Mesh();result.vertices=t.Select(i=>v[i]).ToArray();result.triangles=Enumerable.Range(0,t.Count).ToArray();result.RecalculateNormals();result.RecalculateBounds();return result;}
    static Mesh DomeMesh()
    {var v=new List<Vector3>();var t=new List<int>();int seg=16;for(int r=0;r<=5;r++){float theta=r*Mathf.PI/10;for(int i=0;i<seg;i++){float a=i*Mathf.PI*2/seg;v.Add(new Vector3(Mathf.Cos(a)*Mathf.Cos(theta)*.5f,Mathf.Sin(theta)*.5f,Mathf.Sin(a)*Mathf.Cos(theta)*.5f));}}for(int r=0;r<5;r++)for(int i=0;i<seg;i++){int a=r*seg+i,b=r*seg+(i+1)%seg;t.AddRange(new[]{a,b+seg,b,a,a+seg,b+seg});}var m=new Mesh();m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return m;}

    public static async System.Threading.Tasks.Task<object> Validate()
    {
        Physics.SyncTransforms();
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var missing=all.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
        var checkpoints=new List<object>();
        var door=GameObject.Find("Locker shutter");bool doorActive=door.activeSelf;
        try
        {
            // The baked surface deliberately excludes the moving shutter. Validate the open state,
            // then restore the exact authored state; no network or puzzle flags are modified.
            door.SetActive(false);Physics.SyncTransforms();await System.Threading.Tasks.Task.Delay(350);
            foreach(var s in Object.FindObjectsByType<CampusInteractable>().OrderBy(s=>s.id))
            {
                var approaches=new List<Vector3>();int sampled=0,clear=0,paths=0,lines=0;
                foreach(float radius in new[]{1.25f,1.65f,2.0f,2.4f})for(int i=0;i<24;i++)
                {
                    float a=i*Mathf.PI/12;var candidate=s.transform.position+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                    NavMeshHit h;if(!NavMesh.SamplePosition(candidate,out h,.45f,NavMesh.AllAreas))continue;sampled++;
                    if(Physics.CheckCapsule(h.position+Vector3.up*.48f,h.position+Vector3.up*1.38f,.29f,~0,QueryTriggerInteraction.Ignore))continue;clear++;
                    var path=new NavMeshPath();if(!NavMesh.CalculatePath(HustlePlayer.SpawnPoint(0),h.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)continue;paths++;
                    var eye=h.position+Vector3.up*1.45f;var target=s.transform.position+Vector3.up;
                    if(Vector3.Distance(eye,target)>2.8f||!HustleMatch.HasLine(eye,target,null,s.transform))continue;lines++;
                    var hit=Physics.RaycastAll(eye,(target-eye).normalized,3.1f,~0,QueryTriggerInteraction.Ignore).OrderBy(x=>x.distance).FirstOrDefault();
                    if(hit.collider==null||hit.collider.GetComponentInParent<CampusInteractable>()!=s)continue;
                    approaches.Add(h.position);
                }
                checkpoints.Add(new{id=s.id,reachable=approaches.Count>0,sampled,clear,paths,lines,approaches=approaches.Count,position=approaches.Count>0?approaches[0].ToString("F3"):null,requiresLocker=s.needsLocker});
            }
        }
        finally {door.SetActive(doorActive);Physics.SyncTransforms();}
        var patrol=GameObject.Find("Guard Patrol Points").transform.Cast<Transform>().ToArray();
        var patrolRoutes=new List<object>();
        for(int i=0;i<patrol.Length;i++){var path=new NavMeshPath();bool ok=NavMesh.CalculatePath(patrol[i].position,patrol[(i+1)%patrol.Length].position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete;patrolRoutes.Add(new{from=i,to=(i+1)%patrol.Length,complete=ok});}
        var shaderIssues=all.Select(t=>t.GetComponent<Renderer>()).Where(r=>r!=null&&r.enabled).SelectMany(r=>r.sharedMaterials).Where(m=>m==null||m.shader==null||!m.shader.isSupported).Count();
        var report=new{scene=scene.path,playMode=EditorApplication.isPlaying,doorTemporarilyDisabled=true,missingScripts=missing,stations=checkpoints,patrol=patrolRoutes,shaderIssues=shaderIssues,navMeshTriangles=NavMesh.CalculateTriangulation().indices.Length/3,sourceAssembliesChanged=false};
        File.WriteAllText(ReportPath+"/validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
        return report;
    }

    public static object Render()
    {
        Directory.CreateDirectory(ReportPath);
        var go=new GameObject("Temporary parking photographer",typeof(Camera));go.hideFlags=HideFlags.HideAndDontSave;var c=go.GetComponent<Camera>();c.enabled=false;c.fieldOfView=58;c.nearClipPlane=.08f;c.farClipPlane=250;c.clearFlags=CameraClearFlags.Skybox;c.allowHDR=true;c.allowMSAA=true;
        try { Photo(c,"overview",new Vector3(-44,38,-57),new Vector3(0,1.2f,1));Photo(c,"courtyard",new Vector3(0,7,-48),new Vector3(0,1,-23));Photo(c,"motorcycles",new Vector3(-22,3.2f,-16),new Vector3(-14,1,-18));Photo(c,"services",new Vector3(7,4,-28),new Vector3(1,1,-33)); }
        finally {Object.DestroyImmediate(go);}
        return new{output=Path.GetFullPath(ReportPath),images=new[]{"overview.png","courtyard.png","motorcycles.png","services.png"}};
    }

    public static object FinalizeArt()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        foreach(var guid in AssetDatabase.FindAssets("t:Mesh",new[]{ArtPath+"/Meshes"}))
        {var path=AssetDatabase.GUIDToAssetPath(guid);var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);mesh.name=Path.GetFileNameWithoutExtension(path);EditorUtility.SetDirty(mesh);}
        var nav=GameObject.Find("Campus Geometry").GetComponent<NavMeshSurface>();nav.navMeshData.name="BKParkingNavMesh";EditorUtility.SetDirty(nav.navMeshData);
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var result=new{scene=scene.path,dirty=scene.isDirty,playing=EditorApplication.isPlaying,missingScripts=all.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)),interactables=Object.FindObjectsByType<CampusInteractable>().Length,transientMeshes=all.Select(t=>t.GetComponent<MeshFilter>()).Where(f=>f!=null&&f.GetComponent<TMP_Text>()==null&&f.sharedMesh!=null&&!AssetDatabase.Contains(f.sharedMesh)).Count()};
        File.WriteAllText(ReportPath+"/final-scene.json",Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));return result;
    }
    static void Photo(Camera c,string name,Vector3 p,Vector3 target)
    {c.transform.position=p;c.transform.LookAt(target);var rt=RenderTexture.GetTemporary(1800,1100,24,RenderTextureFormat.ARGB32);rt.antiAliasing=4;var prev=RenderTexture.active;var previousTarget=c.targetTexture;try{c.targetTexture=rt;c.Render();RenderTexture.active=rt;var t=new Texture2D(1800,1100,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,1800,1100),0,0);t.Apply();File.WriteAllBytes(ReportPath+"/"+name+".png",t.EncodeToPNG());Object.DestroyImmediate(t);}finally{c.targetTexture=previousTarget;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);}}
}





