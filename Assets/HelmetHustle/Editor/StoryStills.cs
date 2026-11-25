using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HelmetHustle.Editor
{
    // Owner: Trúc. Renders the campus still of Đại Ca's intro (Resources/Story/intro_campus.png) from the saved
    // CampusLevel1 scene, so the story frame always shows the current map. The other stills are drawn by
    // Docs/Art/Story/draw_story_stills.py.
    //   Menu: Helmet Hustle > Render Story Stills
    //   Batch: Unity -batchmode -projectPath . -executeMethod HelmetHustle.Editor.StoryStills.RenderCampus -quit
    // Optional "-storyShots <folder>" renders every candidate angle to that folder instead.
    public static class StoryStills
    {
        const string ScenePath = "Assets/HelmetHustle/Scenes/CampusLevel1.unity";
        const string Output = "Assets/HelmetHustle/Resources/Story/intro_campus.png";
        const int Width = 960, Height = 540;

        readonly struct Shot
        {
            public readonly string Name; public readonly Vector3 Camera, Target; public readonly float Fov;
            public Shot(string name, Vector3 camera, Vector3 target, float fov) { Name = name; Camera = camera; Target = target; Fov = fov; }
        }

        static readonly Shot Chosen = new Shot("canopy-row", new Vector3(-3, 6, -29), new Vector3(-14, 1.2f, -18), 48);

        static readonly Shot[] Candidates =
        {
            Chosen,
            new Shot("gate-into-lot", new Vector3(-3, 7.5f, -50), new Vector3(0, 0.5f, -16), 55),
            new Shot("overview-west", new Vector3(-43, 37, -52), new Vector3(0, 1, 1), 50),
            new Shot("overview-east", new Vector3(43, 39, -49), new Vector3(0, 1, 1), 50),
            new Shot("guard-patrol", new Vector3(-5, 4, -14), new Vector3(0, 1, -6), 48),
            new Shot("map-centre", new Vector3(0, 26, -34), new Vector3(0, 0, 2), 60),
        };

        // Scenes cannot be opened in Play Mode.
        [MenuItem("Helmet Hustle/Render Story Stills", true)]
        static bool CanRender() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Helmet Hustle/Render Story Stills")]
        public static void RenderCampus()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("StoryStills: stop Play Mode before rendering."); return; }
            var folder = CommandLineValue("-storyShots");
            // Opening the scene replaces whatever is open, so let the user save first (or cancel), and put it back afterwards.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previous = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                foreach (var shot in Candidates) Render(shot, Path.Combine(folder, shot.Name + ".png"));
                Debug.Log($"StoryStills: wrote {Candidates.Length} candidates to {folder}");
            }
            else
            {
                Render(Chosen, Output);
                AssetDatabase.ImportAsset(Output);
                Debug.Log("StoryStills: wrote " + Output);
            }
            // Hiding the station labels marks the scene modified although nothing changed, so reload the saved scenes
            // the user had open (or the saved CampusLevel1 when nothing was open, as in batch mode).
            var saved = SavedScenes(previous);
            if (saved.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(saved);
            else EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // The previous setup without untitled scenes, which cannot be reopened, and with a loaded scene active
        // (RestoreSceneManagerSetup needs one). Empty when nothing saved and loaded was open.
        static SceneSetup[] SavedScenes(SceneSetup[] setup)
        {
            var saved = setup.Where(s => !string.IsNullOrEmpty(s.path)).ToArray();
            if (!saved.Any(s => s.isLoaded)) return Array.Empty<SceneSetup>();
            if (!saved.Any(s => s.isActive && s.isLoaded))
            {
                foreach (var s in saved) s.isActive = false;
                saved.First(s => s.isLoaded).isActive = true;
            }
            return saved;
        }

        static void Render(Shot shot, string path)
        {
            var cameraObject = new GameObject("Story still camera", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false; camera.nearClipPlane = .08f; camera.farClipPlane = 250f; camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = shot.Fov;
            camera.transform.position = shot.Camera;
            camera.transform.LookAt(shot.Target);
            // Floating station labels are gameplay aids, not part of the scenery.
            var hidden = UnityEngine.Object.FindObjectsByType<CampusInteractable>()
                .Where(x => x.visual != null && x.interaction != InteractionKind.Shop && x.interaction != InteractionKind.Deposit && x.visual.activeSelf)
                .Select(x => x.visual).ToArray();
            foreach (var visual in hidden) visual.SetActive(false);
            var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            target.antiAliasing = 4;
            var previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                foreach (var visual in hidden) if (visual != null) visual.SetActive(true);
                camera.targetTexture = null;
                RenderTexture.active = previous;
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        static string CommandLineValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, flag);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
