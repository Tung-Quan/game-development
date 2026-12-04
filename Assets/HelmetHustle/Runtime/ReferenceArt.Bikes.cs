using System.Collections.Generic;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Nam. Visual variety for the parked motorbikes (visual polish only).
    // Every bike keeps its authored root, colliders, CampusInteractable stations and trunk seat hinge;
    // only the cosmetic body differs. Five body styles share one frame layout (wheel axles, handlebar,
    // saddle hinge, trunk well), so mirrors, trunk loot and the lifting seat line up on every style.
    // Each style is built and merged once per accessory set and then shared by every bike that uses it.
    public static partial class ReferenceArt
    {
        public enum BikeStyle { Classic, Cub, Maxi, Retro, Delivery }

        // Bikes are dressed from a fixed seed and their bikeId, so every client (and every run) sees the same
        // lot: a teammate's "the blue maxi-scooter in row C" means the same bike on every screen.
        public const int PaletteSeed = 20261204;

        public readonly struct BikeLook
        {
            public readonly BikeStyle Style;
            public readonly string Paint, Accent, Seat;
            public readonly bool TopBox, Basket, Screen;
            public BikeLook(BikeStyle style, string paint, string accent, string seat, bool topBox, bool basket, bool screen)
            { Style = style; Paint = paint; Accent = accent; Seat = seat; TopBox = topBox; Basket = basket; Screen = screen; }
            public string MeshKey => $"{Style}{(TopBox ? "+box" : "")}{(Basket ? "+basket" : "")}{(Screen ? "+screen" : "")}";
        }

        // Believable factory colours per style (hex, same flat low-poly material as the rest of the lot).
        static readonly string[][] StylePaints =
        {
            new[] { "7FC8B8", "E9DCC0", "C8242F", "6FA8DC", "F2B533", "F1EFE8", "E46A2B" },  // Classic: pastel and bright scooters
            new[] { "C8242F", "1F4E9C", "26292E", "6E7A5A", "8E1B22", "2E7BC4" },            // Cub: utility step-through
            new[] { "1F4E9C", "26292E", "F1EFE8", "A7ADB4", "C8242F", "5C6670" },            // Maxi: modern sport scooter
            new[] { "C8242F", "26292E", "E46A2B", "1F4E9C", "F2B533" },                      // Retro: small motorbike
            new[] { "F1EFE8", "F2B533", "2E7BC4", "C8242F", "7FC8B8" },                      // Delivery: scooter with boxes
        };
        static readonly string[][] StyleAccents =
        {
            new[] { "F1EFE8", "BCCDD5" }, new[] { "BCCDD5", "26292E" }, new[] { "3A3F46", "26292E" },
            new[] { "F1EFE8", "26292E" }, new[] { "F1EFE8", "3A3F46" },
        };
        static readonly string[] Seats = { "202B34", "202B34", "202B34", "4A3328", "3B3F46" };
        // Rough share of each style in the lot: Classic 26%, Cub 22%, Maxi 22%, Retro 12%, Delivery 18%.
        static readonly int[] StyleWeights = { 26, 22, 22, 12, 18 };

        public static BikeLook LookFor(int bikeId, string previousPaint = null)
        {
            var random = new System.Random(PaletteSeed ^ (bikeId * 7919 + 17));
            var roll = random.Next(100); var style = 0;
            while (style < StyleWeights.Length - 1 && roll >= StyleWeights[style]) roll -= StyleWeights[style++];
            var paints = StylePaints[style];
            var paint = paints[random.Next(paints.Length)];
            // Never the same paint as the bike parked just before it: rows read as a mix, not as stripes.
            if (paint == previousPaint) paint = paints[(System.Array.IndexOf(paints, paint) + 1 + random.Next(paints.Length - 1)) % paints.Length];
            var accents = StyleAccents[style];
            var accent = accents[random.Next(accents.Length)];
            if (accent == paint) accent = accents[(System.Array.IndexOf(accents, accent) + 1) % accents.Length];
            var seat = Seats[random.Next(Seats.Length)];
            var s = (BikeStyle)style;
            var topBox = s == BikeStyle.Delivery || (s != BikeStyle.Retro && random.Next(100) < 18);
            var basket = s == BikeStyle.Delivery ? random.Next(100) < 55 : (s == BikeStyle.Classic || s == BikeStyle.Cub) && random.Next(100) < 20;
            var screen = s == BikeStyle.Classic && random.Next(100) < 22;
            return new BikeLook(s, paint, accent, seat, topBox, basket, screen);
        }

        const string PaintSlot = "#paint", AccentSlot = "#accent";
        static readonly Dictionary<string, (Mesh mesh, string key)[]> bodyCache = new Dictionary<string, (Mesh, string)[]>();
        static readonly Dictionary<Material, string> materialKeys = new Dictionary<Material, string>();

        // Builds the cosmetic body under "Reference vehicle" and the saddle under the seat hinge.
        static void BuildBike(Transform vehicle, Transform seat, BikeLook look)
        {
            if (!bodyCache.TryGetValue(look.MeshKey, out var parts) || parts[0].mesh == null)
            {
                var scratch = Group(null, "Bike body " + look.MeshKey);
                Body(scratch, look);
                parts = MergeBySlot(scratch);
                Object.DestroyImmediate(scratch.gameObject);
                bodyCache[look.MeshKey] = parts;
            }
            foreach (var (mesh, key) in parts)
            {
                var hex = key == PaintSlot ? look.Paint : key == AccentSlot ? look.Accent : key;
                var g = Group(vehicle, "Body " + hex);
                g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mat(hex, hex == "BCCDD5" ? .75f : 0);
            }
            Saddle(seat, look);
        }

        // ---- Shared frame (identical on every style) ----

        static void Wheels(Transform p, float tyreWidth, string hub, bool spokes)
        {
            foreach (var z in new[] { -.64f, .66f })
            {
                Ring(p, "Tyre", new Vector3(0, .29f, z), new Vector3(tyreWidth, .57f, .57f), "202B34");
                Ring(p, "Alloy", new Vector3(0, .29f, z), new Vector3(tyreWidth * .83f, .40f, .40f), "BCCDD5");
                var h = Part(p, "Hub", PrimitiveType.Cylinder, new Vector3(0, .29f, z), new Vector3(.16f, .103f, .16f), hub); h.localEulerAngles = new Vector3(0, 0, 90);
                if (!spokes) continue;
                for (var side = -1; side <= 1; side += 2)
                    for (var spoke = 0; spoke < 6; spoke++)
                    { var a = spoke * Mathf.PI / 3; Rod(p, "Spoke", new Vector3(side * .075f, .29f, z), new Vector3(side * .075f, .29f + Mathf.Sin(a) * .18f, z + Mathf.Cos(a) * .18f), .014f, "202B34"); }
            }
        }

        static void Controls(Transform p, string lampColour, bool roundLamp)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                Rod(p, "Fork", new Vector3(side * .11f, .29f, .66f), new Vector3(side * .11f, .96f, .48f), .031f, "BCCDD5");
                Rod(p, "Handlebar", new Vector3(0, 1.02f, .48f), new Vector3(side * .34f, 1.05f, .43f), .027f, "BCCDD5");
                Rod(p, "Grip", new Vector3(side * .26f, 1.05f, .43f), new Vector3(side * .37f, 1.05f, .43f), .039f, "202B34");
                Ball(p, "Amber indicator", new Vector3(side * .22f, .96f, .65f), new Vector3(.085f, .065f, .065f), "FFBD3F");
                Rod(p, "Brake lever", new Vector3(side * .30f, 1.07f, .46f), new Vector3(side * .38f, 1.04f, .51f), .009f, "BCCDD5");
            }
            if (roundLamp)
            {
                Ball(p, "Headlight bezel", new Vector3(0, 1.01f, .69f), new Vector3(.27f, .27f, .055f), "BCCDD5");
                Ball(p, "Headlight lens", new Vector3(0, 1.01f, .72f), new Vector3(.23f, .23f, .03f), lampColour);
            }
            Box(p, "Plate", new Vector3(0, .48f, -.97f), new Vector3(.21f, .15f, .025f), "F1EEDD");
            Box(p, "Plate text", new Vector3(0, .48f, -.984f), new Vector3(.17f, .04f, .006f), "243744");
            Rod(p, "Stand", new Vector3(-.15f, .3f, -.15f), new Vector3(-.31f, .025f, -.3f), .018f, "202B34");
        }

        static void Rack(Transform p)
        {
            for (var side = -1; side <= 1; side += 2)
                Rod(p, "Rear rack", new Vector3(side * .22f, .88f, -.7f), new Vector3(side * .22f, .87f, -.98f), .017f, "BCCDD5");
            Rod(p, "Rack rail", new Vector3(-.22f, .87f, -.98f), new Vector3(.22f, .87f, -.98f), .017f, "BCCDD5");
        }

        // ---- Body styles ----

        static void Body(Transform p, BikeLook look)
        {
            switch (look.Style)
            {
                case BikeStyle.Cub: Cub(p); break;
                case BikeStyle.Maxi: Maxi(p); break;
                case BikeStyle.Retro: Retro(p); break;
                default: Classic(p); break;
            }
            if (look.TopBox) TopBox(p);
            if (look.Basket) Basket(p);
            if (look.Screen) Box(p, "Flyscreen", new Vector3(0, 1.21f, .60f), new Vector3(.34f, .26f, .015f), "4E5D68").localEulerAngles = new Vector3(-22, 0, 0);
        }

        // Rounded step-through scooter with a leg shield (the lot's original look).
        static void Classic(Transform p)
        {
            Wheels(p, .82f, PaintSlot, true);
            foreach (var z in new[] { -.64f, .66f }) Ball(p, "Rounded mudguard", new Vector3(0, .53f, z), new Vector3(.34f, .17f, .67f), PaintSlot);
            Ball(p, "Rear fairing", new Vector3(0, .61f, -.51f), new Vector3(.59f, .49f, .92f), PaintSlot);
            Box(p, "Side stripe", new Vector3(0, .66f, -.52f), new Vector3(.596f, .035f, .62f), AccentSlot);
            Box(p, "Footboard", new Vector3(0, .31f, .10f), new Vector3(.45f, .07f, .64f), "202B34");
            Ball(p, "Rounded leg shield", new Vector3(0, .63f, .44f), new Vector3(.53f, .76f, .23f), PaintSlot).localEulerAngles = new Vector3(-15, 0, 0);
            Box(p, "Front chrome strip", new Vector3(0, .66f, .568f), new Vector3(.055f, .39f, .02f), "BCCDD5");
            Ball(p, "Lamp housing", new Vector3(0, 1.01f, .57f), new Vector3(.36f, .31f, .27f), PaintSlot);
            Rod(p, "Exhaust", new Vector3(.27f, .32f, -.91f), new Vector3(.27f, .35f, -.25f), .055f, "BCCDD5");
            Box(p, "Tail lamp", new Vector3(0, .65f, -.97f), new Vector3(.22f, .08f, .035f), "F55743");
            Rack(p);
            Controls(p, "F4F0D9", true);
        }

        // Utility step-through (underbone): open tubular spine, exposed engine, long flat seat,
        // big rear rack and a high upswept exhaust.
        static void Cub(Transform p)
        {
            Wheels(p, .62f, "26292E", true);
            Ball(p, "Front mudguard", new Vector3(0, .57f, .68f), new Vector3(.20f, .12f, .62f), PaintSlot);
            Ball(p, "Rear mudguard", new Vector3(0, .58f, -.68f), new Vector3(.24f, .13f, .62f), PaintSlot);
            Rod(p, "Frame spine", new Vector3(0, .43f, .05f), new Vector3(0, .97f, .47f), .075f, PaintSlot);
            Ball(p, "Under-seat body", new Vector3(0, .69f, -.40f), new Vector3(.36f, .34f, .86f), PaintSlot);
            for (var side = -1; side <= 1; side += 2)
            {
                Ball(p, "Side cover badge", new Vector3(side * .175f, .66f, -.30f), new Vector3(.03f, .15f, .27f), AccentSlot);
                Rod(p, "Rear shock", new Vector3(side * .19f, .34f, -.62f), new Vector3(side * .19f, .74f, -.48f), .022f, "BCCDD5");
                Rod(p, "Shock spring", new Vector3(side * .19f, .42f, -.60f), new Vector3(side * .19f, .64f, -.52f), .034f, "C8242F");
                Rod(p, "Footpeg", new Vector3(side * .12f, .30f, .02f), new Vector3(side * .30f, .30f, .02f), .025f, "202B34");
            }
            Ball(p, "Engine", new Vector3(0, .40f, .06f), new Vector3(.30f, .30f, .36f), "BCCDD5");
            for (var i = 0; i < 3; i++) Box(p, "Cylinder fin", new Vector3(0, .43f + i * .05f, .25f), new Vector3(.22f, .02f, .16f), "26292E");
            Rod(p, "Exhaust riser", new Vector3(.12f, .40f, .25f), new Vector3(.25f, .70f, -.05f), .04f, "BCCDD5");
            Rod(p, "Upswept exhaust", new Vector3(.25f, .70f, -.05f), new Vector3(.26f, .74f, -.82f), .052f, "BCCDD5");
            Box(p, "Heat shield", new Vector3(.30f, .74f, -.40f), new Vector3(.025f, .09f, .52f), "8D99A3");
            Box(p, "Big rear rack", new Vector3(0, .875f, -.90f), new Vector3(.40f, .025f, .22f), "26292E");
            Rack(p);
            Ball(p, "Lamp housing", new Vector3(0, 1.01f, .58f), new Vector3(.27f, .27f, .22f), PaintSlot);
            Box(p, "Tail lamp", new Vector3(0, .70f, -.98f), new Vector3(.16f, .10f, .05f), "F55743");
            Controls(p, "F4F0D9", true);
        }

        // Modern sport maxi-scooter: angular cowl, smoked screen, floor tunnel, two-tone wedge tail.
        static void Maxi(Transform p)
        {
            Wheels(p, 1.0f, "26292E", false);
            Ball(p, "Front mudguard", new Vector3(0, .55f, .66f), new Vector3(.30f, .12f, .55f), "26292E");
            Box(p, "Front apron", new Vector3(0, .70f, .50f), new Vector3(.56f, .58f, .18f), PaintSlot).localEulerAngles = new Vector3(-18, 0, 0);
            Box(p, "Upper cowl", new Vector3(0, .99f, .55f), new Vector3(.50f, .26f, .36f), PaintSlot).localEulerAngles = new Vector3(-24, 0, 0);
            Box(p, "Cowl nose", new Vector3(0, .86f, .70f), new Vector3(.30f, .14f, .14f), AccentSlot).localEulerAngles = new Vector3(-35, 0, 0);
            for (var side = -1; side <= 1; side += 2)
                Box(p, "LED headlight", new Vector3(side * .12f, .95f, .735f), new Vector3(.13f, .05f, .03f), "E8F4FF").localEulerAngles = new Vector3(-24, side * 12, 0);
            Box(p, "Smoked screen", new Vector3(0, 1.20f, .50f), new Vector3(.40f, .30f, .02f), "3A4651").localEulerAngles = new Vector3(-32, 0, 0);
            Box(p, "Floor tunnel", new Vector3(0, .43f, .06f), new Vector3(.42f, .20f, .56f), "26292E");
            Box(p, "Floorboard", new Vector3(0, .33f, .10f), new Vector3(.52f, .05f, .62f), "202B34");
            Box(p, "Rear body", new Vector3(0, .67f, -.50f), new Vector3(.52f, .34f, .86f), PaintSlot).localEulerAngles = new Vector3(-6, 0, 0);
            for (var side = -1; side <= 1; side += 2)
                Box(p, "Side panel", new Vector3(side * .265f, .60f, -.44f), new Vector3(.02f, .18f, .70f), AccentSlot).localEulerAngles = new Vector3(-6, 0, 0);
            Box(p, "Underbody", new Vector3(0, .43f, -.46f), new Vector3(.36f, .22f, .66f), "3A3F46");
            Box(p, "Wedge tail", new Vector3(0, .79f, -.95f), new Vector3(.36f, .16f, .22f), PaintSlot).localEulerAngles = new Vector3(16, 0, 0);
            Box(p, "LED tail lamp", new Vector3(0, .80f, -1.06f), new Vector3(.26f, .045f, .03f), "F55743").localEulerAngles = new Vector3(16, 0, 0);
            Rod(p, "Grab rail", new Vector3(-.21f, .92f, -.70f), new Vector3(.21f, .92f, -.70f), .02f, "3A3F46");
            Rod(p, "Sport exhaust", new Vector3(.22f, .35f, -.20f), new Vector3(.25f, .44f, -.92f), .065f, "BCCDD5");
            Box(p, "Exhaust guard", new Vector3(.29f, .44f, -.55f), new Vector3(.025f, .09f, .42f), "26292E");
            Controls(p, "E8F4FF", false);
        }

        // Small motorbike with a fuel tank and finned engine.
        static void Retro(Transform p)
        {
            Wheels(p, .70f, PaintSlot, true);
            foreach (var z in new[] { -.64f, .66f }) Ball(p, "Rounded mudguard", new Vector3(0, .55f, z), new Vector3(.26f, .14f, .62f), PaintSlot);
            Ball(p, "Rear fairing", new Vector3(0, .66f, -.55f), new Vector3(.40f, .30f, .80f), PaintSlot);
            Ball(p, "Fuel tank", new Vector3(0, .82f, .18f), new Vector3(.46f, .36f, .58f), PaintSlot);
            Box(p, "Tank stripe", new Vector3(0, .84f, .18f), new Vector3(.47f, .05f, .40f), AccentSlot);
            Ball(p, "Engine", new Vector3(0, .49f, .04f), new Vector3(.31f, .38f, .36f), "BCCDD5");
            for (var i = 0; i < 5; i++) Box(p, "Cooling fin", new Vector3(0, .39f + i * .046f, .04f), new Vector3(.36f, .018f, .31f), "202B34");
            for (var side = -1; side <= 1; side += 2)
                Ball(p, "Knee pad", new Vector3(side * .22f, .80f, .10f), new Vector3(.04f, .12f, .18f), "202B34");
            Rod(p, "Exhaust", new Vector3(.25f, .34f, -.91f), new Vector3(.24f, .36f, -.10f), .05f, "BCCDD5");
            Ball(p, "Lamp housing", new Vector3(0, 1.01f, .60f), new Vector3(.30f, .30f, .22f), "26292E");
            Box(p, "Tail lamp", new Vector3(0, .70f, -.97f), new Vector3(.20f, .08f, .035f), "F55743");
            Rack(p);
            Controls(p, "80D8F0", true);
        }

        static void TopBox(Transform p)
        {
            // Sits behind the swing of the lifting saddle (hinge radius ~0.93 m), so the seat never passes through it.
            Box(p, "Top box", new Vector3(0, 1.10f, -1.10f), new Vector3(.42f, .30f, .26f), "2B3036");
            Box(p, "Top box lid", new Vector3(0, 1.26f, -1.10f), new Vector3(.44f, .05f, .28f), "3A3F46");
            Box(p, "Top box reflector", new Vector3(0, 1.10f, -1.235f), new Vector3(.30f, .05f, .01f), "F55743");
            Box(p, "Top box plate", new Vector3(0, .955f, -1.08f), new Vector3(.30f, .03f, .22f), "26292E");
        }

        static void Basket(Transform p)
        {
            Box(p, "Basket floor", new Vector3(0, .86f, .88f), new Vector3(.36f, .02f, .26f), "3A3F46");
            for (var side = -1; side <= 1; side += 2)
            {
                Box(p, "Basket side", new Vector3(side * .18f, .95f, .88f), new Vector3(.015f, .18f, .26f), "3A3F46");
                Box(p, "Basket end", new Vector3(0, .95f, .88f + side * .13f), new Vector3(.36f, .18f, .015f), "3A3F46");
            }
            Rod(p, "Basket stay", new Vector3(0, .86f, .80f), new Vector3(0, .98f, .66f), .015f, "3A3F46");
        }

        // ---- Saddles (built on the hinge so TrunkPresentation can lift them) ----

        static void Saddle(Transform seat, BikeLook look)
        {
            var s = look.Seat;
            switch (look.Style)
            {
                case BikeStyle.Cub:
                    Box(seat, "Flat dual seat", new Vector3(0, .875f, -.45f) - SeatHinge, new Vector3(.40f, .11f, .92f), s);
                    Box(seat, "Seat step", new Vector3(0, .925f, -.63f) - SeatHinge, new Vector3(.38f, .05f, .48f), s);
                    Box(seat, "Seat piping", new Vector3(0, .82f, -.45f) - SeatHinge, new Vector3(.41f, .02f, .93f), "BCCDD5");
                    break;
                case BikeStyle.Maxi:
                    Ball(seat, "Rider seat", new Vector3(0, .87f, -.22f) - SeatHinge, new Vector3(.48f, .14f, .50f), s);
                    Ball(seat, "Pillion seat", new Vector3(0, .93f, -.66f) - SeatHinge, new Vector3(.44f, .15f, .48f), s);
                    Box(seat, "Seat stitching", new Vector3(0, .835f, -.45f) - SeatHinge, new Vector3(.47f, .02f, .86f), look.Paint);
                    break;
                case BikeStyle.Retro:
                    Box(seat, "Ribbed seat", new Vector3(0, .88f, -.45f) - SeatHinge, new Vector3(.40f, .10f, .86f), s);
                    for (var i = 0; i < 4; i++) Box(seat, "Seat rib", new Vector3(0, .932f, -.20f - i * .17f) - SeatHinge, new Vector3(.38f, .012f, .025f), "3A3F46");
                    break;
                default:
                    Ball(seat, "Padded saddle", new Vector3(0, .87f, -.43f) - SeatHinge, new Vector3(.53f, .15f, .93f), s);
                    Box(seat, "Saddle seam", new Vector3(0, .835f, -.42f) - SeatHinge, new Vector3(.49f, .025f, .77f), "68424A");
                    break;
            }
        }

        // The authored environment pre-merges the old scooter bodies into static batches ("Batched - Scooter navy", ...).
        // Those keep drawing under the reference bodies and z-fight with them (blotchy two-colour paint), so the
        // scooter-only batches are hidden. "Rubber and saddle" also holds the waste-bin lids/openings: their authored
        // originals (disabled when the batch was baked) are switched back on. Renderers only; colliders are untouched.
        static int RetireAuthoredScooterBatches(HashSet<Transform> bikes)
        {
            const string Prefix = "Batched - ";
            var hidden = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.name.StartsWith(Prefix)) continue;
                var material = r.name.Substring(Prefix.Length);
                if (material.StartsWith("Scooter ") || material == "Safety red" || material == "Rubber and saddle") { r.enabled = false; hidden++; }
            }
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.enabled || r.name.StartsWith(Prefix) || r.sharedMaterial == null || r.sharedMaterial.name != "Rubber and saddle") continue;
                if (r.GetComponentInParent<CampusInteractable>() != null || r.GetComponentInParent<CampusGuard>() != null) continue;
                var onBike = false;
                for (var t = r.transform; t != null && !onBike; t = t.parent) onBike = bikes.Contains(t);
                if (!onBike) r.enabled = true;
            }
            return hidden;
        }

        // Merge a style's parts by material once; paint/accent placeholders stay as slots for per-bike colours.
        static (Mesh mesh, string key)[] MergeBySlot(Transform root)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var m = f.GetComponent<MeshRenderer>().sharedMaterial;
                if (!groups.TryGetValue(m, out var list)) groups[m] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = f.sharedMesh, transform = root.worldToLocalMatrix * f.transform.localToWorldMatrix });
            }
            var result = new List<(Mesh, string)>();
            foreach (var pair in groups)
            {
                var mesh = new Mesh { name = "Bike " + root.name + " " + pair.Key.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray());
                mesh.UploadMeshData(true);
                result.Add((mesh, materialKeys[pair.Key]));
            }
            return result.ToArray();
        }
    }
}
