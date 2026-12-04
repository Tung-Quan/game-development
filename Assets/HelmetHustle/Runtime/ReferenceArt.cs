using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace HelmetHustle
{
    // Cosmetic preview only: authored colliders, interaction IDs and network state stay intact.
    public static class ReferenceArt
    {
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        static void Loaded(Scene scene, LoadSceneMode mode) { if (scene.name == "CampusLevel1") Apply(); }
        static Material Mat(string hex, float metal = 0)
        {
            if (materials.TryGetValue(hex, out var m) && m != null) return m;
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Reference art " + hex, color = c, enableInstancing = true };
            m.SetFloat("_Smoothness", .48f); m.SetFloat("_Metallic", metal); materials[hex] = m; return m;
        }
        static Transform Group(Transform parent, string name)
        { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
        static Transform Part(Transform p, string name, PrimitiveType shape, Vector3 pos, Vector3 scale, string color)
        {
            if (!meshes.TryGetValue(shape, out var mesh) || mesh == null)
            { var sample = GameObject.CreatePrimitive(shape); sample.SetActive(false); mesh = sample.GetComponent<MeshFilter>().sharedMesh; meshes[shape] = mesh; Object.DestroyImmediate(sample); }
            var t = Group(p, name); t.localPosition = pos; t.localScale = scale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mat(color, color == "BCCDD5" ? .75f : 0); return t;
        }
        static Transform Box(Transform p, string n, Vector3 pos, Vector3 size, string c) => Part(p,n,PrimitiveType.Cube,pos,size,c);
        static Transform Ball(Transform p, string n, Vector3 pos, Vector3 size, string c) => Part(p,n,PrimitiveType.Sphere,pos,size,c);
        static void Rod(Transform p, string n, Vector3 a, Vector3 b, float r, string c)
        { var t = Part(p,n,PrimitiveType.Cylinder,(a+b)*.5f,new Vector3(r*2,(b-a).magnitude*.5f,r*2),c); t.localRotation = Quaternion.FromToRotation(Vector3.up,b-a); }
        static void Hide(Transform t) { foreach(var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false; }
        public static void Apply()
        {
            var stations = Object.FindObjectsByType<CampusInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var bikes = new HashSet<Transform>(); int count = 0;
            foreach (var s in stations)
            {
                if (s.bikeId >= 0 && s.interaction == InteractionKind.Trunk && bikes.Add(s.transform.parent))
                {
                    var bike = s.transform.parent;
                    if (bike.Find("Reference vehicle") != null) continue;
                    // Only direct body meshes: loot renderers retain independent availability.
                    foreach (Transform child in bike) if (child.GetComponent<CampusInteractable>() == null) Hide(child);
                    // The saddle is built on its own front hinge, outside the merged body, so it can lift (TrunkPresentation).
                    var hinge = Group(bike,"Seat hinge"); hinge.localPosition = SeatHinge;
                    Vehicle(Group(bike,"Reference vehicle"),s.bikeId % 3 == 1,hinge); count++;
                    var well = Ball(bike,"Trunk well",new Vector3(0,.80f,-.45f),new Vector3(.42f,.12f,.70f),"1A2026"); well.gameObject.SetActive(false);
                    var anchor = Group(bike,"Trunk loot"); anchor.localPosition = new Vector3(0,.868f,-.45f);
                    TrunkPresentation.Attach(s,hinge,well.gameObject,anchor);
                }
                if (s.visual == null || s.visual.transform.Find("Reference details") != null) continue;
                if (s.interaction == InteractionKind.Shop || s.interaction == InteractionKind.Deposit)
                { Hide(s.visual.transform); Store(Group(s.visual.transform,"Reference details"),s.interaction == InteractionKind.Deposit); }
                else if (s.interaction == InteractionKind.Mirror)
                {
                    Hide(s.visual.transform); var g = Group(s.visual.transform,"Reference details");
                    Rod(g,"Chrome stalk",new Vector3(0,-.25f,0),new Vector3(0,.14f,0),.018f,"BCCDD5");
                    Ball(g,"Mirror rim",new Vector3(0,.21f,0),new Vector3(.24f,.19f,.065f),"243744");
                    Ball(g,"Mirror glass",new Vector3(0,.21f,-.031f),new Vector3(.20f,.15f,.013f),"A4D3E0");
                }
                if (s.interaction == InteractionKind.Raincoat)
                { Hide(s.visual.transform); FoldedCoat(Group(s.visual.transform,"Reference details"),.04f); }
                foreach(var text in s.visual.GetComponentsInChildren<TMP_Text>(true))
                    if (text.name == "Mirror label" || text.name == "Common raincoat label" || text.name == "Loot reveal label") text.gameObject.SetActive(false);
            }
            Debug.Log("ReferenceArt: " + count + " vehicle bodies upgraded; interaction state preserved.");
        }
        static void FoldedCoat(Transform p, float y)
        {
            Ball(p,"Folded raincoat bag",new Vector3(0,y,0),new Vector3(.36f,.13f,.29f),"376FA4");
            Box(p,"Folded seam",new Vector3(0,y+.055f,0),new Vector3(.29f,.014f,.23f),"376FA4");
            Box(p,"Reflective band",new Vector3(0,y+.066f,0),new Vector3(.06f,.014f,.22f),"BCCDD5");
            Rod(p,"Carry loop",new Vector3(-.07f,y,-.14f),new Vector3(.07f,y,-.14f),.012f,"243744");
        }
        static Mesh tyreMesh;
        static Transform Ring(Transform parent, string name, Vector3 pos, Vector3 scale, string color)
        {
            if(tyreMesh==null)
            {
                const int around=32, tube=12;var vertices=new Vector3[(around+1)*(tube+1)];var uv=new Vector2[vertices.Length];var triangles=new int[around*tube*6];int index=0;
                for(int a=0;a<=around;a++) for(int b=0;b<=tube;b++)
                {float u=a*Mathf.PI*2/around,v=b*Mathf.PI*2/tube;int i=a*(tube+1)+b;float r=.39f+.11f*Mathf.Cos(v);vertices[i]=new Vector3(.11f*Mathf.Sin(v),r*Mathf.Sin(u),r*Mathf.Cos(u));uv[i]=new Vector2((float)a/around,(float)b/tube);}
                for(int a=0;a<around;a++)for(int b=0;b<tube;b++)
                {int i=a*(tube+1)+b,j=i+tube+1;triangles[index++]=i;triangles[index++]=i+1;triangles[index++]=j;triangles[index++]=i+1;triangles[index++]=j+1;triangles[index++]=j;}
                tyreMesh=new Mesh{name="Rounded wheel ring"};tyreMesh.vertices=vertices;tyreMesh.uv=uv;tyreMesh.triangles=triangles;tyreMesh.RecalculateNormals();tyreMesh.RecalculateBounds();
            }
            var t=Group(parent,name);t.localPosition=pos;t.localScale=scale;t.gameObject.AddComponent<MeshFilter>().sharedMesh=tyreMesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Mat(color);return t;
        }
        // Front edge of the saddle, where a scooter seat is hinged (vehicle space).
        static readonly Vector3 SeatHinge = new Vector3(0,.875f,.03f);

        // Presentation-only trunk contents (built once per bike on first reveal): no colliders, no network identity.
        // Part names match LootTierPalette.TintedParts so the revealed tier tints them.
        public static GameObject TrunkLoot(Transform anchor, Domain.ItemKind kind)
        {
            var g = Group(anchor, kind + " in trunk");
            if (kind == Domain.ItemKind.Helmet)
            {
                Ball(g,"Helmet shell",new Vector3(0,.10f,-.02f),new Vector3(.30f,.25f,.33f),"F2C230");
                Box(g,"Helmet rim",new Vector3(0,.005f,-.02f),new Vector3(.29f,.03f,.32f),"202B34");
                Ball(g,"Helmet visor",new Vector3(0,.11f,.12f),new Vector3(.24f,.11f,.07f),"243744");
                Rod(g,"Chin strap",new Vector3(-.12f,.01f,-.02f),new Vector3(.12f,.01f,.06f),.01f,"202B34");
            }
            else if (kind == Domain.ItemKind.Raincoat)
            {
                Ball(g,"Folded raincoat bag",new Vector3(0,.06f,0),new Vector3(.34f,.12f,.44f),"376FA4");
                Box(g,"Folded seam",new Vector3(0,.11f,0),new Vector3(.27f,.014f,.36f),"376FA4");
                Box(g,"Reflective band",new Vector3(0,.122f,.06f),new Vector3(.30f,.014f,.05f),"BCCDD5");
            }
            g.gameObject.SetActive(false);
            return g.gameObject;
        }

        static void Vehicle(Transform p, bool moto, Transform seat)
        {
            string paint = moto ? "F4A52B" : "BD2536", rubber = "202B34", chrome = "BCCDD5";
            foreach(float z in new[]{-.64f,.66f})
            {
                Ring(p,"Tyre",new Vector3(0,.29f,z),new Vector3(.82f,.57f,.57f),rubber);
                Ring(p,"Alloy",new Vector3(0,.29f,z),new Vector3(.68f,.40f,.40f),chrome);
                var hub=Part(p,"Hub",PrimitiveType.Cylinder,new Vector3(0,.29f,z),new Vector3(.16f,.103f,.16f),paint); hub.localEulerAngles=new Vector3(0,0,90);
                Ball(p,"Rounded mudguard",new Vector3(0,.53f,z),new Vector3(.34f,.17f,.67f),paint);
                for(int side=-1;side<=1;side+=2)
                for(int spoke=0;spoke<6;spoke++)
                { float a=spoke*Mathf.PI/3; Rod(p,"Spoke",new Vector3(side*.075f,.29f,z),new Vector3(side*.075f,.29f+Mathf.Sin(a)*.18f,z+Mathf.Cos(a)*.18f),.014f,rubber); }
            }
            Ball(p,"Rear fairing",new Vector3(0,.61f,-.51f),new Vector3(.59f,.49f,.92f),paint);
            Ball(seat,"Padded saddle",new Vector3(0,.87f,-.43f)-SeatHinge,new Vector3(.53f,.15f,.93f),rubber);
            Box(seat,"Saddle seam",new Vector3(0,.835f,-.42f)-SeatHinge,new Vector3(.49f,.025f,.77f),"68424A");
            Box(p,"Footboard",new Vector3(0,.31f,.10f),new Vector3(.45f,.07f,.64f),rubber);
            if(moto)
            {
                Ball(p,"Fuel tank",new Vector3(0,.79f,.14f),new Vector3(.49f,.39f,.62f),paint);
                Ball(p,"Engine",new Vector3(0,.49f,.02f),new Vector3(.31f,.38f,.36f),chrome);
                for(int i=0;i<5;i++) Box(p,"Cooling fin",new Vector3(0,.39f+i*.046f,.02f),new Vector3(.36f,.018f,.31f),rubber);
            }
            else
            {
                var shield=Ball(p,"Rounded leg shield",new Vector3(0,.63f,.44f),new Vector3(.53f,.76f,.23f),paint); shield.localEulerAngles=new Vector3(-15,0,0);
                Box(p,"Front chrome strip",new Vector3(0,.66f,.568f),new Vector3(.055f,.39f,.02f),chrome);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Rod(p,"Fork",new Vector3(side*.11f,.29f,.66f),new Vector3(side*.11f,.96f,.48f),.031f,chrome);
                Rod(p,"Handlebar",new Vector3(0,1.02f,.48f),new Vector3(side*.34f,1.05f,.43f),.027f,chrome);
                Rod(p,"Grip",new Vector3(side*.26f,1.05f,.43f),new Vector3(side*.37f,1.05f,.43f),.039f,rubber);
                Ball(p,"Amber indicator",new Vector3(side*.22f,.96f,.65f),new Vector3(.085f,.065f,.065f),"FFBD3F");
                Rod(p,"Rear rack",new Vector3(side*.22f,.88f,-.7f),new Vector3(side*.22f,.87f,-.96f),.017f,chrome);
            }
            Rod(p,"Rack rail",new Vector3(-.22f,.87f,-.96f),new Vector3(.22f,.87f,-.96f),.017f,chrome);
            Ball(p,"Lamp housing",new Vector3(0,1.01f,.57f),new Vector3(.36f,.31f,.27f),paint);
            Ball(p,"Headlight bezel",new Vector3(0,1.01f,.69f),new Vector3(.27f,.27f,.055f),chrome);
            Ball(p,"Headlight lens",new Vector3(0,1.01f,.72f),new Vector3(.23f,.23f,.03f),moto?"80D8F0":"F4F0D9");
            Rod(p,"Exhaust",new Vector3(.27f,.32f,-.91f),new Vector3(.27f,.35f,-.25f),.055f,chrome);
            Box(p,"Tail lamp",new Vector3(0,.65f,-.97f),new Vector3(.22f,.08f,.035f),"F55743");
            Box(p,"Plate",new Vector3(0,.48f,-.97f),new Vector3(.21f,.15f,.025f),"F1EEDD");
            Rod(p,"Stand",new Vector3(-.15f,.3f,-.15f),new Vector3(-.31f,.025f,-.3f),.018f,rubber);
            Combine(p);
        }
        static void Store(Transform p, bool deposit)
        {
            string trim=deposit?"247D8B":"B92636", cream="F2E9D5", dark="243744";
            Box(p,"Plinth",new Vector3(0,.05f,0),new Vector3(2.5f,.10f,1.65f),"6D7D85");
            Box(p,"Plaster walls",new Vector3(0,1.15f,.05f),new Vector3(2.24f,2.2f,1.36f),cream);
            Box(p,"Roof cornice",new Vector3(0,2.29f,0),new Vector3(2.42f,.16f,1.55f),trim);
            Box(p,"Fascia",new Vector3(0,2.12f,-.68f),new Vector3(2.40f,.28f,.10f),trim);
            Box(p,"Window frame",new Vector3(.35f,1.21f,-.659f),new Vector3(1.12f,1.1f,.085f),trim);
            Box(p,"Window interior",new Vector3(.35f,1.21f,-.709f),new Vector3(.98f,.94f,.025f),dark);
            for(int shelf=0;shelf<2;shelf++)
            {
                float y=.89f+shelf*.43f;
                Box(p,"Display shelf",new Vector3(.35f,y,-.81f),new Vector3(1.0f,.04f,.24f),"BCCDD5");
                for(int i=0;i<4;i++)
                {
                    float x=-.02f+i*.24f;
                    if(deposit) { Box(p,"Storage parcel",new Vector3(x,y+.15f,-.76f),new Vector3(.19f,.25f,.16f),"BC9065"); Box(p,"Parcel label",new Vector3(x,y+.16f,-.85f),new Vector3(.09f,.06f,.01f),cream); }
                    else { Ball(p,"Display helmet",new Vector3(x,y+.12f,-.79f),new Vector3(.19f,.20f,.17f),i%2==0?trim:"F4A52B"); Box(p,"Visor",new Vector3(x,y+.12f,-.875f),new Vector3(.13f,.06f,.016f),dark); }
                }
            }
            Box(p,"Door frame",new Vector3(-.72f,1.02f,-.68f),new Vector3(.56f,1.9f,.09f),trim);
            Box(p,"Door glass",new Vector3(-.72f,1.04f,-.735f),new Vector3(.43f,1.73f,.025f),"729DA9");
            Box(p,"Door rail",new Vector3(-.72f,.84f,-.76f),new Vector3(.43f,.055f,.035f),cream);
            Rod(p,"Door handle",new Vector3(-.57f,.9f,-.79f),new Vector3(-.57f,1.11f,-.79f),.016f,"BCCDD5");
            for(int i=0;i<12;i++)
            {
                var stripe=Box(p,"Awning stripe",new Vector3(-1.10f+i*.2f,1.94f,-.91f),new Vector3(.2f,.045f,.65f),i%2==0?trim:cream);stripe.localEulerAngles=new Vector3(-17,0,0);
                Ball(p,"Scalloped valance",new Vector3(-1.10f+i*.2f,1.79f,-1.22f),new Vector3(.20f,.20f,.06f),i%2==0?trim:cream);
            }
            Box(p,"Counter ledge",new Vector3(.35f,.72f,-.88f),new Vector3(1.32f,.09f,.38f),cream);
            foreach(float x in new[]{-1.05f,1.05f})
            {
                Box(p,"Planter",new Vector3(x,.2f,-.96f),new Vector3(.22f,.30f,.25f),trim);
                for(int i=0;i<3;i++) Ball(p,"Shrub",new Vector3(x+(i-1)*.05f,.43f,-.96f),new Vector3(.14f,.27f,.18f),"467B59");
            }
            Combine(p);
            var sign=Group(p,"Service lettering");sign.localPosition=new Vector3(0,2.12f,-.744f);sign.localEulerAngles=Vector3.zero;
            var label=sign.gameObject.AddComponent<TextMeshPro>();label.text=deposit?"GỬI ĐỒ":"SHOP";label.fontSize=1.45f;label.alignment=TextAlignmentOptions.Center;label.color=Color.white;label.rectTransform.sizeDelta=new Vector2(2.1f,.25f);
        }
        // Merge immutable decorations by material; loot remains separate for tier tinting and removal.
        static void Combine(Transform root)
        {
            var groups=new Dictionary<Material,List<CombineInstance>>();var parts=root.GetComponentsInChildren<MeshFilter>();
            foreach(var f in parts)
            { var m=f.GetComponent<MeshRenderer>().sharedMaterial;if(!groups.TryGetValue(m,out var list))groups[m]=list=new List<CombineInstance>();list.Add(new CombineInstance{mesh=f.sharedMesh,transform=root.worldToLocalMatrix*f.transform.localToWorldMatrix}); }
            foreach(var pair in groups)
            { var mesh=new Mesh {name="Reference combined",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.CombineMeshes(pair.Value.ToArray());var g=Group(root,pair.Key.name);g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;g.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key; }
            foreach(var f in parts) Object.DestroyImmediate(f.gameObject);
        }
    }
}
