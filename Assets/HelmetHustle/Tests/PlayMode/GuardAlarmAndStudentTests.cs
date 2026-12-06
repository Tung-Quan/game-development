using System.Collections;
using System.Linq;
using Blocks.Gameplay.Core;
using HelmetHustle.Domain;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HelmetHustle.Tests
{
    // A bike alarm sends the nearest free guard straight to the bike, beyond normal hearing range, and
    // ambient students are decoration that can call a guard but never block anyone.
    public sealed class GuardAlarmAndStudentTests
    {
        HustleMatch match;
        HustlePlayer player;

        [UnitySetUp] public IEnumerator StartRound()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            HustleConnection.Instance.StartLocal(false);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustlePlayer.Local == null || HustleMatch.Instance == null || HustleMatch.Instance.Model == null || !HustleMatch.Instance.Registered) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            match = HustleMatch.Instance; player = HustlePlayer.Local;
            Assert.That(player, Is.Not.Null);
            match.RequireReady = false;
            match.StartRoundRpc();
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing));
        }

        [UnityTearDown] public IEnumerator StopHost()
        {
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            yield return null;
            if (NetworkManager.Singleton != null) Object.Destroy(NetworkManager.Singleton.gameObject);
            var director = CoreDirector.GetInstance();
            if (director != null) Object.Destroy(director.gameObject);
            var soundPool = GameObject.Find("SoundSystemSources");
            if (soundPool != null) Object.Destroy(soundPool);
            yield return null;
        }

        static float Ground(Vector3 a, Vector3 b) { var d = a - b; d.y = 0; return d.magnitude; }

        [UnityTest] public IEnumerator BikeAlarmSendsTheNearestFreeGuardBeyondHearingRange()
        {
            yield return null;
            var guards = Object.FindObjectsByType<CampusGuard>();
            Assert.That(guards, Is.Not.Empty);
            var alarm = Object.FindObjectsByType<CampusInteractable>().Where(s => s.bikeId >= 0 && s.interaction == InteractionKind.Trunk)
                .Select(s => s.transform.position)
                .Where(p => guards.Min(g => Ground(g.transform.position, p)) > match.config.loudHearingRange + 1 &&
                            guards.Min(g => Ground(g.transform.position, p)) < match.config.alarmResponseRange - 1)
                .Cast<Vector3?>().FirstOrDefault();
            if (alarm == null) Assert.Ignore("No bike sits between hearing range and alarm response range of the guards.");
            var nearest = guards.OrderBy(g => Ground(g.transform.position, alarm.Value)).First();
            foreach (var guard in guards) guard.Mode.Value = GuardMode.Patrol;

            match.EmitSound(alarm.Value, match.config.loudHearingRange, true, WorldSound.BikeAlarm);
            Assert.That(nearest.Mode.Value, Is.EqualTo(GuardMode.Investigate), "the nearest guard responds even beyond 14 m");
            Assert.That(guards.Count(g => g.Mode.Value == GuardMode.Investigate), Is.EqualTo(1), "only one guard is sent");

            var start = Ground(nearest.transform.position, alarm.Value);
            yield return new WaitForSeconds(1.5f);
            var agent = nearest.GetComponent<UnityEngine.AI.NavMeshAgent>();
            Assert.That(agent.speed, Is.EqualTo(match.config.guardAlarmSpeed).Within(.01f), "alarm response uses the brisk speed");
            Assert.That(Ground(nearest.transform.position, alarm.Value), Is.LessThan(start), "the guard heads to the alarm");
        }

        [UnityTest] public IEnumerator BikeAlarmRedirectsAGuardWhoIsAlreadyInvestigating()
        {
            yield return null;
            var guard = Object.FindObjectsByType<CampusGuard>().First();
            var here = guard.transform.position;
            guard.Mode.Value = GuardMode.Investigate;
            match.EmitSound(here + Vector3.right * 4, 1, true, WorldSound.BikeAlarm);
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Investigate));
            Assert.That(guard.ModeStarted.Value, Is.EqualTo(match.Now).Within(.05), "the alarm restarts the investigation at the new spot");
        }

        [UnityTest] public IEnumerator StudentsWalkInWithoutCollidersAndTheirShoutCallsAGuard()
        {
            var students = CampusStudents.Instance;
            Assert.That(students, Is.Not.Null, "students bootstrap with the scene");
            var deadline = Time.realtimeSinceStartup + 15;
            while (students.ActiveCount == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(students.ActiveCount, Is.GreaterThan(0), "students appear early in the round");
            foreach (var body in students.ActiveStudents)
            {
                Assert.That(body.GetComponentsInChildren<Collider>(true), Is.Empty, "students never block movement");
                // Humanoid student: a skinned body plus face/hair parts. Box student: >10 parts.
                var humanoid = body.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0;
                Assert.That(body.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(humanoid ? 4 : 10), "student rig is built");
            }

            foreach (var guard in Object.FindObjectsByType<CampusGuard>()) guard.Mode.Value = GuardMode.Patrol;
            var spot = Object.FindObjectsByType<CampusGuard>().First().transform.position + Vector3.forward * 5;
            match.StudentWitness(0, player.OwnerClientId, spot);
            Assert.That(Object.FindObjectsByType<CampusGuard>().Count(g => g.Mode.Value == GuardMode.Investigate), Is.EqualTo(1),
                "a student's shout sends one guard");
        }
    }
}
