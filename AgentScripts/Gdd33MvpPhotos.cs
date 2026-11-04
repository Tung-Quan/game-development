using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using HelmetHustle;

// Render presentation screenshots from the saved GDD v3.3 scene without entering Play Mode.
public static class Gdd33MvpPhotos
{
    const string Output = @"C:\Users\tungq\Downloads\HelmetHustle-MVP-Photos-Curated";

    sealed class Shot
    {
        public string Name;
        public Vector3 Camera;
        public Vector3 Target;
        public float Fov;

        public Shot(string name, Vector3 camera, Vector3 target, float fov = 52f)
        { Name = name; Camera = camera; Target = target; Fov = fov; }
    }

    public static object Capture()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before capturing the saved scene.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/HelmetHustle/Scenes/CampusLevel1.unity")
            throw new InvalidOperationException("Open CampusLevel1 before capturing screenshots.");

        Directory.CreateDirectory(Output);
        var cameraObject = new GameObject("Temporary MVP screenshot camera", typeof(Camera));
        cameraObject.hideFlags = HideFlags.HideAndDontSave;
        var camera = cameraObject.GetComponent<Camera>();
        camera.enabled = false;
        camera.nearClipPlane = .08f;
        camera.farClipPlane = 220f;
        camera.allowHDR = true;
        camera.allowMSAA = true;
        camera.clearFlags = CameraClearFlags.Skybox;

        var hiddenStationVisuals = UnityEngine.Object.FindObjectsByType<CampusInteractable>()
            .Where(x => x.visual != null && x.interaction != InteractionKind.Shop && x.interaction != InteractionKind.Deposit)
            .Select(x => new { visual = x.visual, wasActive = x.visual.activeSelf }).ToArray();
        foreach (var entry in hiddenStationVisuals) entry.visual.SetActive(false);

        var shots = new[]
        {
            new Shot("01-campus-overview", new Vector3(-43, 37, -52), new Vector3(0, 1, 1), 50),
            new Shot("02-entry-gate", new Vector3(-7, 5.5f, -51), new Vector3(-7, 3, -39.75f), 45),
            new Shot("03-southwest-canopy", new Vector3(-3, 6, -29), new Vector3(-14, 1.2f, -18), 48),
            new Shot("04-southeast-canopy", new Vector3(3, 6, -29), new Vector3(14, 1.2f, -18), 48),
            new Shot("05-northwest-bike-row", new Vector3(-5, 3.2f, 2), new Vector3(-14, 1.2f, 17), 48),
            new Shot("06-northeast-bike-row", new Vector3(5, 3.2f, 2), new Vector3(14, 1.2f, 17), 48),
            new Shot("07-scooter-detail", new Vector3(-18, 5, -33), new Vector3(-14, 1, -18), 46),
            new Shot("08-shop", new Vector3(-7, 3.2f, -40), new Vector3(-7, 1.2f, -33), 45),
            new Shot("09-deposit-queue", new Vector3(7, 3.2f, -40), new Vector3(7, 1.2f, -33), 45),
            new Shot("10-guard-booth", new Vector3(-17, 3.2f, 1), new Vector3(-23.8f, 1.5f, 5), 45),
            new Shot("11-guard-patrol", new Vector3(-5, 4, -14), new Vector3(0, 1, -6), 48),
            new Shot("12-campus-crosswalk", new Vector3(8, 4.5f, -2), new Vector3(4, .4f, -12), 52),
            new Shot("13-overview-east", new Vector3(43, 39, -49), new Vector3(0, 1, 1), 50),
            new Shot("14-map-center", new Vector3(0, 26, -34), new Vector3(0, 0, 2), 60),
        };

        try
        {
            foreach (var shot in shots) SaveShot(camera, shot);
        }
        finally
        {
            foreach (var entry in hiddenStationVisuals) if (entry.visual != null) entry.visual.SetActive(entry.wasActive);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }

        var manifest = String.Join(Environment.NewLine, shots.Select(s => s.Name + ".png"));
        File.WriteAllText(Path.Combine(Output, "README.txt"), "Helmet Hustle MVP — 1920×1080 scene captures from CampusLevel1\r\nRendered from the saved Unity scene; not captured during Play Mode.\r\n\r\n" + manifest + "\r\n");
        return new { directory = Output, scene = scene.path, count = shots.Length, files = shots.Select(s => s.Name + ".png").ToArray() };
    }

    static void SaveShot(Camera camera, Shot shot)
    {
        camera.fieldOfView = shot.Fov;
        camera.transform.position = shot.Camera;
        camera.transform.LookAt(shot.Target);
        const int width = 1920, height = 1080;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        target.antiAliasing = 4;
        var previous = RenderTexture.active;
        var previousTarget = camera.targetTexture;
        Texture2D image = null;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Output, shot.Name + ".png"), image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            if (image != null) UnityEngine.Object.DestroyImmediate(image);
            RenderTexture.ReleaseTemporary(target);
        }
    }
}
