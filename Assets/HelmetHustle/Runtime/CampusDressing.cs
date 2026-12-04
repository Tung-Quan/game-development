using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HelmetHustle
{
    // Owner: Nam. Environment dressing for CampusLevel1 (visual polish only), run once after ReferenceArt.
    //  - Parking asphalt: a richer generated grain texture on a material instance, plus flat wear overlays
    //    (resurfaced patches, oil stains, cracks, drain covers) a few millimetres above the surface.
    //  - Greenery: extra low-poly trees, shrubs, flower beds and grass outside the boundary walls,
    //    ground cover inside the existing tree surrounds and sparse tufts along wall bases.
    // Nothing here has a collider, a NavMesh obstacle, a network identity or gameplay script, so movement,
    // slipping, NavMesh, guard sight (physics raycasts) and interactions are unchanged.
    // Everything is merged into a handful of meshes by material.
    public static partial class CampusDressing
    {
        public const int Seed = 4242;
        public const string RootName = "Campus dressing";
        // Asphalt top surface (Parking asphalt is 55 x 80 m with its top at y = 0).
        public static readonly Rect Lot = new Rect(-27.2f, -39.6f, 54.4f, 79.2f);
        // Rain Slick Areas (x ±3, z ±5 around these centres): kept free of dark stains so nothing reads as a puddle.
        static readonly float[] SlickCentres = { -24f, -8f, 4f, 17f };
        const float TileMetres = 3.9f;

        sealed class Batch { public Material material; public bool shadows; public readonly List<CombineInstance> parts = new List<CombineInstance>(); }
        static readonly Dictionary<string, Batch> batches = new Dictionary<string, Batch>();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static Texture2D grain;
        static Mesh crown, cone, prism, blade;
        static readonly List<Mesh> scratch = new List<Mesh>();
        // Outside the walls the campus soil sits lower than the asphalt.
        const float Soil = -.29f;

        public static void Apply()
        {
            if (GameObject.Find(RootName) != null) return;
            batches.Clear();
            var random = new System.Random(Seed);
            var root = new GameObject(RootName).transform;
            Asphalt();
            GroundWear(random);
            Greenery(random);
            GuardOffice(random);
            var renderers = Flush(root);
            Debug.Log($"CampusDressing: {renderers} merged decoration meshes, no colliders.");
        }

        // ---------------------------------------------------------------- asphalt

        static void Asphalt()
        {
            var ground = GameObject.Find("Parking asphalt");
            var renderer = ground != null ? ground.GetComponent<Renderer>() : null;
            if (renderer == null || renderer.sharedMaterial == null) return;
            // An instance, so the project's material asset is never edited.
            var material = new Material(renderer.sharedMaterial) { name = "Worn parking asphalt (dressed)" };
            material.SetTexture("_BaseMap", Grain());
            material.SetTextureScale("_BaseMap", new Vector2(55f / TileMetres, 80f / TileMetres));
            material.SetColor("_BaseColor", new Color(.38f, .41f, .39f));
            renderer.sharedMaterial = material;
        }

        // Tileable asphalt grain: two octaves of value noise, aggregate speckles and a few hairline cracks.
        public static Texture2D Grain()
        {
            if (grain != null) return grain;
            const int size = 256;
            var random = new System.Random(Seed + 1);
            var pixels = new Color32[size * size];
            var coarse = Lattice(random, 8); var fine = Lattice(random, 32);
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var u = (float)x / size; var v = (float)y / size;
                    var n = .55f * Sample(coarse, 8, u, v) + .45f * Sample(fine, 32, u, v);
                    var value = .80f + (n - .5f) * .16f;
                    var roll = random.Next(1000);
                    if (roll < 30) value += .10f + random.Next(8) * .01f;        // light aggregate
                    else if (roll < 75) value -= .09f + random.Next(6) * .01f;   // dark grit
                    var warm = (float)(random.NextDouble() - .5) * .02f;
                    pixels[y * size + x] = new Color(Mathf.Clamp01(value + warm), Mathf.Clamp01(value), Mathf.Clamp01(value - warm * .5f));
                }
            for (var c = 0; c < 4; c++)
            {
                float x = random.Next(size), y = random.Next(size), a = (float)(random.NextDouble() * Mathf.PI * 2);
                for (var i = 0; i < 90; i++)
                {
                    a += (float)(random.NextDouble() - .5) * .7f; x += Mathf.Cos(a); y += Mathf.Sin(a);
                    var px = ((int)x % size + size) % size; var py = ((int)y % size + size) % size;
                    var p = pixels[py * size + px]; pixels[py * size + px] = new Color32((byte)(p.r * .7f), (byte)(p.g * .7f), (byte)(p.b * .7f), 255);
                }
            }
            grain = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Dressed asphalt grain", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            grain.SetPixels32(pixels);
            grain.Apply(true, true);
            return grain;
        }

        static float[] Lattice(System.Random random, int n)
        { var l = new float[n * n]; for (var i = 0; i < l.Length; i++) l[i] = (float)random.NextDouble(); return l; }

        static float Sample(float[] lattice, int n, float u, float v)
        {
            float x = u * n, y = v * n; int x0 = (int)x, y0 = (int)y; float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float L(int i, int j) => lattice[(j % n) * n + (i % n)];
            return Mathf.Lerp(Mathf.Lerp(L(x0, y0), L(x0 + 1, y0), fx), Mathf.Lerp(L(x0, y0 + 1), L(x0 + 1, y0 + 1), fx), fy);
        }

        // ---------------------------------------------------------------- wear overlays

        static void GroundWear(System.Random random)
        {
            // Large, barely visible tone shifts (sun-bleached and slightly darker) break up the even grey.
            // Kept out of the rain-slick lanes so nothing reads as a puddle.
            for (var i = 0; i < 16; i++)
            {
                var c = RandomIn(random, Lot, 4f);
                var radius = 2.5f + (float)random.NextDouble() * 2.5f;
                if (InSlick(c, radius + .5f)) continue;
                Blob(c, radius, 9, .30f, random, .004f, i % 2 == 0 ? "asphalt:676C67" : "asphalt:585D59", "tone");
            }
            // Resurfaced patches: darker fresh asphalt with a lighter sealant rim.
            for (var i = 0; i < 12; i++)
            {
                var c = RandomIn(random, Lot, 2f);
                if (InSlick(c, 1.8f)) continue;
                var size = new Vector2(1.1f + (float)random.NextDouble() * 2.2f, .8f + (float)random.NextDouble() * 1.6f);
                var yaw = random.Next(4) * 90f + (float)(random.NextDouble() - .5) * 6f;
                Quad(c, size + new Vector2(.09f, .09f), yaw, .0055f, "asphalt:6A6F69");
                Quad(c, size, yaw, .0065f, "asphalt:3C413E");
            }
            // Oil drips under a third of the parked bikes, plus a few in the aisles (never in the slick areas).
            foreach (var station in Object.FindObjectsByType<CampusInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (station.interaction != InteractionKind.Trunk || station.bikeId < 0 || random.Next(100) >= 35) continue;
                var bike = station.transform.parent;
                var p = bike.TransformPoint(new Vector3((float)(random.NextDouble() - .5) * .3f, 0, (float)(random.NextDouble() - .3f) * .6f));
                Blob(new Vector2(p.x, p.z), .18f + (float)random.NextDouble() * .25f, 8, .35f, random, .008f, "stain", "stain");
            }
            for (var i = 0; i < 14; i++)
            {
                var c = RandomIn(random, Lot, 3f);
                if (InSlick(c, 2f)) continue;
                Blob(c, .25f + (float)random.NextDouble() * .45f, 8, .4f, random, .008f, "stain", "stain");
            }
            // Hairline cracks with the odd branch and a weed tuft.
            for (var i = 0; i < 34; i++)
            {
                var start = RandomIn(random, Lot, 1.5f);
                Crack(start, (float)(random.NextDouble() * Mathf.PI * 2), 6 + random.Next(6), random, true);
            }
            // Drain covers away from the slick areas and parking rows.
            foreach (var c in new[] { new Vector2(-12f, 7.5f), new Vector2(12f, -6.5f), new Vector2(-8f, 30.5f), new Vector2(13f, 29f), new Vector2(-20f, -31f) })
            {
                Blob(c, .38f, 10, 0f, random, .009f, "metal:3A3F43", "drain rim");
                Blob(c, .31f, 10, 0f, random, .011f, "metal:51575C", "drain cover");
                for (var k = -2; k <= 2; k++) Quad(c + new Vector2(k * .11f, 0), new Vector2(.025f, .44f), 0, .013f, "crack");
            }
        }

        static bool InSlick(Vector2 p, float margin)
        {
            if (Mathf.Abs(p.x) > 3f + margin) return false;
            foreach (var z in SlickCentres) if (Mathf.Abs(p.y - z) < 5f + margin) return true;
            return false;
        }

        static Vector2 RandomIn(System.Random random, Rect area, float inset) =>
            new Vector2(area.xMin + inset + (float)random.NextDouble() * (area.width - 2 * inset), area.yMin + inset + (float)random.NextDouble() * (area.height - 2 * inset));

        static void Crack(Vector2 p, float angle, int segments, System.Random random, bool mayBranch)
        {
            for (var s = 0; s < segments; s++)
            {
                angle += (float)(random.NextDouble() - .5) * 1.1f;
                var length = .18f + (float)random.NextDouble() * .32f;
                var next = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
                if (!Lot.Contains(next)) return;
                Strip(p, next, .018f + (float)random.NextDouble() * .014f, .010f, "crack");
                if (mayBranch && random.Next(100) < 14) Crack(next, angle + (random.Next(2) == 0 ? .9f : -.9f), 2 + random.Next(3), random, false);
                if (random.Next(100) < 5 && !InSlick(next, .5f)) Tuft(new Vector3(next.x, 0, next.y), .10f, random, false);
                p = next;
            }
        }

        // ---------------------------------------------------------------- greenery

        static void Greenery(System.Random random)
        {
            // West verge outside the boundary wall (x < -27.5) and east verge beyond the lab wing.
            for (var z = -36f; z <= 38f; z += 6.5f)
            {
                Tree(new Vector3(-31.5f + Jitter(random, 1.2f), Soil, z + Jitter(random, 1.5f)), random);
                if (random.Next(100) < 70) Tree(new Vector3(-38f + Jitter(random, 2f), Soil, z + 3f + Jitter(random, 1.5f)), random);
                Tree(new Vector3(36f + Jitter(random, 2f), Soil, z + 2f + Jitter(random, 1.5f)), random);
                if (random.Next(100) < 60) Tree(new Vector3(42.5f + Jitter(random, 2f), Soil, z + Jitter(random, 1.5f)), random);
                for (var k = 0; k < 3; k++)
                {
                    Shrub(new Vector3(-29.3f + Jitter(random, .6f), Soil, z + Jitter(random, 3f)), .5f + (float)random.NextDouble() * .5f, random);
                    Shrub(new Vector3(33f + Jitter(random, 1.5f), Soil, z + Jitter(random, 3f)), .5f + (float)random.NextDouble() * .5f, random);
                }
                for (var k = 0; k < 6; k++)
                {
                    Tuft(new Vector3(-30f - (float)random.NextDouble() * 14f, Soil, z + Jitter(random, 3.2f)), .22f, random, true);
                    Tuft(new Vector3(32f + (float)random.NextDouble() * 13f, Soil, z + Jitter(random, 3.2f)), .22f, random, true);
                }
            }
            // South verge either side of the gate plaza, and a backdrop row behind it.
            for (var x = -44f; x <= 44f; x += 7f)
            {
                if (x > -27f && x < 15f) { Tree(new Vector3(x + Jitter(random, 1.5f), Soil, -60.5f + Jitter(random, 1.2f)), random); continue; }
                Tree(new Vector3(x + Jitter(random, 1.5f), Soil, -44f + Jitter(random, 1.2f)), random);
                if (random.Next(100) < 65) Tree(new Vector3(x + 3f + Jitter(random, 1.5f), Soil, -51f + Jitter(random, 2f)), random);
                FlowerBed(new Vector3(x + Jitter(random, 1f), Soil, -47.5f + Jitter(random, 1f)), random);
            }
            // Ground cover in the existing tree surrounds inside the lot (no taller than 0.45 m).
            foreach (var tree in FindAll("Rain tree"))
            {
                var c = tree.position;
                for (var k = 0; k < 5; k++)
                {
                    var a = k * Mathf.PI * 2 / 5 + (float)random.NextDouble() * .6f;
                    var r = .55f + (float)random.NextDouble() * .3f;
                    var p = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    if (k % 2 == 0) Shrub(p, .32f + (float)random.NextDouble() * .12f, random); else Flowers(p, random);
                }
            }
            // Sparse grass along the inside foot of the west and south walls.
            for (var z = -38.5f; z < 38.5f; z += .9f + (float)random.NextDouble() * 1.6f)
                if (random.Next(100) < 55) Tuft(new Vector3(-27.05f + (float)random.NextDouble() * .2f, 0, z), .16f, random, false);
            for (var x = -26.5f; x < 26.5f; x += .9f + (float)random.NextDouble() * 1.8f)
                if (random.Next(100) < 45 && (x < -10f || x > -2f)) Tuft(new Vector3(x, 0, -39.55f + (float)random.NextDouble() * .2f), .16f, random, false);
        }

        static IEnumerable<Transform> FindAll(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
                if (t.name == name) yield return t;
        }

        static float Jitter(System.Random random, float amount) => (float)(random.NextDouble() * 2 - 1) * amount;

        static readonly string[] Leaves = { "leaf:4F8A3F", "leaf:3E7A45", "leaf:6A9A3C", "leaf:2F6B3F", "leaf:7FA64A" };

        // Three original low-poly species: round shade tree, slender areca palm and a cone-shaped tree.
        static void Tree(Vector3 at, System.Random random)
        {
            var kind = random.Next(100);
            var scale = .85f + (float)random.NextDouble() * .4f;
            var yaw = Quaternion.Euler(0, random.Next(360), 0);
            var leaf = Leaves[random.Next(Leaves.Length)];
            if (kind < 45)
            {
                var height = 2.6f * scale;
                Add(Prism(), Matrix4x4.TRS(at + Vector3.up * height * .5f, yaw, new Vector3(.32f, height * .5f, .32f) * scale), "bark:5B4636", true);
                for (var i = 0; i < 4; i++)
                {
                    var offset = yaw * new Vector3(Jitter(random, 1.1f), 0, Jitter(random, 1.1f)) * scale;
                    var size = (1.7f + (float)random.NextDouble() * .9f) * scale;
                    Add(Crown(), Matrix4x4.TRS(at + offset + Vector3.up * (height + .4f + Jitter(random, .5f)), Quaternion.Euler(Jitter(random, 20), random.Next(360), Jitter(random, 20)), new Vector3(size, size * .78f, size)), i == 0 ? leaf : Leaves[random.Next(Leaves.Length)], true);
                }
            }
            else if (kind < 75)
            {
                var lean = Quaternion.Euler(Jitter(random, 6), random.Next(360), Jitter(random, 6));
                var height = 4.6f * scale;
                for (var s = 0; s < 4; s++)
                    Add(Prism(), Matrix4x4.TRS(at + lean * Vector3.up * height * (s + .5f) / 4, lean, new Vector3(.17f - s * .015f, height / 8, .17f - s * .015f)), s % 2 == 0 ? "bark:8C8270" : "bark:7A715F", true);
                var top = at + lean * Vector3.up * height;
                for (var f = 0; f < 8; f++)
                {
                    var frond = Quaternion.Euler(0, f * 45 + random.Next(20), 0) * Quaternion.Euler(58 + random.Next(18), 0, 0);
                    Add(Crown(), Matrix4x4.TRS(top + frond * Vector3.forward * .75f * scale, frond, new Vector3(.32f, .08f, 1.6f) * scale), "leaf:5E9A3E", true);
                }
            }
            else
            {
                var height = 1.2f * scale;
                Add(Prism(), Matrix4x4.TRS(at + Vector3.up * height * .5f, yaw, new Vector3(.2f, height * .5f, .2f)), "bark:5B4636", true);
                for (var t = 0; t < 3; t++)
                {
                    var w = (2.3f - t * .6f) * scale;
                    Add(Cone(), Matrix4x4.TRS(at + Vector3.up * (height + t * 1.05f * scale), Quaternion.Euler(0, random.Next(360), 0), new Vector3(w, 1.7f * scale, w)), t == 1 ? "leaf:2F6B3F" : "leaf:3E7A45", true);
                }
            }
        }

        static void Shrub(Vector3 at, float size, System.Random random)
        {
            for (var i = 0; i < 2; i++)
                Add(Crown(), Matrix4x4.TRS(at + new Vector3(Jitter(random, size * .3f), size * .35f, Jitter(random, size * .3f)), Quaternion.Euler(0, random.Next(360), 0), new Vector3(size, size * .7f, size)), Leaves[random.Next(Leaves.Length)], true);
        }

        static readonly string[] Blooms = { "bloom:E5484D", "bloom:F2B533", "bloom:F28DB2", "bloom:F4F1E6", "bloom:B06AD0" };

        static void Flowers(Vector3 at, System.Random random)
        {
            Add(Crown(), Matrix4x4.TRS(at + Vector3.up * .08f, Quaternion.identity, new Vector3(.34f, .16f, .34f)), "leaf:4F8A3F", false);
            var bloom = Blooms[random.Next(Blooms.Length)];
            for (var i = 0; i < 5; i++)
                Add(Crown(), Matrix4x4.TRS(at + new Vector3(Jitter(random, .13f), .17f, Jitter(random, .13f)), Quaternion.identity, Vector3.one * .065f), bloom, false);
        }

        static void FlowerBed(Vector3 at, System.Random random)
        {
            Add(Prism(), Matrix4x4.TRS(at + Vector3.up * .12f, Quaternion.Euler(0, 30, 0), new Vector3(1.6f, .12f, 1.6f)), "kerb:C9C0AE", false);
            Add(Prism(), Matrix4x4.TRS(at + Vector3.up * .14f, Quaternion.Euler(0, 30, 0), new Vector3(1.45f, .12f, 1.45f)), "soil:5A4537", false);
            for (var i = 0; i < 7; i++)
            {
                var a = i * Mathf.PI * 2 / 7; var r = i == 0 ? 0 : .45f;
                Flowers(at + new Vector3(Mathf.Cos(a) * r, .18f, Mathf.Sin(a) * r), random);
            }
        }

        static void Tuft(Vector3 at, float height, System.Random random, bool outside)
        {
            var colour = outside ? "grass:6E9B45" : "grass:7A8F4A";
            var blades = 4 + random.Next(3);
            for (var i = 0; i < blades; i++)
            {
                var rot = Quaternion.Euler(Jitter(random, 22), random.Next(360), Jitter(random, 22));
                Add(Blade(), Matrix4x4.TRS(at + new Vector3(Jitter(random, .05f), 0, Jitter(random, .05f)), rot, new Vector3(.035f, height * (.7f + (float)random.NextDouble() * .6f), .035f)), colour, false);
            }
        }

        // ---------------------------------------------------------------- geometry helpers

        static void Blob(Vector2 c, float radius, int sides, float jitter, System.Random random, float y, string material, string name)
        {
            var vertices = new Vector3[sides + 1]; var triangles = new int[sides * 3];
            vertices[0] = new Vector3(c.x, y, c.y);
            var start = (float)random.NextDouble() * Mathf.PI * 2;
            for (var i = 0; i < sides; i++)
            {
                var a = start + i * Mathf.PI * 2 / sides;
                var r = radius * (1f + Jitter(random, jitter));
                vertices[i + 1] = new Vector3(c.x + Mathf.Cos(a) * r, y, c.y + Mathf.Sin(a) * r * (.75f + (float)random.NextDouble() * .25f));
                triangles[i * 3] = 0; triangles[i * 3 + 1] = 1 + (i + 1) % sides; triangles[i * 3 + 2] = 1 + i;
            }
            Add(Flat(vertices, triangles, name), Matrix4x4.identity, material, false);
        }

        static void Quad(Vector2 c, Vector2 size, float yaw, float y, string material)
        {
            var r = Quaternion.Euler(0, yaw, 0); var centre = new Vector3(c.x, y, c.y);
            var v = new[]
            {
                centre + r * new Vector3(-size.x, 0, -size.y) * .5f, centre + r * new Vector3(size.x, 0, -size.y) * .5f,
                centre + r * new Vector3(size.x, 0, size.y) * .5f, centre + r * new Vector3(-size.x, 0, size.y) * .5f,
            };
            Add(Flat(v, new[] { 0, 2, 1, 0, 3, 2 }, "quad"), Matrix4x4.identity, material, false);
        }

        static void Strip(Vector2 a, Vector2 b, float width, float y, string material)
        {
            var d = (b - a).normalized; var n = new Vector2(-d.y, d.x) * width * .5f;
            var v = new[] { new Vector3(a.x - n.x, y, a.y - n.y), new Vector3(a.x + n.x, y, a.y + n.y), new Vector3(b.x + n.x, y, b.y + n.y), new Vector3(b.x - n.x, y, b.y - n.y) };
            var cross = Vector3.Cross(v[1] - v[0], v[2] - v[0]).y;
            Add(Flat(v, cross > 0 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 }, "crack"), Matrix4x4.identity, material, false);
        }

        // Flat ground piece with world-space UVs, so overlays continue the asphalt grain.
        static Mesh Flat(Vector3[] vertices, int[] triangles, string name)
        {
            var uv = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++) uv[i] = new Vector2(vertices[i].x / TileMetres, vertices[i].z / TileMetres);
            var normals = new Vector3[vertices.Length];
            for (var i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles, uv = uv, normals = normals };
            scratch.Add(mesh);
            return mesh;
        }

        // Faceted, slightly irregular icosphere (subdivided once), like the existing canopy crowns.
        static Mesh Crown()
        {
            if (crown != null) return crown;
            var t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3> { new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0), new Vector3(0,-1,t), new Vector3(0,1,t),
                new Vector3(0,-1,-t), new Vector3(0,1,-t), new Vector3(t,0,-1), new Vector3(t,0,1), new Vector3(-t,0,-1), new Vector3(-t,0,1) };
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var faces = new List<int>();
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                var key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out var i)) return i;
                v.Add(((v[a] + v[b]) * .5f)); return mid[key] = v.Count - 1;
            }
            for (var i = 0; i < f.Length; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                faces.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            var random = new System.Random(Seed + 7);
            for (var i = 0; i < v.Count; i++) v[i] = v[i].normalized * .5f * (1f + Jitter(random, .09f));
            return crown = Faceted(v, faces, "Dressing crown");
        }

        static Mesh Cone()
        {
            if (cone != null) return cone;
            const int sides = 7;
            var v = new List<Vector3> { new Vector3(0, 1, 0), Vector3.zero }; var faces = new List<int>();
            for (var i = 0; i < sides; i++) { var a = i * Mathf.PI * 2 / sides; v.Add(new Vector3(Mathf.Cos(a) * .5f, 0, Mathf.Sin(a) * .5f)); }
            for (var i = 0; i < sides; i++) { int a = 2 + i, b = 2 + (i + 1) % sides; faces.AddRange(new[] { 0, b, a, 1, a, b }); }
            return cone = Faceted(v, faces, "Dressing cone");
        }

        // Hexagonal prism, unit height centred on the origin (trunks, kerbs, beds).
        static Mesh Prism()
        {
            if (prism != null) return prism;
            const int sides = 6;
            var v = new List<Vector3>(); var faces = new List<int>();
            for (var i = 0; i < sides; i++) { var a = i * Mathf.PI * 2 / sides; v.Add(new Vector3(Mathf.Cos(a) * .5f, -1, Mathf.Sin(a) * .5f)); v.Add(new Vector3(Mathf.Cos(a) * .5f, 1, Mathf.Sin(a) * .5f)); }
            v.Add(new Vector3(0, 1, 0));
            for (var i = 0; i < sides; i++)
            {
                int a = i * 2, b = ((i + 1) % sides) * 2;
                faces.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b, sides * 2, b + 1, a + 1 });
            }
            return prism = Faceted(v, faces, "Dressing prism");
        }

        // Single grass blade: a thin three-sided pyramid standing on the origin.
        static Mesh Blade()
        {
            if (blade != null) return blade;
            var v = new List<Vector3> { new Vector3(0, 1, 0), new Vector3(-.5f, 0, -.3f), new Vector3(.5f, 0, -.3f), new Vector3(0, 0, .5f) };
            return blade = Faceted(v, new List<int> { 0, 2, 1, 0, 3, 2, 0, 1, 3 }, "Dressing blade");
        }

        static Mesh Faceted(List<Vector3> v, List<int> faces, string name)
        {
            var vertices = new Vector3[faces.Count]; var triangles = new int[faces.Count];
            for (var i = 0; i < faces.Count; i++) { vertices[i] = v[faces[i]]; triangles[i] = i; }
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            // Outward winding check: flip faces whose normal points to the centre.
            var normals = mesh.normals; var flipped = false;
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var centre = (vertices[i] + vertices[i + 1] + vertices[i + 2]) / 3f;
                var pivot = new Vector3(0, centre.y, 0);
                if (name == "Dressing crown") pivot = Vector3.zero;
                if (Vector3.Dot(normals[i], centre - pivot) < 0 && (centre - pivot).sqrMagnitude > 1e-4f)
                { (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]); flipped = true; }
            }
            if (flipped) { mesh.triangles = triangles; mesh.RecalculateNormals(); }
            return mesh;
        }

        // ---------------------------------------------------------------- batching

        static void Add(Mesh mesh, Matrix4x4 matrix, string material, bool shadows)
        {
            var key = material + (shadows ? "|shadow" : "");
            if (!batches.TryGetValue(key, out var batch)) batches[key] = batch = new Batch { material = Material(material), shadows = shadows };
            batch.parts.Add(new CombineInstance { mesh = mesh, transform = matrix });
        }

        // "kind:RRGGBB": asphalt-tinted materials reuse the grain texture; others are flat low-poly colours.
        static Material Material(string spec)
        {
            if (materials.TryGetValue(spec, out var m) && m != null) return m;
            var parts = spec.Split(':');
            var hex = parts.Length > 1 ? parts[1] : spec == "stain" ? "2A2E30" : "1C2022";
            ColorUtility.TryParseHtmlString("#" + hex, out var colour);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Dressing " + spec, color = colour, enableInstancing = true };
            var asphalt = parts[0] == "asphalt" || spec == "stain";
            if (asphalt) m.SetTexture("_BaseMap", Grain());
            m.SetFloat("_Smoothness", spec == "stain" ? .22f : parts[0] == "metal" ? .35f : parts[0] == "bloom" ? .2f : .08f);
            if (parts[0] == "metal") m.SetFloat("_Metallic", .45f);
            return materials[spec] = m;
        }

        static int Flush(Transform root)
        {
            var count = 0;
            foreach (var pair in batches)
            {
                var batch = pair.Value;
                var mesh = new Mesh { name = "Dressing " + pair.Key, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(batch.parts.ToArray(), true, true);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                var go = new GameObject("Dressing " + pair.Key);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = batch.material;
                renderer.shadowCastingMode = batch.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                count++;
            }
            batches.Clear();
            foreach (var mesh in scratch) Object.Destroy(mesh);
            scratch.Clear();
            return count;
        }
    }
}
