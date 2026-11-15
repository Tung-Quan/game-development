using System;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace HelmetHustle
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class HustleUI : MonoBehaviour
    {
        public static HustleUI Instance { get; private set; }
        VisualElement root, menu, lobby, hud, mission, pause, shop, results;
        Label timer, weather, objectives, missionObjectives, inventory, notice, prompt, room, resultText, status, guardAlert, shopSummary, rewardStatus;
        TextField nameInput, addressInput, codeInput;
        Button readyButton;
        Label resultsHeading;
        IntegerField lockpickCount, wrenchCount;
        ProgressBar theft, collection, stamina;
        bool missionOpen, pauseOpen, shopOpen;
        int pendingCharacter = -1;
        float nextRefresh;

        public bool ModalOpen => missionOpen || pauseOpen || shopOpen || HustleMatch.Instance == null || HustleMatch.Instance.Phase.Value != RoundPhase.Playing;

        void OnEnable()
        {
            Instance = this;
            root = GetComponent<UIDocument>().rootVisualElement;
            menu = root.Q("menuPanel"); lobby = root.Q("lobbyPanel"); hud = root.Q("hud");
            mission = root.Q("missionPanel"); pause = root.Q("pausePanel"); shop = root.Q("shopPanel"); results = root.Q("resultsPanel");
            timer = root.Q<Label>("timer"); weather = root.Q<Label>("weather"); objectives = root.Q<Label>("objectives");
            missionObjectives = root.Q<Label>("missionObjectives");
            inventory = root.Q<Label>("inventory"); notice = root.Q<Label>("notice"); prompt = root.Q<Label>("prompt");
            room = root.Q<Label>("roomStatus"); resultText = root.Q<Label>("resultText"); status = root.Q<Label>("menuStatus");
            guardAlert = root.Q<Label>("guardAlert"); shopSummary = root.Q<Label>("shopSummary"); rewardStatus = root.Q<Label>("rewardStatus");
            nameInput = root.Q<TextField>("playerName"); addressInput = root.Q<TextField>("address"); codeInput = root.Q<TextField>("roomCode");
            lockpickCount = root.Q<IntegerField>("lockpickCount"); wrenchCount = root.Q<IntegerField>("wrenchCount");
            theft = root.Q<ProgressBar>("theftProgress"); collection = root.Q<ProgressBar>("collectionProgress"); stamina = root.Q<ProgressBar>("stamina");

            root.Q<Button>("soloButton").clicked += () => { SetName(); HustleConnection.Instance.StartLocal(true); };
            root.Q<Button>("localHostButton").clicked += () => { SetName(); HustleConnection.Instance.StartLocal(false); };
            root.Q<Button>("localJoinButton").clicked += () => { SetName(); HustleConnection.Instance.JoinLocal(addressInput.value); };
            root.Q<Button>("onlineHostButton").clicked += () => { SetName(); HustleConnection.Instance.CreateOnline(); };
            root.Q<Button>("onlineJoinButton").clicked += () => { SetName(); HustleConnection.Instance.JoinOnline(codeInput.value); };
            root.Q<Button>("startButton").clicked += () => HustleConnection.Instance.StartRound();
            resultsHeading = results?.Q<Label>(className: "eyebrow");
            readyButton = root.Q<Button>("readyButton");
            if (readyButton != null) readyButton.clicked += () => { var match = HustleMatch.Instance; if (match != null && match.Registered) match.SetReadyRpc(!match.LocalState.ready); };
            root.Q<Button>("nextRoundButton").clicked += () => HustleConnection.Instance.StartRound();
            foreach (var button in root.Query<Button>(className: "leave-button").ToList()) button.clicked += () => HustleConnection.Instance.Leave();
            root.Q<Button>("closeMission").clicked += ToggleMissionList;
            root.Q<Button>("resumeButton").clicked += TogglePause;
            root.Q<Button>("buyToolsButton").clicked += BuyTools;
            root.Q<Button>("closeShop").clicked += () => shopOpen = false;
            root.Q<Button>("characterRunner").clicked += () => SelectCharacter(PlayerCharacter.Runner);
            root.Q<Button>("characterTechnician").clicked += () => SelectCharacter(PlayerCharacter.Technician);
            root.Q<Button>("characterCarrier").clicked += () => SelectCharacter(PlayerCharacter.Carrier);
            if (HustleConnection.Instance != null) nameInput.value = HustleConnection.Instance.PlayerName;
            addressInput.value = "127.0.0.1";
            lockpickCount.value = 1; wrenchCount.value = 1;
        }

        void SetName() => HustleConnection.Instance.SelectProfile(nameInput.value);
        void SelectCharacter(PlayerCharacter character)
        {
            var match = HustleMatch.Instance;
            if (match == null) return;
            if (!match.Registered) { pendingCharacter = (int)character; return; }
            pendingCharacter = -1;
            match.SelectCharacterRpc((int)character);
        }

        public void ToggleMissionList()
        {
            missionOpen = !missionOpen; pauseOpen = false; shopOpen = false;
        }

        public void TogglePause()
        {
            if (shopOpen || missionOpen) { shopOpen = false; missionOpen = false; return; }
            pauseOpen = !pauseOpen;
        }

        public void OpenShop()
        {
            shopOpen = true; missionOpen = false; pauseOpen = false;
            lockpickCount.value = 1; wrenchCount.value = 1;
            RefreshShopSummary();
        }

        void BuyTools()
        {
            HustleMatch.Instance?.BuyToolsRpc(Mathf.Max(0, lockpickCount.value), Mathf.Max(0, wrenchCount.value));
            shopOpen = false;
        }

        public void ShowConnectionError(string text)
        {
            status.text = text; pauseOpen = false; missionOpen = false; shopOpen = false;
        }

        static void Show(VisualElement element, bool visible)
        {
            if (element != null) element.EnableInClassList("hidden", !visible);
        }

        void Update()
        {
            if (root == null) return;
            var match = HustleMatch.Instance;
            var manager = NetworkManager.Singleton;
            var connected = manager != null && manager.IsConnectedClient;
            var phase = match != null && match.IsSpawned ? match.Phase.Value : RoundPhase.Waiting;
            Show(menu, !connected);
            Show(lobby, connected && phase == RoundPhase.Waiting);
            Show(hud, connected && phase == RoundPhase.Playing);
            Show(mission, connected && phase == RoundPhase.Playing && missionOpen);
            Show(pause, connected && phase == RoundPhase.Playing && pauseOpen);
            Show(shop, connected && phase == RoundPhase.Playing && shopOpen);
            Show(results, connected && phase == RoundPhase.Results);
            var modal = !connected || ModalOpen;
            Cursor.lockState = modal ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = modal;

            if (connected && match != null && match.IsSpawned)
            {
                var collecting = match.LocalInteracting && !match.LocalStealing;
                collection.value = collecting && match.LocalInteractionDuration > 0
                    ? Mathf.Clamp01((float)((match.Now - match.LocalInteractionStart) / match.LocalInteractionDuration)) * 100
                    : 0;
                Show(collection, collecting);
            }

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            var connection = HustleConnection.Instance;
            if (connection != null) status.text = connection.Status;
            Show(root.Q("resetConnection"), connection != null && connection.ConnectionLost);
            if (!connected || match == null || !match.IsSpawned) return;
            if (match.Registered && pendingCharacter >= 0)
            {
                match.SelectCharacterRpc(pendingCharacter);
                pendingCharacter = -1;
            }

            var needed = match.config.minReadyPlayers;
            var solo = connection != null && connection.SoloPractice;
            room.text = (connection != null ? connection.Status : "") + "\nPlayers: " + match.PlayerCount.Value + "/4  -  ready: " + match.ReadyCount.Value +
                " (need " + needed + " to start)\n" + match.LobbyRoster.Value + "\n" + match.Notice;
            if (readyButton != null)
            {
                readyButton.text = match.LocalState.ready ? "READY  -  click to cancel" : "CLICK WHEN READY";
                readyButton.SetEnabled(match.Registered);
            }
            root.Q<Button>("startButton").SetEnabled(manager.IsHost && match.Registered && !match.MatchFinished.Value && (solo || match.ReadyCount.Value >= needed));
            root.Q<Button>("nextRoundButton").SetEnabled(manager.IsHost && !match.MatchFinished.Value);

            var seconds = Mathf.CeilToInt((float)match.Remaining);
            timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            weather.text = $"ROUND {match.RoundNumber.Value} / {(match.Weather.Value == 1 ? "RAINY" : "SUNNY")}";
            objectives.text = MissionSummary(match);
            if (missionObjectives != null) missionObjectives.text = objectives.text + "\n\nRound cash: $" + match.LocalState.cash + "  ·  first to 3 round wins takes the match.";
            inventory.text = InventorySummary(match);
            notice.text = match.Notice;
            var player = HustlePlayer.Local;
            prompt.text = player != null && match.Now < player.StunnedUntil.Value
                ? "CAUGHT — released in " + Mathf.CeilToInt((float)(player.StunnedUntil.Value - match.Now)) + "s"
                : player != null ? player.Prompt : "";
            theft.value = player != null ? player.StealProgress * 100 : 0;
            Show(theft, player != null && player.StealProgress > 0);
            stamina.value = player != null ? player.Stamina.Value : 100;
            stamina.title = player != null && player.SprintLocked.Value ? "STAMINA / REST TO 30" : "STAMINA";
            guardAlert.text = NearestGuardStatus(player);
            RefreshShopSummary();
            if (phase == RoundPhase.Results && match.ResultsJson.Value.Length > 0) RenderResults(match);
        }

        string MissionSummary(HustleMatch match)
        {
            var state = match.LocalState;
            var required = new[] { match.RequiredHelmets.Value, match.RequiredRaincoats.Value, match.RequiredMirrors.Value };
            var kinds = new[] { ItemKind.Helmet, ItemKind.Raincoat, ItemKind.Mirror };
            var names = new[] { "Helmets", "Raincoats", "Mirrors" };
            return string.Join("\n", kinds.Select((kind, i) =>
            {
                var secured = state.deposited.Count(x => x.kind == (int)kind);
                return $"{(secured >= required[i] ? "✓" : "○")} {names[i]}   {secured}/{required[i]}";
            }));
        }

        string InventorySummary(HustleMatch match)
        {
            var state = match.LocalState;
            var capacity = Mathf.Max(1, state.capacity);
            var carriedValue = state.items.Sum(i => i.value);
            var securedValue = state.deposited.Sum(i => i.value);
            var bag = state.items.Length == 0 ? "Empty backpack" : string.Join("\n", state.items.Select(FormatItem));
            var queue = state.protectedAtDeposit ? $"\nDEPOSIT QUEUE  /  position {state.queuePosition}  /  protected" : "";
            return $"CASH  ${state.cash}     TOOLS  {state.lockpicks} Lockpick · {state.wrenches} Wrench\n" +
                $"BACKPACK  {state.items.Length + state.lockpicks + state.wrenches}/{capacity}     CARRIED  ${carriedValue}\n" +
                $"SECURED  ${securedValue}\n{bag}{queue}";
        }

        static string FormatItem(LootEntry item)
        {
            var tier = (LootTier)Mathf.Clamp(item.tier, 0, 3);
            return $"{(ItemKind)item.kind}  ·  {tier}  ·  ${item.value}";
        }

        string NearestGuardStatus(HustlePlayer player)
        {
            if (player == null) return "";
            var guard = FindObjectsByType<CampusGuard>().OrderBy(g => Vector3.Distance(player.transform.position, g.transform.position)).FirstOrDefault();
            if (guard == null) return "SECURITY  /  no guard in the area";
            return $"SECURITY  /  {guard.Mode.Value.ToString().ToUpperInvariant()}  ·  {Vector3.Distance(player.transform.position, guard.transform.position):0}m";
        }

        void RefreshShopSummary()
        {
            if (shopSummary == null) return;
            var match = HustleMatch.Instance;
            if (match == null || !match.Registered) { shopSummary.text = "Lockpick $14  ·  Wrench $12  ·  tools use backpack slots"; return; }
            var cost = Mathf.Max(0, lockpickCount.value) * match.config.lockpickPrice + Mathf.Max(0, wrenchCount.value) * match.config.wrenchPrice;
            shopSummary.text = $"Lockpick ${match.config.lockpickPrice}  ·  Wrench ${match.config.wrenchPrice}  ·  order ${cost}\nTools use backpack slots and do not carry over.";
        }

        void RenderResults(HustleMatch match)
        {
            var table = JsonUtility.FromJson<ResultTable>(match.ResultsJson.Value.ToString());
            resultText.text = string.Join("\n\n", table.rows.Select(r =>
                $"{(r.rank > 0 ? "#" + r.rank : "—")}  {r.name}  ·  ${r.value} secured  ·  {r.depositedCount} items\n" +
                $"Round wins {r.roundWins}  ·  reward +${r.cashReward}  ·  cash ${r.cashEnd}" +
                (r.fullList ? $"  ·  full list at {r.completionTime:0.0}s" : "")));
            if (resultsHeading != null) resultsHeading.text = table.wonByForfeit ? "EVERYONE ELSE LEFT" : "TIME'S UP";
            root.Q<Label>("matchWinner").text = table.matchFinished
                ? (table.wonByForfeit ? "WINNER BY FORFEIT  /  " : "MATCH WINNER  /  ") + (table.rows.FirstOrDefault(r => r.playerId == table.matchWinnerId)?.name ?? "Crew")
                : $"ROUND {table.round} COMPLETE  /  first player to 3 wins takes the match";
            Show(root.Q("nextRoundButton"), !table.matchFinished);
            var own = table.rows.FirstOrDefault(r => r.playerId == NetworkManager.Singleton.LocalClientId);
            if (own == null) return;
            rewardStatus.text = "Round earnings: +$" + own.cashReward + "  ·  ending cash $" + own.cashEnd;
        }

        public void NotifyActionEnded() { }
        void OnDisable()
        {
            if (Instance == this) Instance = null;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
    }
}
