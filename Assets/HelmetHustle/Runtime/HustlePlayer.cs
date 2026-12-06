using System.Collections.Generic;
using System.Linq;
using Blocks.Gameplay.Core;
using HelmetHustle.Domain;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HelmetHustle
{
    public sealed class HustlePlayer : NetworkBehaviour, IPlayerAddon
    {
        public static HustlePlayer Local { get; private set; }
        public readonly NetworkVariable<int> BagTag = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<int> Character = new NetworkVariable<int>();
        public readonly NetworkVariable<int> CarryCount = new NetworkVariable<int>();
        public readonly NetworkVariable<float> Stamina = new NetworkVariable<float>(100);
        public readonly NetworkVariable<bool> SprintLocked = new NetworkVariable<bool>();
        public readonly NetworkVariable<bool> ServerSprinting = new NetworkVariable<bool>();
        public readonly NetworkVariable<double> StunnedUntil = new NetworkVariable<double>();
        public readonly NetworkVariable<double> ProtectedUntil = new NetworkVariable<double>();
        public readonly NetworkVariable<double> RespawnAt = new NetworkVariable<double>();

        public Vector3 Eye => transform.position + Vector3.up * 1.45f;
        public string Prompt { get; private set; } = "";
        public float StealProgress { get; private set; }
        readonly NetworkVariable<CrewAnimationState> animationState = new NetworkVariable<CrewAnimationState>();
        CrewRig rig;
        CrewAnimationState reaction;
        double reactionUntil;
        // What the crosshair is on, for the first-time prompts (HustleUI). Read-only view of the targeting below.
        // Empty while the player cannot act (modal, caught, between rounds), when the targeting below is not refreshed.
        public FirstTimePrompts.Target LookingAt => string.IsNullOrEmpty(Prompt) ? FirstTimePrompts.Target.None
            : victim != null ? FirstTimePrompts.Target.Rival
            : target == null ? FirstTimePrompts.Target.None
            : target.interaction == InteractionKind.Trunk ? FirstTimePrompts.Target.Trunk
            : target.interaction == InteractionKind.Raincoat ? FirstTimePrompts.Target.Raincoat
            : target.interaction == InteractionKind.Mirror ? FirstTimePrompts.Target.Mirror
            : target.interaction == InteractionKind.Shop ? FirstTimePrompts.Target.Shop
            : target.interaction == InteractionKind.Deposit ? FirstTimePrompts.Target.Deposit
            : FirstTimePrompts.Target.None;
        CorePlayerManager core;
        CampusInteractable target;
        HustlePlayer victim;
        float nextRegister, nextHeartbeat, lastStaminaSync;
        double lastSprintStopped;
        bool stealing, interactionHeld, sprintRequested;
        // The station this player is aiming at or holding E on (HUD countdown captions read it).
        public CampusInteractable Target => target;

        public static Vector3 SpawnPoint(ulong id) => PlayerSpawnArea.TryGetSlot(id, out var slot) ? slot : new Vector3(-9f + (id % 4) * 2f, .15f, -52.5f);
        public void Initialize(CorePlayerManager playerManager) => core = playerManager;
        public void OnPlayerSpawn() { }
        public void OnPlayerDespawn() { }
        public void OnLifeStateChanged(PlayerLifeState previous, PlayerLifeState current) { }

        public override void OnNetworkSpawn()
        {
            core = GetComponent<CorePlayerManager>();
            if (IsServer) lastSprintStopped = HustleMatch.Instance != null ? HustleMatch.Instance.Now : 0;
            if (IsClient)
            {
                Character.OnValueChanged += ChangeCrewRole;
                ChangeCrewRole(0, Character.Value);
            }
            if (!IsOwner) return;
            Local = this;
            core.CoreMovement.SetPosition(SpawnPoint(OwnerClientId));
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
            Character.OnValueChanged -= ChangeCrewRole;
            rig?.Dispose();
            rig = null;
            reactionUntil = 0;
        }

        void ChangeCrewRole(int previous, int current)
        {
            rig?.Dispose();
            rig = CrewRig.Replace(transform, (CrewRole)Mathf.Clamp(current, 0, 2), IsOwner);
        }

        internal void PlayCrewReaction(CrewPose pose, double now, double duration)
        {
            if (!IsServer) return;
            reaction = new CrewAnimationState { Pose = pose, Started = now };
            reactionUntil = now + duration;
        }

        void LateUpdate()
        {
            var match = HustleMatch.Instance;
            if (!IsSpawned || match == null || !match.IsSpawned) return;
            var now = match.Now;
            if (IsServer)
            {
                var next = CrewPose.Idle;
                var useReaction = false;
                if (match.Phase.Value == RoundPhase.Playing)
                {
                    if (RespawnAt.Value > now) next = CrewPose.Caught;
                    else if (StunnedUntil.Value > now) next = CrewPose.Slip;
                    else if (reactionUntil > now) { next = reaction.Pose; useReaction = true; }
                    else next = match.GetCrewAction(OwnerClientId);
                }
                else reactionUntil = 0;

                var current = animationState.Value;
                if (current.Pose != next || (useReaction && current.Started != reaction.Started))
                    animationState.Value = new CrewAnimationState { Pose = next, Started = useReaction ? reaction.Started : now };
            }

            var state = animationState.Value;
            if (rig != null) rig.Tick(state.Pose, now, state.Started, ServerSprinting.Value);
        }

        public void SetCharacter(int value)
        {
            if (IsServer) Character.Value = Mathf.Clamp(value, 0, 2);
        }

        public void SetCarriedCount(int value)
        {
            if (IsServer) CarryCount.Value = Mathf.Max(0, value);
        }

        public void SetServerSprint(bool value)
        {
            if (!IsServer) return;
            var match = HustleMatch.Instance;
            var allowed = value && match != null && match.Model != null && match.Model.CanAct(OwnerClientId, match.Now) &&
                !SprintLocked.Value && Stamina.Value > 0 && match.Phase.Value == RoundPhase.Playing;
            if (ServerSprinting.Value == allowed) return;
            ServerSprinting.Value = allowed;
            if (!allowed && match != null) lastSprintStopped = match.Now;
        }

        public void SetCapturedUntil(double until)
        {
            if (IsServer) StunnedUntil.Value = System.Math.Max(StunnedUntil.Value, until);
        }

        public void MoveToGuardRoom(Vector3 position, double releaseAt)
        {
            if (!IsServer) return;
            StunnedUntil.Value = releaseAt;
            RespawnAt.Value = releaseAt;
            SetServerSprint(false);
            if (core != null) core.CoreMovement.SetPosition(position, false);
            TeleportOwnerRpc(position, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
        }

        public void ReturnToSpawn()
        {
            if (!IsServer) return;
            var position = SpawnPoint(OwnerClientId);
            if (core != null) core.CoreMovement.SetPosition(position, false);
            TeleportOwnerRpc(position, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)] void TeleportOwnerRpc(Vector3 position, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId && IsOwner && core != null)
                core.CoreMovement.SetPosition(position);
        }

        void Update()
        {
            if (!IsSpawned) return;
            var match = HustleMatch.Instance;
            if (IsServer)
            {
                TickStamina(match);
                if (match != null && match.IsSpawned) match.TickSlipAreas(this);
            }
            if (!IsOwner || core == null || match == null || !match.IsSpawned) return;

            if (!match.Registered && Time.unscaledTime >= nextRegister)
            {
                nextRegister = Time.unscaledTime + 1;
                match.RegisterRpc(HustleConnection.Instance != null ? HustleConnection.Instance.PlayerName : "Player");
            }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            var ui = HustleUI.Instance;
            if (keyboard.tabKey.wasPressedThisFrame) ui?.ToggleMissionList();
            if (keyboard.bKey.wasPressedThisFrame) ui?.ToggleBackpack();
            if (keyboard.escapeKey.wasPressedThisFrame) ui?.TogglePause();

            var actionBusy = match.LocalInteracting || match.LocalStealing;
            var canAct = match.Phase.Value == RoundPhase.Playing && match.Now >= StunnedUntil.Value &&
                !(ui != null && ui.ModalOpen);
            var canMove = canAct && !actionBusy;
            core.SetMovementInputEnabled(canMove);
            core.CoreCamera.SetLookSensitivity(canMove ? HustleSettings.LookSensitivity : 0);

            var count = match.LocalState.items != null ? match.LocalState.items.Length : CarryCount.Value;
            var loadMultiplier = Mathf.Max(.7f, 1f - .02f * count);
            core.CoreMovement.moveSpeed = match.config.walkingSpeed * loadMultiplier;
            core.CoreMovement.sprintSpeed = (Character.Value == (int)PlayerCharacter.Runner ? match.config.runnerSprintSpeed : match.config.sprintSpeed) * loadMultiplier;

            KeepTemplateStaminaTopped();
            var wantsSprint = canMove && core.CoreMovement.MoveInput.sqrMagnitude > .01f &&
                keyboard.leftShiftKey.isPressed && !SprintLocked.Value && Stamina.Value > 0;
            core.CoreMovement.SetSprintState(wantsSprint);
            if (wantsSprint != sprintRequested)
            {
                sprintRequested = wantsSprint;
                match.SprintStateRpc(sprintRequested);
            }

            if (!canAct)
            {
                if (sprintRequested) { sprintRequested = false; match.SprintStateRpc(false); }
                CancelSteal(match); CancelInteraction(match); Prompt = ""; return;
            }

            // Keep the victim selected while a theft is held, even when they turn.
            if (!interactionHeld && !stealing) FindTarget();
            Prompt = MakePrompt(target, victim, match);
            if (!actionBusy && keyboard.eKey.wasPressedThisFrame)
            {
                if (target != null)
                {
                    switch (target.interaction)
                    {
                        case InteractionKind.Shop: match.OpenShopRpc(); break;
                        case InteractionKind.Deposit:
                            // More items than the Item List still needs: the player picks which ones go in.
                            if (ui != null && ui.NeedsDepositChoice(match)) ui.OpenDepositChoice();
                            else match.JoinDepositRpc();
                            break;
                        case InteractionKind.Trunk:
                        case InteractionKind.Raincoat:
                        case InteractionKind.Mirror:
                            interactionHeld = true; nextHeartbeat = 0;
                            match.BeginInteractionRpc(target.id, target.Revision);
                            break;
                    }
                }
                else if (victim != null && victim.BagTag.Value >= 0)
                {
                    stealing = true; nextHeartbeat = 0;
                    match.BeginStealRpc(victim.OwnerClientId);
                }
            }
            if (interactionHeld)
            {
                if (!keyboard.eKey.isPressed) CancelInteraction(match);
                else if (match.LocalInteracting && Time.unscaledTime >= nextHeartbeat)
                { nextHeartbeat = Time.unscaledTime + .1f; match.HoldInteractionRpc(); }
            }
            if (stealing)
            {
                if (!keyboard.eKey.isPressed || victim == null) CancelSteal(match);
                else
                {
                    StealProgress = match.LocalStealing ? Mathf.Clamp01((float)(match.Now - match.LocalStealStart) / match.config.stealSeconds) : 0;
                    if (match.LocalStealing && Time.unscaledTime >= nextHeartbeat)
                    { nextHeartbeat = Time.unscaledTime + .1f; match.HoldStealRpc(); }
                }
            }
        }

        // GDD 1.3 E: only Helmet Hustle's Stamina limits sprint. The template keeps its own stamina bar and
        // stops sprint when it runs out, so keep that bar topped up rather than editing template code.
        void KeepTemplateStaminaTopped()
        {
            var stats = core.CoreStats;
            if (stats == null) return;
            var max = stats.GetMaxValue(StatKeys.Stamina);
            var current = stats.GetCurrentValue(StatKeys.Stamina);
            // Each change is sent over the network, so refill only once it falls below half.
            if (max > 0 && current < max * .5f) stats.ModifyStat(StatKeys.Stamina, max - current);
        }

        void TickStamina(HustleMatch match)
        {
            if (match == null || match.Model == null || match.Phase.Value != RoundPhase.Playing) return;
            var now = match.Now; var dt = Time.deltaTime;
            if (ServerSprinting.Value)
            {
                if (!match.Model.CanAct(OwnerClientId, now) || SprintLocked.Value || Stamina.Value <= 0)
                    SetServerSprint(false);
                else
                {
                    var drain = match.config.sprintDrain + (match.Weather.Value == 0 ? match.config.sunnySprintDrain - match.config.sprintDrain : 0);
                    Stamina.Value = Mathf.Max(0, Stamina.Value - drain * dt);
                    if (Stamina.Value <= 0) { SprintLocked.Value = true; SetServerSprint(false); }
                }
            }
            else if (now >= lastSprintStopped + match.config.staminaRegenDelay)
            {
                Stamina.Value = Mathf.Min(match.config.maxStamina, Stamina.Value + match.config.staminaRegeneration * dt);
                if (SprintLocked.Value && Stamina.Value >= match.config.sprintUnlockThreshold) SprintLocked.Value = false;
            }
            match.Model.SetStamina(OwnerClientId, Stamina.Value, SprintLocked.Value);
        }

        static string MakePrompt(CampusInteractable station, HustlePlayer other, HustleMatch match)
        {
            if (station != null)
            {
                switch (station.interaction)
                {
                    case InteractionKind.Trunk: return station.IsOpen ? "[HOLD E] Search the opened trunk" : "[HOLD E] Open trunk / Lockpick required";
                    case InteractionKind.Raincoat: return "[HOLD E] Take common raincoat";
                    case InteractionKind.Mirror: return "[HOLD E] Remove mirror / Wrench required";
                    case InteractionKind.Shop: return "[E] Shop — Lockpick $14 / Wrench $12";
                    case InteractionKind.Deposit:
                        if (match.IsQueueProtected(NetworkManager.Singleton.LocalClientId)) return "In the Deposit queue — leave the marked area to lose your place";
                        return DepositMayReplace(match.LocalState, match) ? "[E] Join Deposit queue  ·  a lower-value item may be replaced" : "[E] Join Deposit queue";
                }
            }
            if (other != null && other.BagTag.Value >= 0) return "[HOLD E] Pickpocket from behind";
            return "";
        }

        static bool DepositMayReplace(PrivateState state, HustleMatch match)
        {
            if (state == null || state.items == null || state.deposited == null) return false;
            foreach (var item in state.items)
            {
                var required = item.kind == (int)ItemKind.Helmet ? match.RequiredHelmets.Value :
                    item.kind == (int)ItemKind.Raincoat ? match.RequiredRaincoats.Value : match.RequiredMirrors.Value;
                var current = state.deposited.Where(x => x.kind == item.kind).ToArray();
                if (required > 0 && current.Length >= required && current.Min(x => x.value) < item.value) return true;
            }
            return false;
        }

        void CancelSteal(HustleMatch match)
        {
            if (stealing) match.CancelStealRpc();
            stealing = false; StealProgress = 0;
        }

        void CancelInteraction(HustleMatch match)
        {
            if (interactionHeld) match.CancelInteractionRpc();
            interactionHeld = false;
        }

        void FindTarget()
        {
            target = null; victim = null;
            var camera = Camera.main;
            if (camera == null) return;
            var hits = Physics.RaycastAll(camera.transform.position, camera.transform.forward, 3.2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;
                var other = hit.collider.GetComponentInParent<HustlePlayer>();
                if (other != null && other != this) { victim = other; return; }
                var station = hit.collider.GetComponentInParent<CampusInteractable>();
                if (station != null && station.Available) { target = station; return; }
                if (hit.collider.GetComponentInParent<CampusGuard>() != null) continue;
                if (hit.transform.name.StartsWith("Scooter ", System.StringComparison.Ordinal)) continue;
                if (hit.collider.gameObject.layer == LayerMask.NameToLayer("Ignore Raycast")) continue;
                return;
            }
        }
    }
}
