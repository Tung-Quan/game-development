using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HelmetHustle.LevelTests
{
    // Weather VFX wiring of the saved campus scene: both grade volumes wired on CampusWeather with a
    // global Volume each, the scene camera renders post-processing, and the rain system has a
    // collision plane plus a collision sub-emitter (GDD 1.6 weather look).
    public class WeatherSceneTests
    {
        const string ScenePath = "Assets/HelmetHustle/Scenes/CampusLevel1.unity";
        bool opened;

        [OneTimeSetUp]
        public void OpenScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("Save or discard open scene changes before running the weather scene tests.");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            opened = true;
        }

        // Leaves the user's scene alone when setup was skipped by the dirty-scene guard.
        [OneTimeTearDown]
        public void CloseScene()
        {
            if (!opened) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static Component Named(Object holder, string typeName) =>
            holder is GameObject go ? go.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName)
                : (holder as Component)?.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);

        static object Property(object target, string name)
        {
            var type = target.GetType();
            return type.GetProperty(name)?.GetValue(target) ?? type.GetField(name)?.GetValue(target);
        }

        [Test] public void WeatherGradesHoldAGlobalVolumeEach()
        {
            var weather = Object.FindAnyObjectByType<CampusWeather>();
            Assert.That(weather, Is.Not.Null, "CampusWeather in scene");
            Assert.That(weather.sunnyGrade, Is.Not.Null, "sunnyGrade wired");
            Assert.That(weather.rainyGrade, Is.Not.Null, "rainyGrade wired");

            var profiles = new System.Collections.Generic.List<object>();
            foreach (var grade in new[] { weather.sunnyGrade, weather.rainyGrade })
            {
                var volume = Named(grade, "Volume");
                Assert.That(volume, Is.Not.Null, grade.name + " has a Volume component");
                Assert.That(Property(volume, "isGlobal"), Is.EqualTo(true), grade.name + " is global");
                var profile = Property(volume, "sharedProfile");
                Assert.That(profile, Is.Not.Null, grade.name + " holds a profile");
                profiles.Add(profile);
            }
            Assert.That(profiles[0], Is.Not.SameAs(profiles[1]), "each grade uses its own profile");
        }

        [Test] public void SceneCameraRendersPostProcessing()
        {
            var camera = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(c => c.CompareTag("MainCamera"));
            Assert.That(camera, Is.Not.Null, "scene camera");
            var data = Named(camera, "UniversalAdditionalCameraData");
            Assert.That(data, Is.Not.Null, "camera has URP additional data");
            Assert.That(Property(data, "renderPostProcessing"), Is.EqualTo(true));
        }

        [Test] public void RainCollidesWithAPlaneAndHasACollisionSubEmitter()
        {
            var weather = Object.FindAnyObjectByType<CampusWeather>();
            var rain = weather.rain;
            Assert.That(rain, Is.Not.Null, "rain particle system wired");

            var collision = rain.collision;
            Assert.That(collision.enabled, Is.True, "rain collision module on");
            Assert.That(collision.type, Is.EqualTo(ParticleSystemCollisionType.Planes));
            Assert.That(collision.GetPlane(0), Is.Not.Null, "collision plane assigned");

            var subEmitters = rain.subEmitters;
            Assert.That(subEmitters.enabled, Is.True, "rain sub-emitter module on");
            var splash = subEmitters.GetSubEmitterSystem(0);
            Assert.That(splash, Is.Not.Null, "a sub-emitter exists");
            Assert.That(subEmitters.GetSubEmitterType(0), Is.EqualTo(ParticleSystemSubEmitterType.Collision));
        }
    }
}
