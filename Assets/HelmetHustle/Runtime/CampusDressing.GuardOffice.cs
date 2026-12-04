using UnityEngine;

namespace HelmetHustle
{
    // Owner: Nam. Furnishes the guard holding room ("Gdd33 Guard Holding Room", open to the south) as a
    // parking-security office. Visual only, like the rest of CampusDressing: no colliders, no NavMesh change.
    //  - A built-in counter runs along the back wall. It also encloses the two campus planters that poke
    //    0.8 m through that wall.
    //  - Everything else stands against the side walls or behind the desk, so the walk from the capture
    //    point (Gdd33 Guard Room Point, 0.6 m in front of the room centre) out through the open front stays clear.
    public static partial class CampusDressing
    {
        static Mesh cube, cylinder;
        static Vector3 office;   // room floor centre, at the top of the floor slab

        static void GuardOffice(System.Random random)
        {
            var floor = GameObject.Find("Guard room floor");
            if (floor == null) return;
            var t = floor.transform;
            office = t.position + Vector3.up * t.lossyScale.y * .5f;
            // Inner faces: side walls at x = ±2.675, back wall at z = +2.675; the front (z = -3) is open.
            const float halfWidth = 2.675f, back = 2.675f, front = -3f;

            // Floor: 0.5 m light tiles in two tones, a door mat at the entrance.
            OfficeBox(new Vector3(0, .002f, (front + back) * .5f), new Vector3(halfWidth * 2, .004f, back - front), "tile:D3CFC4", false);
            for (var x = -halfWidth + .25f; x < halfWidth; x += .5f)
                for (var z = front + .25f; z < back; z += .5f)
                    if ((Mathf.RoundToInt((x + halfWidth) * 2) + Mathf.RoundToInt((z - front) * 2)) % 2 == 0)
                        OfficeBox(new Vector3(x, .004f, z), new Vector3(.49f, .004f, .49f), "tile:C4BFB2", false);
            OfficeBox(new Vector3(0, .008f, front + .45f), new Vector3(1.3f, .012f, .7f), "fabric:4A4038", false);

            BackCounter(halfWidth, back, random);
            Desk();
            HoldingBench(halfWidth);
            LeftWall(halfWidth, front);

            // Water dispenser and a bin in front of the counter, a plant in the front-right corner.
            OfficeBox(new Vector3(2.3f, .5f, 1.45f), new Vector3(.32f, 1f, .32f), "office:ECECE8", true);
            OfficeBox(new Vector3(2.3f, .72f, 1.285f), new Vector3(.16f, .1f, .02f), "plastic:3A4148", false);
            OfficeCylinder(new Vector3(2.3f, 1.2f, 1.45f), new Vector3(.27f, .2f, .27f), "plastic:7FB8DE", true);
            OfficeCylinder(new Vector3(-.3f, .17f, 1.45f), new Vector3(.26f, .17f, .26f), "plastic:3E4A52", false);
            OfficeCylinder(new Vector3(2.3f, .2f, -2.6f), new Vector3(.38f, .2f, .38f), "terracotta:B5653F", true);
            Add(Crown(), OfficeMatrix(new Vector3(2.3f, .75f, -2.6f), new Vector3(.62f, .7f, .62f), 0), "leaf:3E7A45", true);

            // On the back wall above the counter: duty roster whiteboard, clock and the air conditioner.
            OfficeBox(new Vector3(-1.35f, 2.15f, back - .02f), new Vector3(1.45f, .85f, .03f), "metal:9AA3A8", true);
            OfficeBox(new Vector3(-1.35f, 2.15f, back - .04f), new Vector3(1.35f, .75f, .01f), "board:F3F3EE", false);
            for (var i = 0; i < 5; i++)
                OfficeBox(new Vector3(-1.62f + (i % 2) * .12f, 2.4f - i * .12f, back - .046f), new Vector3(.62f - (i % 3) * .14f, .018f, .004f), i == 2 ? "ink:C23A33" : "ink:2E4D7A", false);
            OfficeCylinder(new Vector3(.55f, 2.45f, back - .03f), new Vector3(.36f, .02f, .36f), "plastic:2A2E33", false, 90);
            OfficeCylinder(new Vector3(.55f, 2.45f, back - .045f), new Vector3(.31f, .012f, .31f), "office:F6F5EF", false, 90);
            OfficeBox(new Vector3(.55f, 2.49f, back - .056f), new Vector3(.018f, .09f, .006f), "ink:1E2226", false);
            OfficeBox(new Vector3(.59f, 2.45f, back - .056f), new Vector3(.11f, .016f, .006f), "ink:1E2226", false);
            OfficeBox(new Vector3(1.55f, 2.62f, back - .12f), new Vector3(1f, .3f, .24f), "office:F1F1ED", true);
            OfficeBox(new Vector3(1.55f, 2.52f, back - .241f), new Vector3(.86f, .03f, .006f), "plastic:B9BDB8", false);
        }

        // A full-width cabinet run with a worktop: CCTV monitors, a printer and binders.
        static void BackCounter(float halfWidth, float back, System.Random random)
        {
            const float depth = .88f, height = 1.42f;
            var front = back - depth;
            OfficeBox(new Vector3(0, height * .5f, back - depth * .5f), new Vector3(halfWidth * 2, height, depth), "office:C9CCC6", true);
            OfficeBox(new Vector3(0, height + .025f, back - depth * .5f + .015f), new Vector3(halfWidth * 2, .05f, depth + .03f), "wood:9C7A55", true);
            OfficeBox(new Vector3(0, .05f, front - .005f), new Vector3(halfWidth * 2, .1f, .012f), "plastic:3A3F44", false);
            var doors = 6;
            var doorWidth = halfWidth * 2 / doors;
            for (var i = 0; i < doors; i++)
            {
                var x = -halfWidth + doorWidth * (i + .5f);
                OfficeBox(new Vector3(x, .76f, front - .012f), new Vector3(doorWidth - .03f, 1.24f, .02f), "office:B4BAB6", false);
                OfficeBox(new Vector3(x + (i % 2 == 0 ? .3f : -.3f) * doorWidth, .95f, front - .03f), new Vector3(.025f, .16f, .02f), "metal:5E666C", false);
            }
            // Worktop at y = 1.445: a bank of three CCTV monitors facing the room.
            var top = height + .05f;
            string[] feeds = { "screen:4F8FA6", "screen:6FA89A", "screen:5E86B8" };
            for (var i = 0; i < 3; i++)
            {
                var x = -.1f + i * .62f;
                OfficeBox(new Vector3(x, top + .05f, back - .45f), new Vector3(.18f, .1f, .14f), "plastic:22262B", false);
                OfficeBox(new Vector3(x, top + .32f, back - .45f), new Vector3(.58f, .38f, .05f), "plastic:22262B", true);
                OfficeBox(new Vector3(x, top + .32f, back - .478f), new Vector3(.52f, .32f, .006f), feeds[i], false);
                // A darker band on each feed suggests a parking row seen from above.
                OfficeBox(new Vector3(x, top + .28f, back - .482f), new Vector3(.44f, .05f, .004f), "screen:2E4A57", false);
            }
            OfficeBox(new Vector3(-2.15f, top + .11f, back - .42f), new Vector3(.46f, .22f, .38f), "plastic:E2E2DC", true);
            OfficeBox(new Vector3(-2.15f, top + .225f, back - .55f), new Vector3(.3f, .01f, .2f), "paper:F7F4EA", false);
            string[] binders = { "binder:2F4E7A", "binder:B23A32", "binder:2F6B4A", "binder:E0A93A", "binder:2F4E7A", "binder:5A5F66" };
            for (var i = 0; i < binders.Length; i++)
                OfficeBox(new Vector3(1.95f + i * .075f, top + .16f, back - .3f), new Vector3(.065f, .32f + (float)random.NextDouble() * .03f, .26f), binders[i], false);
        }

        // Guard desk on the left, facing the entrance, with its chair between the desk and the counter.
        static void Desk()
        {
            const float x = -1.5f, z = .9f, topY = .76f;
            OfficeBox(new Vector3(x, topY - .02f, z), new Vector3(1.9f, .04f, .72f), "wood:A07C55", true);
            OfficeBox(new Vector3(x - .93f, (topY - .04f) * .5f, z), new Vector3(.04f, topY - .04f, .68f), "wood:7D5F42", true);
            OfficeBox(new Vector3(x + .93f, (topY - .04f) * .5f, z), new Vector3(.04f, topY - .04f, .68f), "wood:7D5F42", true);
            OfficeBox(new Vector3(x, .42f, z - .32f), new Vector3(1.82f, .48f, .02f), "wood:7D5F42", true);
            OfficeBox(new Vector3(x + .62f, .42f, z), new Vector3(.4f, .58f, .6f), "wood:8A6A4C", true);   // drawer pedestal
            for (var i = 0; i < 3; i++)
                OfficeBox(new Vector3(x + .62f, .23f + i * .19f, z + .305f), new Vector3(.3f, .012f, .01f), "metal:5E666C", false);

            // Monitor (screen towards the chair), keyboard, phone, logbook, mug and lamp.
            OfficeBox(new Vector3(x - .15f, topY + .04f, z - .05f), new Vector3(.2f, .02f, .14f), "plastic:22262B", false);
            OfficeBox(new Vector3(x - .15f, topY + .1f, z - .05f), new Vector3(.04f, .14f, .03f), "plastic:22262B", false);
            OfficeBox(new Vector3(x - .15f, topY + .3f, z - .06f), new Vector3(.56f, .34f, .04f), "plastic:22262B", true);
            OfficeBox(new Vector3(x - .15f, topY + .3f, z - .037f), new Vector3(.5f, .28f, .006f), "screen:5E86B8", false);
            OfficeBox(new Vector3(x - .15f, topY + .01f, z + .2f), new Vector3(.44f, .02f, .14f), "plastic:2A2E33", false);
            OfficeBox(new Vector3(x + .45f, topY + .035f, z + .12f), new Vector3(.2f, .07f, .16f), "plastic:30353B", false);
            OfficeBox(new Vector3(x + .45f, topY + .08f, z + .08f), new Vector3(.18f, .03f, .05f), "plastic:1E2226", false);
            Add(Cube(), OfficeMatrix(new Vector3(x - .62f, topY + .012f, z + .05f), new Vector3(.22f, .02f, .3f), -8), "binder:2F4E7A", false);
            Add(Cube(), OfficeMatrix(new Vector3(x - .62f, topY + .025f, z + .05f), new Vector3(.4f, .006f, .28f), -8), "paper:F7F4EA", false);
            OfficeBox(new Vector3(x - .2f, topY + .01f, z + .02f), new Vector3(.3f, .01f, .22f), "paper:F7F4EA", false);
            OfficeCylinder(new Vector3(x + .2f, topY + .05f, z - .2f), new Vector3(.08f, .05f, .08f), "office:F1F1ED", false);
            OfficeCylinder(new Vector3(x - .82f, topY + .015f, z - .18f), new Vector3(.14f, .015f, .14f), "plastic:2A2E33", false);
            Add(Cylinder(), OfficeMatrix(new Vector3(x - .79f, topY + .2f, z - .12f), new Vector3(.025f, .18f, .025f), 0, 18), "plastic:2A2E33", false);
            OfficeBox(new Vector3(x - .72f, topY + .37f, z - .02f), new Vector3(.12f, .08f, .18f), "plastic:2A2E33", true);

            // Swivel chair.
            OfficeBox(new Vector3(x, .47f, z + .62f), new Vector3(.5f, .07f, .46f), "fabric:2D3238", true);
            OfficeBox(new Vector3(x, .8f, z + .84f), new Vector3(.46f, .52f, .06f), "fabric:2D3238", true);
            OfficeCylinder(new Vector3(x, .25f, z + .62f), new Vector3(.05f, .2f, .05f), "metal:4A5258", false);
            OfficeBox(new Vector3(x, .05f, z + .62f), new Vector3(.56f, .04f, .06f), "plastic:22262B", false);
            OfficeBox(new Vector3(x, .05f, z + .62f), new Vector3(.06f, .04f, .5f), "plastic:22262B", false);
        }

        // Bench where caught thieves wait, against the right wall.
        static void HoldingBench(float halfWidth)
        {
            const float z = -1.2f, length = 2.2f, seat = .44f;
            var x = halfWidth - .24f;
            for (var i = -1; i <= 1; i++)
                OfficeBox(new Vector3(x + i * .13f, seat, z), new Vector3(.11f, .04f, length), "wood:8B6B47", true);
            foreach (var dz in new[] { -length * .45f, 0, length * .45f })
            {
                OfficeBox(new Vector3(x, seat * .5f - .01f, z + dz), new Vector3(.36f, .04f, .05f), "metal:4A5258", false);
                OfficeBox(new Vector3(x - .15f, seat * .5f - .01f, z + dz), new Vector3(.04f, seat - .02f, .05f), "metal:4A5258", false);
                OfficeBox(new Vector3(x + .15f, seat * .5f - .01f, z + dz), new Vector3(.04f, seat - .02f, .05f), "metal:4A5258", false);
            }
            OfficeBox(new Vector3(halfWidth - .025f, .72f, z), new Vector3(.03f, .1f, length), "wood:8B6B47", false);
            OfficeBox(new Vector3(halfWidth - .025f, .88f, z), new Vector3(.03f, .1f, length), "wood:8B6B47", false);
        }

        // Notice board, key cabinet and a coat stand with a spare hi-vis vest.
        static void LeftWall(float halfWidth, float front)
        {
            var wall = -halfWidth;
            OfficeBox(new Vector3(wall + .02f, 1.65f, -1.3f), new Vector3(.03f, .95f, 1.35f), "wood:6E5038", true);
            OfficeBox(new Vector3(wall + .04f, 1.65f, -1.3f), new Vector3(.01f, .85f, 1.25f), "cork:B88A5A", false);
            string[] notes = { "paper:F7F4EA", "paper:F3E27A", "paper:F7F4EA", "paper:9FD0E8", "paper:F7F4EA" };
            for (var i = 0; i < notes.Length; i++)
                OfficeBox(new Vector3(wall + .047f, 1.86f - (i % 2) * .38f, -1.78f + i * .24f), new Vector3(.004f, .26f - (i % 3) * .04f, .19f), notes[i], false);

            OfficeBox(new Vector3(wall + .07f, 1.7f, .1f), new Vector3(.12f, .62f, .48f), "metal:7C868C", true);
            OfficeBox(new Vector3(wall + .133f, 1.7f, .1f), new Vector3(.006f, .56f, .42f), "metal:98A1A6", false);
            OfficeBox(new Vector3(wall + .14f, 1.7f, .29f), new Vector3(.015f, .08f, .02f), "metal:3E454B", false);

            var stand = new Vector3(wall + .38f, 0, front + .42f);
            OfficeCylinder(stand + Vector3.up * .02f, new Vector3(.34f, .02f, .34f), "plastic:2A2E33", false);
            OfficeCylinder(stand + Vector3.up * .88f, new Vector3(.04f, .86f, .04f), "wood:5A4030", true);
            OfficeBox(stand + new Vector3(0, 1.62f, 0), new Vector3(.32f, .025f, .025f), "wood:5A4030", false);
            OfficeBox(stand + new Vector3(.05f, 1.32f, 0), new Vector3(.1f, .5f, .36f), "vest:CADE46", true);
            OfficeBox(stand + new Vector3(.105f, 1.22f, 0), new Vector3(.004f, .04f, .36f), "office:D6E0DE", false);
        }

        static Mesh Cube() => cube != null ? cube : cube = PrimitiveMesh(PrimitiveType.Cube);
        static Mesh Cylinder() => cylinder != null ? cylinder : cylinder = PrimitiveMesh(PrimitiveType.Cylinder);

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var sample = GameObject.CreatePrimitive(type);
            sample.SetActive(false);
            var mesh = sample.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(sample);
            return mesh;
        }

        static Matrix4x4 OfficeMatrix(Vector3 local, Vector3 size, float yaw, float roll = 0) =>
            Matrix4x4.TRS(office + local, Quaternion.Euler(0, yaw, roll), size);

        static void OfficeBox(Vector3 local, Vector3 size, string material, bool shadows) =>
            Add(Cube(), OfficeMatrix(local, size, 0), material, shadows);

        // Unity's cylinder is 2 units tall: size.y is the half height. tilt = 90 lays it facing the room (clock).
        static void OfficeCylinder(Vector3 local, Vector3 size, string material, bool shadows, float tilt = 0) =>
            Add(Cylinder(), Matrix4x4.TRS(office + local, Quaternion.Euler(tilt, 0, 0), size), material, shadows);
    }
}
