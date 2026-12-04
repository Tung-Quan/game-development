using System;
using HelmetHustle.Domain;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Student witnesses (CampusStudents): the host decides who saw what; every client shows the shout.
    public sealed partial class HustleMatch
    {
        public static event Action<int> StudentShouted;

        public void StudentWitness(int student, ulong actor, Vector3 position)
        {
            if (!IsServer || Phase.Value != RoundPhase.Playing) return;
            DispatchNearestGuard(actor, position);
            Feedback(actor, "Một sinh viên thấy bạn và la lên gọi bảo vệ!");
            StudentShoutRpc(student);
        }

        [Rpc(SendTo.ClientsAndHost)] void StudentShoutRpc(int student, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            StudentShouted?.Invoke(student);
        }
    }
}
