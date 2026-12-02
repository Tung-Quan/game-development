using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace HelmetHustle
{
    // Greybox screens of GDD 1.6 (Figures 1.6-2 to 1.6-4) on one UIDocument. Only client-replicated state is read:
    // HustleMatch NetworkVariables, LocalState, Notice, HustlePlayer.Local, guard modes and config. Never Model (host only).
    [RequireComponent(typeof(UIDocument))]
    public sealed class HustleUI : MonoBehaviour
    {
        // Every element HustleUI looks up by name, with the type it expects. UITests checks Hustle.uxml against Types.
        public static class Names
        {
            public const string Hud = "hud", Menu = "menuPanel", Lobby = "lobbyPanel", Character = "characterPanel", Mission = "missionPanel",
                Shop = "shopPanel", Settings = "settingsPanel", Results = "resultsPanel", Victory = "victoryPanel", Briefing = "briefingPanel",
                Story = "storyPanel", Tip = "tipPanel";

            public const string StoryImage = "storyImage", StoryTitleCard = "storyTitleCard", StoryCaption = "storyCaption", StorySpeaker = "storySpeaker",
                StoryLine = "storyLine", StoryGloss = "storyGloss", StoryProgress = "storyProgress", StorySkip = "storySkipButton",
                StoryNext = "storyNextButton", TipText = "tipText";

            public const string PlayerName = "playerName", HostPvp = "onlineHostButton", JoinPvp = "joinPvpButton", JoinRow = "joinRow",
                RoomCode = "roomCode", JoinCode = "onlineJoinButton", Solo = "soloButton", OpenSettings = "settingsButton", Quit = "quitButton",
                LanHost = "localHostButton", LanAddress = "address", LanJoin = "localJoinButton", MenuStatus = "menuStatus",
                ResetConnection = "resetConnection", Version = "versionLabel";

            public const string LobbyRoomCode = "lobbyRoomCode", LobbyRoomHint = "lobbyRoomHint", LobbyPlayerCount = "lobbyPlayerCount",
                LobbyPlayers = "lobbyPlayers", LobbyRole = "lobbyRole", ChooseCharacter = "chooseCharacterButton", Ready = "readyButton",
                StartMatch = "startButton", LobbyCaption = "lobbyCaption", RoomStatus = "roomStatus";

            public const string RunnerCard = "characterRunner", TechnicianCard = "characterTechnician", CarrierCard = "characterCarrier",
                RunnerStats = "runnerStats", TechnicianStats = "technicianStats", CarrierStats = "carrierStats",
                RunnerFlavour = "runnerFlavour", TechnicianFlavour = "technicianFlavour", CarrierFlavour = "carrierFlavour",
                ConfirmCharacter = "confirmCharacterButton", BackCharacter = "backCharacterButton";

            public const string Timer = "timer", RoundInfo = "roundInfo", ItemListRows = "itemListRows", CompletionTime = "completionTime",
                CashValue = "cashValue", ToolsValue = "toolsValue", EventBanner = "eventBanner", EventText = "eventText",
                GuardEye = "guardEye", GuardEyeText = "guardEyeText", ChaseVignette = "chaseVignette",
                DepositPanel = "depositPanel", DepositQueue = "depositQueue", DepositProtected = "depositProtected", DepositWarning = "depositWarning",
                Prompt = "prompt", TheftProgress = "theftProgress", CollectionProgress = "collectionProgress",
                StaminaText = "staminaText", Stamina = "stamina", BackpackSlots = "backpackSlots", CarriedValue = "carriedValue", SecuredValue = "securedValue";

            public const string BriefingTitle = "briefingTitle", BriefingLine = "briefingLine", BriefingItems = "briefingItems",
                BriefingCash = "briefingCash", BriefingWeather = "briefingWeather", BriefingCountdown = "briefingCountdown";

            public const string MissionItemRows = "missionItemRows", MissionCompletion = "missionCompletion", MissionBackpack = "missionBackpack",
                MissionValues = "missionValues", CloseMission = "closeMission", ShopSummary = "shopSummary", LockpickCount = "lockpickCount",
                WrenchCount = "wrenchCount", BuyTools = "buyToolsButton", CloseShop = "closeShop";

            public const string SettingsEyebrow = "settingsEyebrow", MasterVolume = "masterVolume", MusicVolume = "musicVolume", SfxVolume = "sfxVolume",
                MouseSensitivity = "mouseSensitivity", Resume = "resumeButton", SettingsLeave = "settingsLeaveButton";

            public const string ResultsHeading = "resultsHeading", ResultsRows = "resultsRows", MatchScore = "matchScore", ResultsDaiCa = "resultsDaiCa",
                RewardStatus = "rewardStatus", NextRound = "nextRoundButton", VictoryHeading = "victoryHeading", VictoryTitle = "victoryTitle",
                VictoryWinner = "victoryWinner", VictorySubtitle = "victorySubtitle", Podium = "podium", VictoryDaiCa = "victoryDaiCa";

            public static readonly IReadOnlyDictionary<string, Type> Types = Map(
                (typeof(VisualElement), new[] { Hud, Menu, Lobby, Character, Mission, Shop, Settings, Results, Victory, Briefing, JoinRow, LobbyPlayers,
                    RunnerCard, TechnicianCard, CarrierCard, ItemListRows, EventBanner, GuardEye, ChaseVignette, DepositPanel, BackpackSlots,
                    MissionItemRows, ResultsRows, Podium, Story, Tip, StoryImage, StoryTitleCard }),
                (typeof(Button), new[] { HostPvp, JoinPvp, JoinCode, Solo, OpenSettings, Quit, LanHost, LanJoin, ResetConnection, ChooseCharacter, Ready,
                    StartMatch, ConfirmCharacter, BackCharacter, CloseMission, BuyTools, CloseShop, Resume, SettingsLeave, NextRound, StorySkip, StoryNext }),
                (typeof(Label), new[] { MenuStatus, Version, LobbyRoomCode, LobbyRoomHint, LobbyPlayerCount, LobbyRole, LobbyCaption, RoomStatus,
                    RunnerStats, TechnicianStats, CarrierStats, RunnerFlavour, TechnicianFlavour, CarrierFlavour, Timer, RoundInfo, CompletionTime,
                    CashValue, ToolsValue, EventText, GuardEyeText, DepositQueue, DepositProtected, DepositWarning, Prompt, StaminaText, CarriedValue,
                    SecuredValue, BriefingTitle, BriefingLine, BriefingItems, BriefingCash, BriefingWeather, BriefingCountdown, MissionCompletion,
                    MissionBackpack, MissionValues, ShopSummary, SettingsEyebrow, ResultsHeading, MatchScore, ResultsDaiCa, RewardStatus,
                    VictoryHeading, VictoryTitle, VictoryWinner, VictorySubtitle, VictoryDaiCa,
                    StoryCaption, StorySpeaker, StoryLine, StoryGloss, StoryProgress, TipText }),
                (typeof(TextField), new[] { PlayerName, RoomCode, LanAddress }),
                (typeof(IntegerField), new[] { LockpickCount, WrenchCount }),
                (typeof(ProgressBar), new[] { TheftProgress, CollectionProgress, Stamina }),
                (typeof(Slider), new[] { MasterVolume, MusicVolume, SfxVolume, MouseSensitivity }));

            static IReadOnlyDictionary<string, Type> Map(params (Type type, string[] names)[] groups)
            {
                var map = new Dictionary<string, Type>();
                foreach (var group in groups)
                    foreach (var name in group.names) map.Add(name, group.type);
                return map;
            }
        }

        public enum GuardAlert { None, Investigate, Chase }

        public readonly struct RosterEntry
        {
            public readonly string Name;
            public readonly bool Ready;
            public RosterEntry(string name, bool ready) { Name = name; Ready = ready; }
        }

        static class Classes
        {
            public const string Hidden = "hidden", LeaveButton = "leave-button", Selected = "selected", IsReady = "is-ready",
                Complete = "complete", TimerLow = "timer--low", StaminaLocked = "stamina-bar--locked", Chase = "guard-eye--chase",
                AlertEyebrow = "eyebrow--alert", OwnRow = "results-row--own";
        }

        enum RoomKind { None, Solo, OnlineHost, OnlineJoin, LanHost, LanJoin }

        public static HustleUI Instance { get; private set; }

        public const int MaxPlayers = 4;
        public const float GuardAlertRange = 20f;
        public const string DaiCaRoundWin = "Được lắm! Có năng khiếu đấy.";
        public const string DaiCaRoundLoss = "Đi cả buổi mà mang về đúng một cái gương chiếu hậu? Một cái?! …Thôi được rồi, cầm thêm tiền đi. Lần sau đừng làm anh mất mặt nữa.";
        public const string DaiCaMatchWin = "Giỏi lắm! Thắng ba ván liền, đúng là đệ tử ruột của anh!";
        public const string DaiCaMatchLoss = "Cả trận mà không nên hồn gì hết! Về nhà suy nghĩ lại cho anh!";
        public const string DaiCaFirstBriefing = "Nghe đây mấy đứa! Dạo này làm ăn ế ẩm, tiền nhà chưa đóng, mà khách lại đặt mũ bảo hiểm. Danh sách đây, tiền đây. Đừng có đem đi uống cà phê sữa đá hết đó!";
        public const string DaiCaLaterBriefing = "Hai trăm giây thôi đó. Vào lấy hàng, mang về điểm giao; đồ còn trong balo là không tính! Đứa nào giao đủ danh sách mà nhiều tiền nhất thì được thưởng. Mấy đứa còn lại… về đây anh nói chuyện.";

        const float RefreshSeconds = .1f, BriefingSeconds = 5f, BriefingFadeSeconds = .8f, GuardScanSeconds = 2f, ChaseMusicHoldSeconds = 4f;
        const string RosterSeparator = "  -  ";
        static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
        static readonly ItemKind[] Kinds = { ItemKind.Helmet, ItemKind.Raincoat, ItemKind.Mirror };
        static readonly string[] TierSlots = { "slot--common", "slot--uncommon", "slot--rare", "slot--epic" };

        VisualElement root, boundRoot;
        VisualElement hud, menu, lobby, character, mission, shop, settings, results, victory, briefing;
        VisualElement joinRow, lobbyPlayers, itemListRows, missionItemRows, backpackSlots, resultsRows, podium;
        VisualElement eventBanner, guardEye, chaseVignette, depositPanel;
        VisualElement story, storyImage, storyTitleCard, tipPanel;
        Label storyCaption, storySpeaker, storyLine, storyGloss, storyProgress, tipText;
        Button storyNext;
        VisualElement[] characterCards;
        Label[] characterStats, characterFlavours;
        Label menuStatus, lobbyRoomCode, lobbyRoomHint, lobbyPlayerCount, lobbyRole, lobbyCaption, roomStatus;
        Label timer, roundInfo, completionTime, cashValue, toolsValue, eventText, guardEyeText, depositQueue, depositProtected, depositWarning;
        Label prompt, staminaText, carriedValue, securedValue;
        Label briefingTitle, briefingLine, briefingItems, briefingCash, briefingWeather, briefingCountdown;
        Label missionCompletion, missionBackpack, missionValues, shopSummary, settingsEyebrow;
        Label resultsHeading, matchScore, resultsDaiCa, rewardStatus, victoryHeading, victoryTitle, victoryWinner, victorySubtitle, victoryDaiCa;
        TextField nameInput, addressInput, codeInput;
        IntegerField lockpickCount, wrenchCount;
        ProgressBar theft, collection, stamina;
        Slider masterVolume, musicVolume, sfxVolume, mouseSensitivity;
        Button resetConnection, readyButton, startButton, nextRoundButton, resumeButton, settingsLeave;
        Button[] connectButtons;

        bool missionOpen, settingsOpen, shopOpen, characterOpen;
        int pendingCharacter = -1, selectedCharacter;
        RoomKind roomKind;
        string joinedCode = "", joinedAddress = "", localAddress = "";
        float nextRefresh, nextGuardScan, briefingStart, eventUntil, chaseMusicUntil;
        int briefedRound;
        string countdownText, lastNotice, depositWarningText = "", music;
        string itemRowsKey, missionRowsKey, slotsKey, rosterOwner, stingKey;
        FixedString512Bytes roster;
        bool rosterBuilt;
        FixedString4096Bytes resultsJson;
        ResultTable resultsTable;
        bool resultsBuilt;
        CampusGuard[] guards = Array.Empty<CampusGuard>();
        // Đại Ca's intro: the frame on screen, or -1. Played once per match (reset when the connection ends).
        int storyFrame = -1;
        bool introPlayed;
        // First-time prompts already shown in this match, and the one on screen.
        readonly HashSet<FirstTimePrompts.Tip> shownTips = new HashSet<FirstTimePrompts.Tip>();
        float tipUntil;

        public bool ModalOpen => missionOpen || settingsOpen || shopOpen || StoryOpen || HustleMatch.Instance == null || HustleMatch.Instance.Phase.Value != RoundPhase.Playing;

        public bool StoryOpen => storyFrame >= 0;

        // Solo Practice starts its round on its own; HustleConnection waits for this until the intro has been seen.
        // Without a UI root the intro can never play, so it must not hold the round.
        public bool HoldsAutoStart => root != null && (StoryOpen || !introPlayed);

        void OnEnable()
        {
            Instance = this;
            root = GetComponent<UIDocument>().rootVisualElement;
            // UIDocument keeps its tree while only this component is toggled, so bind each tree once.
            if (root == null || root == boundRoot) return;
            boundRoot = root;
            Bind();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        void Bind()
        {
            // A rebuilt tree has empty row containers, so force every cached view to rebuild.
            rosterBuilt = false; resultsBuilt = false;
            itemRowsKey = missionRowsKey = slotsKey = countdownText = null;
            hud = Find<VisualElement>(Names.Hud); menu = Find<VisualElement>(Names.Menu); lobby = Find<VisualElement>(Names.Lobby);
            character = Find<VisualElement>(Names.Character); mission = Find<VisualElement>(Names.Mission); shop = Find<VisualElement>(Names.Shop);
            settings = Find<VisualElement>(Names.Settings); results = Find<VisualElement>(Names.Results); victory = Find<VisualElement>(Names.Victory);
            briefing = Find<VisualElement>(Names.Briefing);
            story = Find<VisualElement>(Names.Story); storyImage = Find<VisualElement>(Names.StoryImage); storyTitleCard = Find<VisualElement>(Names.StoryTitleCard);
            storyCaption = Find<Label>(Names.StoryCaption); storySpeaker = Find<Label>(Names.StorySpeaker); storyLine = Find<Label>(Names.StoryLine);
            storyGloss = Find<Label>(Names.StoryGloss); storyProgress = Find<Label>(Names.StoryProgress); storyNext = Find<Button>(Names.StoryNext);
            tipPanel = Find<VisualElement>(Names.Tip); tipText = Find<Label>(Names.TipText);

            nameInput = Find<TextField>(Names.PlayerName); codeInput = Find<TextField>(Names.RoomCode); addressInput = Find<TextField>(Names.LanAddress);
            joinRow = Find<VisualElement>(Names.JoinRow); menuStatus = Find<Label>(Names.MenuStatus); resetConnection = Find<Button>(Names.ResetConnection);
            connectButtons = new[] { Names.HostPvp, Names.JoinPvp, Names.JoinCode, Names.Solo, Names.LanHost, Names.LanJoin }.Select(Find<Button>).ToArray();

            lobbyRoomCode = Find<Label>(Names.LobbyRoomCode); lobbyRoomHint = Find<Label>(Names.LobbyRoomHint);
            lobbyPlayerCount = Find<Label>(Names.LobbyPlayerCount); lobbyPlayers = Find<VisualElement>(Names.LobbyPlayers);
            lobbyRole = Find<Label>(Names.LobbyRole); lobbyCaption = Find<Label>(Names.LobbyCaption); roomStatus = Find<Label>(Names.RoomStatus);
            readyButton = Find<Button>(Names.Ready); startButton = Find<Button>(Names.StartMatch);

            characterCards = new[] { Names.RunnerCard, Names.TechnicianCard, Names.CarrierCard }.Select(Find<VisualElement>).ToArray();
            characterStats = new[] { Names.RunnerStats, Names.TechnicianStats, Names.CarrierStats }.Select(Find<Label>).ToArray();
            characterFlavours = new[] { Names.RunnerFlavour, Names.TechnicianFlavour, Names.CarrierFlavour }.Select(Find<Label>).ToArray();

            timer = Find<Label>(Names.Timer); roundInfo = Find<Label>(Names.RoundInfo); itemListRows = Find<VisualElement>(Names.ItemListRows);
            completionTime = Find<Label>(Names.CompletionTime); cashValue = Find<Label>(Names.CashValue); toolsValue = Find<Label>(Names.ToolsValue);
            eventBanner = Find<VisualElement>(Names.EventBanner); eventText = Find<Label>(Names.EventText);
            guardEye = Find<VisualElement>(Names.GuardEye); guardEyeText = Find<Label>(Names.GuardEyeText); chaseVignette = Find<VisualElement>(Names.ChaseVignette);
            depositPanel = Find<VisualElement>(Names.DepositPanel); depositQueue = Find<Label>(Names.DepositQueue);
            depositProtected = Find<Label>(Names.DepositProtected); depositWarning = Find<Label>(Names.DepositWarning);
            prompt = Find<Label>(Names.Prompt); theft = Find<ProgressBar>(Names.TheftProgress); collection = Find<ProgressBar>(Names.CollectionProgress);
            staminaText = Find<Label>(Names.StaminaText); stamina = Find<ProgressBar>(Names.Stamina); backpackSlots = Find<VisualElement>(Names.BackpackSlots);
            carriedValue = Find<Label>(Names.CarriedValue); securedValue = Find<Label>(Names.SecuredValue);

            briefingTitle = Find<Label>(Names.BriefingTitle); briefingLine = Find<Label>(Names.BriefingLine); briefingItems = Find<Label>(Names.BriefingItems);
            briefingCash = Find<Label>(Names.BriefingCash); briefingWeather = Find<Label>(Names.BriefingWeather); briefingCountdown = Find<Label>(Names.BriefingCountdown);

            missionItemRows = Find<VisualElement>(Names.MissionItemRows); missionCompletion = Find<Label>(Names.MissionCompletion);
            missionBackpack = Find<Label>(Names.MissionBackpack); missionValues = Find<Label>(Names.MissionValues);
            shopSummary = Find<Label>(Names.ShopSummary); lockpickCount = Find<IntegerField>(Names.LockpickCount); wrenchCount = Find<IntegerField>(Names.WrenchCount);

            settingsEyebrow = Find<Label>(Names.SettingsEyebrow); resumeButton = Find<Button>(Names.Resume); settingsLeave = Find<Button>(Names.SettingsLeave);
            masterVolume = Find<Slider>(Names.MasterVolume); musicVolume = Find<Slider>(Names.MusicVolume); sfxVolume = Find<Slider>(Names.SfxVolume);
            mouseSensitivity = Find<Slider>(Names.MouseSensitivity);

            resultsHeading = Find<Label>(Names.ResultsHeading); resultsRows = Find<VisualElement>(Names.ResultsRows); matchScore = Find<Label>(Names.MatchScore);
            resultsDaiCa = Find<Label>(Names.ResultsDaiCa); rewardStatus = Find<Label>(Names.RewardStatus); nextRoundButton = Find<Button>(Names.NextRound);
            victoryHeading = Find<Label>(Names.VictoryHeading); victoryTitle = Find<Label>(Names.VictoryTitle); victoryWinner = Find<Label>(Names.VictoryWinner);
            victorySubtitle = Find<Label>(Names.VictorySubtitle); podium = Find<VisualElement>(Names.Podium); victoryDaiCa = Find<Label>(Names.VictoryDaiCa);

            OnClick(Names.HostPvp, () => Connect(RoomKind.OnlineHost, connection => connection.CreateOnline()));
            OnClick(Names.JoinPvp, () => Show(joinRow, joinRow != null && joinRow.ClassListContains(Classes.Hidden)));
            OnClick(Names.JoinCode, () => Connect(RoomKind.OnlineJoin, connection =>
            {
                joinedCode = (codeInput != null ? codeInput.value : "").Trim().ToUpperInvariant();
                connection.JoinOnline(joinedCode);
            }));
            OnClick(Names.Solo, () => Connect(RoomKind.Solo, connection => connection.StartLocal(true)));
            OnClick(Names.LanHost, () => Connect(RoomKind.LanHost, connection => { localAddress = LocalAddress(); connection.StartLocal(false); }));
            OnClick(Names.LanJoin, () => Connect(RoomKind.LanJoin, connection =>
            {
                joinedAddress = (addressInput != null ? addressInput.value : "").Trim();
                connection.JoinLocal(joinedAddress);
            }));
            OnClick(Names.OpenSettings, () => SetSettingsOpen(true));
            OnClick(Names.Quit, Quit);
            OnClick(Names.ChooseCharacter, OpenCharacterSelect);
            OnClick(Names.Ready, ToggleReady);
            OnClick(Names.StartMatch, StartRound);
            OnClick(Names.NextRound, StartRound);
            OnClick(Names.ConfirmCharacter, ConfirmCharacter);
            OnClick(Names.BackCharacter, () => characterOpen = false);
            OnClick(Names.CloseMission, ToggleMissionList);
            OnClick(Names.BuyTools, BuyTools);
            OnClick(Names.CloseShop, () => shopOpen = false);
            OnClick(Names.Resume, () => SetSettingsOpen(false));
            OnClick(Names.StoryNext, AdvanceStory);
            OnClick(Names.StorySkip, EndStory);
            // Space and Enter advance the story from Update; a focused button would also take them and skip a frame.
            foreach (var name in new[] { Names.StoryNext, Names.StorySkip }) { var button = Find<Button>(name); if (button != null) button.focusable = false; }
            for (var i = 0; i < characterCards.Length; i++)
            {
                var index = i;
                characterCards[i]?.RegisterCallback<ClickEvent>(_ =>
                {
                    selectedCharacter = index;
                    AudioManager.Play(SoundIds.UiClick);
                    RefreshCharacterCards(HustleMatch.Instance != null ? HustleMatch.Instance.config : null);
                });
            }
            foreach (var button in root.Query<Button>(className: Classes.LeaveButton).ToList()) button.clicked += Leave;
            foreach (var button in root.Query<Button>().ToList()) button.clicked += () => AudioManager.Play(SoundIds.UiClick);
            // The HUD and the briefing never take the pointer, so they cannot block clicks or the world.
            if (hud != null) foreach (var element in hud.Query<VisualElement>().ToList()) element.pickingMode = PickingMode.Ignore;

            BindVolume(masterVolume, AudioManager.Channel.Master);
            BindVolume(musicVolume, AudioManager.Channel.Music);
            BindVolume(sfxVolume, AudioManager.Channel.Sfx);
            if (mouseSensitivity != null)
            {
                mouseSensitivity.lowValue = HustleSettings.MinLookSensitivity; mouseSensitivity.highValue = HustleSettings.MaxLookSensitivity;
                mouseSensitivity.RegisterValueChangedCallback(change =>
                {
                    HustleSettings.LookSensitivity = change.newValue;
                    mouseSensitivity.label = SensitivityCaption(HustleSettings.LookSensitivity);
                });
            }

            if (nameInput != null && HustleConnection.Instance != null) nameInput.value = HustleConnection.Instance.PlayerName;
            if (addressInput != null) addressInput.value = "127.0.0.1";
            if (codeInput != null) codeInput.textEdition.placeholder = "Room code";
            if (lockpickCount != null) lockpickCount.value = 1;
            if (wrenchCount != null) wrenchCount.value = 1;
            SetText(Find<Label>(Names.Version), "v" + Application.version);
        }

        T Find<T>(string name) where T : VisualElement => root.Q<T>(name);

        void OnClick(string name, Action action)
        {
            var button = Find<Button>(name);
            if (button != null) button.clicked += action;
        }

        void Connect(RoomKind kind, Action<HustleConnection> start)
        {
            var connection = HustleConnection.Instance;
            if (connection == null || connection.Busy || IsListening) return;
            connection.SelectProfile(nameInput != null ? nameInput.value : connection.PlayerName);
            roomKind = kind;
            start(connection);
        }

        // A join in progress already listens before it is connected; starting another session then does nothing.
        static bool IsListening => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        static void Leave()
        {
            if (HustleConnection.Instance != null) HustleConnection.Instance.Leave();
        }

        static void StartRound()
        {
            if (HustleConnection.Instance != null) HustleConnection.Instance.StartRound();
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            Application.Quit();
        }

        static void ToggleReady()
        {
            var match = HustleMatch.Instance;
            if (match != null && match.Registered) match.SetReadyRpc(!match.LocalState.ready);
        }

        void SelectCharacter(PlayerCharacter character)
        {
            var match = HustleMatch.Instance;
            if (match == null) return;
            if (!match.Registered) { pendingCharacter = (int)character; return; }
            pendingCharacter = -1;
            match.SelectCharacterRpc((int)character);
        }

        void OpenCharacterSelect()
        {
            var match = HustleMatch.Instance;
            if (match == null || !match.IsSpawned || match.Phase.Value != RoundPhase.Waiting) return;
            selectedCharacter = CurrentCharacter(match);
            characterOpen = true;
            RefreshCharacterCards(match.config);
        }

        void ConfirmCharacter()
        {
            SelectCharacter((PlayerCharacter)selectedCharacter);
            characterOpen = false;
        }

        int CurrentCharacter(HustleMatch match)
        {
            if (pendingCharacter >= 0) return pendingCharacter;
            if (match.Registered) return Mathf.Clamp(match.LocalState.character, 0, 2);
            return HustlePlayer.Local != null ? Mathf.Clamp(HustlePlayer.Local.Character.Value, 0, 2) : 0;
        }

        public void ToggleMissionList()
        {
            var match = HustleMatch.Instance;
            var playing = match != null && match.IsSpawned && match.Phase.Value == RoundPhase.Playing;
            if (!playing) return;
            missionOpen = !missionOpen; settingsOpen = false; shopOpen = false;
        }

        // Esc: closes a popup first, then leaves Character Selection, otherwise opens or closes Settings.
        public void TogglePause()
        {
            if (StoryOpen && !settingsOpen) { EndStory(); return; }
            if (shopOpen || missionOpen) { shopOpen = false; missionOpen = false; return; }
            if (characterOpen && !settingsOpen) { characterOpen = false; return; }
            SetSettingsOpen(!settingsOpen);
        }

        public void OpenShop()
        {
            shopOpen = true; missionOpen = false; settingsOpen = false;
            if (lockpickCount != null) lockpickCount.value = 1;
            if (wrenchCount != null) wrenchCount.value = 1;
            var match = HustleMatch.Instance;
            if (match == null) return;
            if (lockpickCount != null) lockpickCount.label = $"Lockpicks  ·  {match.config.lockpickPrice} Cash each";
            if (wrenchCount != null) wrenchCount.label = $"Wrenches  ·  {match.config.wrenchPrice} Cash each";
            RefreshShopSummary(match);
        }

        void BuyTools()
        {
            if (HustleMatch.Instance != null)
                HustleMatch.Instance.BuyToolsRpc(Mathf.Max(0, lockpickCount != null ? lockpickCount.value : 0), Mathf.Max(0, wrenchCount != null ? wrenchCount.value : 0));
            shopOpen = false;
        }

        public void ShowConnectionError(string text)
        {
            SetText(menuStatus, text);
            settingsOpen = false; missionOpen = false; shopOpen = false; characterOpen = false;
        }

        // Event banner (HUD 9). Notices from the host use it too; other systems can push broadcast events here.
        public void ShowEvent(string text, float seconds = 4f)
        {
            SetText(eventText, text);
            eventUntil = Time.unscaledTime + seconds;
        }

        // Reserved line in the Deposit panel (HUD 8) for the replacement warning; empty hides it.
        public void SetDepositWarning(string text) => depositWarningText = text ?? "";

        public void NotifyActionEnded() { }

        void SetSettingsOpen(bool open)
        {
            settingsOpen = open;
            // Slider drags only stage the values; write them to disk once, when the panel closes.
            if (!open) { PlayerPrefs.Save(); return; }
            SyncVolume(masterVolume, AudioManager.Channel.Master);
            SyncVolume(musicVolume, AudioManager.Channel.Music);
            SyncVolume(sfxVolume, AudioManager.Channel.Sfx);
            if (mouseSensitivity != null)
            {
                mouseSensitivity.SetValueWithoutNotify(HustleSettings.LookSensitivity);
                mouseSensitivity.label = SensitivityCaption(HustleSettings.LookSensitivity);
            }
            RefreshSettings();
        }

        void BindVolume(Slider slider, AudioManager.Channel channel)
        {
            if (slider == null) return;
            slider.lowValue = 0; slider.highValue = 1;
            slider.RegisterValueChangedCallback(change =>
            {
                AudioManager.SetVolume(channel, change.newValue);
                slider.label = VolumeCaption(channel, change.newValue);
            });
        }

        static void SyncVolume(Slider slider, AudioManager.Channel channel)
        {
            if (slider == null) return;
            var volume = AudioManager.GetVolume(channel);
            slider.SetValueWithoutNotify(volume);
            slider.label = VolumeCaption(channel, volume);
        }

        void Update()
        {
            if (root == null) return;
            var match = HustleMatch.Instance;
            var manager = NetworkManager.Singleton;
            var connected = manager != null && manager.IsConnectedClient;
            var spawned = connected && match != null && match.IsSpawned;
            var phase = spawned ? match.Phase.Value : RoundPhase.Waiting;
            // HustlePlayer forwards Esc while a local player exists; without one (menu, joining) Esc is read here.
            var keyboard = Keyboard.current;
            if (HustlePlayer.Local == null && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) TogglePause();
            if (phase != RoundPhase.Playing) { missionOpen = false; shopOpen = false; }
            if (!connected || phase != RoundPhase.Waiting) characterOpen = false;
            UpdateStory(connected, spawned, phase, match, keyboard);
            // Every frame, so the Results panel never shows the previous round's table when the phase flips.
            if (spawned) TrackResults(match);
            var finished = phase == RoundPhase.Results && (resultsTable != null ? resultsTable.matchFinished : match.MatchFinished.Value);

            Show(menu, !connected);
            Show(story, StoryOpen);
            Show(lobby, connected && phase == RoundPhase.Waiting && !characterOpen && !StoryOpen);
            Show(character, connected && phase == RoundPhase.Waiting && characterOpen && !StoryOpen);
            Show(hud, connected && phase == RoundPhase.Playing);
            Show(mission, connected && phase == RoundPhase.Playing && missionOpen);
            Show(shop, connected && phase == RoundPhase.Playing && shopOpen);
            Show(results, connected && phase == RoundPhase.Results && !finished);
            Show(victory, connected && phase == RoundPhase.Results && finished);
            Show(settings, settingsOpen);
            var modal = !connected || ModalOpen;
            Cursor.lockState = modal ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = modal;
            if (phase == RoundPhase.Playing) UpdateRoundFrame(match);
            else Show(briefing, false);
            if (phase == RoundPhase.Results && !resultsBuilt) RefreshResults(match, manager, finished);

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            var connection = HustleConnection.Instance;
            RefreshMenu(connection, connected);
            var chase = false;
            if (spawned && HustlePlayer.Local != null)
            {
                if (ReadGuardAlert(HustlePlayer.Local) == GuardAlert.Chase) chaseMusicUntil = Time.unscaledTime + ChaseMusicHoldSeconds;
                chase = phase == RoundPhase.Playing && Time.unscaledTime < chaseMusicUntil;
            }
            UpdateMusic(connected, phase, spawned ? match.Weather.Value : 0, finished, chase);
            if (settingsOpen) RefreshSettings();
            if (!spawned) return;
            TrackNotice(match, phase == RoundPhase.Playing);
            if (match.Registered && pendingCharacter >= 0)
            {
                match.SelectCharacterRpc(pendingCharacter);
                pendingCharacter = -1;
            }
            switch (phase)
            {
                case RoundPhase.Waiting: RefreshLobby(match, connection, manager); break;
                case RoundPhase.Playing: RefreshHud(match); break;
                case RoundPhase.Results: RefreshResults(match, manager, finished); break;
            }
            if (shopOpen) RefreshShopSummary(match);
        }

        // Every frame during a round: the local action bars and the briefing fade.
        void UpdateRoundFrame(HustleMatch match)
        {
            var progress = match.LocalInteracting && match.LocalInteractionDuration > 0
                ? Mathf.Clamp01((float)((match.Now - match.LocalInteractionStart) / match.LocalInteractionDuration)) * 100
                : 0;
            var collecting = match.LocalInteracting && !match.LocalStealing;
            if (collection != null) collection.value = collecting ? progress : 0;
            if (theft != null) theft.value = match.LocalStealing ? progress : 0;
            Show(collection, collecting);
            Show(theft, match.LocalStealing);

            if (match.RoundNumber.Value != briefedRound)
            {
                briefedRound = match.RoundNumber.Value;
                briefingStart = Time.unscaledTime;
                countdownText = null;
                RefreshBriefing(match);
            }
            var elapsed = Time.unscaledTime - briefingStart;
            var showBriefing = briefedRound > 0 && elapsed < BriefingSeconds;
            Show(briefing, showBriefing);
            if (!showBriefing || briefing == null) return;
            briefing.style.opacity = Mathf.Clamp01((BriefingSeconds - elapsed) / BriefingFadeSeconds);
            // The round clock is already running (no server briefing phase yet), so the briefing says go at once
            // instead of counting down and making players wait.
            if (countdownText == null)
            {
                countdownText = "GO!";
                SetText(briefingCountdown, countdownText);
                AudioManager.Play(SoundIds.CountdownBeep);
            }
            if (briefingCountdown != null) briefingCountdown.style.opacity = Mathf.Clamp01(1 - elapsed / BriefingSeconds);
        }

        // Starts Đại Ca's intro when a player first reaches the lobby of a new match, and closes it if the round starts.
        void UpdateStory(bool connected, bool spawned, RoundPhase phase, HustleMatch match, Keyboard keyboard)
        {
            if (!connected)
            {
                // A new connection is a new match: replay the intro and the first-time prompts.
                storyFrame = -1; introPlayed = false; shownTips.Clear(); tipUntil = 0;
                return;
            }
            if (!spawned) return;
            if (!introPlayed && storyFrame < 0)
            {
                // Only before round 1; a player who somehow arrives later skips it.
                if (phase == RoundPhase.Waiting && match.RoundNumber.Value == 0) ShowStoryFrame(0);
                else introPlayed = true;
            }
            if (!StoryOpen) return;
            if (phase != RoundPhase.Waiting) { EndStory(); return; }
            if (keyboard != null && !settingsOpen && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) AdvanceStory();
        }

        void ShowStoryFrame(int index)
        {
            var frames = StoryScenes.Intro;
            if (index < 0 || index >= frames.Length) { EndStory(); return; }
            storyFrame = index;
            var frame = frames[index];
            var roundSeconds = HustleMatch.Instance != null && HustleMatch.Instance.config != null ? HustleMatch.Instance.config.roundSeconds : 200f;
            var solo = HustleConnection.Instance != null && HustleConnection.Instance.Solo;
            SetText(storyCaption, StoryScenes.WithRoundSeconds(frame.CaptionFor(solo), roundSeconds));
            SetText(storySpeaker, frame.Speaker.ToUpperInvariant());
            SetText(storyLine, "“" + StoryScenes.WithRoundSeconds(frame.Line, roundSeconds) + "”");
            SetText(storyGloss, StoryScenes.WithRoundSeconds(frame.Gloss, roundSeconds));
            SetText(storyProgress, StoryScenes.ProgressText(index, frames.Length));
            if (storyNext != null) storyNext.text = StoryScenes.NextButtonText(index, frames.Length, solo);
            Show(storyImage, !frame.IsTitleCard);
            Show(storyTitleCard, frame.IsTitleCard);
            if (storyImage != null && !frame.IsTitleCard)
            {
                var texture = Resources.Load<Texture2D>(StoryScenes.ImageFolder + frame.Image);
                storyImage.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
            }
        }

        void AdvanceStory()
        {
            if (!StoryOpen) return;
            AudioManager.Play(SoundIds.UiClick);
            ShowStoryFrame(storyFrame + 1);
        }

        void EndStory()
        {
            storyFrame = -1; introPlayed = true;
        }

        // One first-time prompt at a time (GDD 1.4 G), checked with the HUD refresh.
        void UpdateTip(HustleMatch match, HustlePlayer player, GuardAlert alert, int[] required, PrivateState state)
        {
            var now = Time.unscaledTime;
            var briefingDone = briefedRound == match.RoundNumber.Value && now - briefingStart >= BriefingSeconds;
            // A tip still running when the last round ended must not cover the new round's briefing.
            if (!briefingDone) tipUntil = 0;
            if (now >= tipUntil)
            {
                var situation = new FirstTimePrompts.Situation
                {
                    Round = match.RoundNumber.Value,
                    BriefingDone = briefingDone,
                    LookingAt = player != null ? player.LookingAt : FirstTimePrompts.Target.None,
                    CarriedItems = state.items.Length,
                    QueuePosition = state.queuePosition,
                    Alert = alert,
                    AnySlotFull = AnySlotFull(required, state.deposited),
                    HasRivals = match.PlayerCount.Value > 1,
                };
                var tip = FirstTimePrompts.Next(situation, shownTips);
                if (tip.HasValue)
                {
                    shownTips.Add(tip.Value);
                    SetText(tipText, FirstTimePrompts.Text(tip.Value, match.config));
                    tipUntil = now + FirstTimePrompts.ShowSeconds;
                }
            }
            Show(tipPanel, now < tipUntil);
        }

        public static bool AnySlotFull(int[] required, LootEntry[] deposited)
        {
            for (var i = 0; i < Kinds.Length && i < required.Length; i++)
                if (required[i] > 0 && DepositedValues(deposited, Kinds[i]).Length >= required[i]) return true;
            return false;
        }

        void RefreshMenu(HustleConnection connection, bool connected)
        {
            SetText(menuStatus, connection != null ? connection.Status : "");
            Show(resetConnection, connection != null && connection.ConnectionLost);
            var idle = connection != null && !connection.Busy && !connected && !connection.ConnectionLost && !IsListening;
            foreach (var button in connectButtons) button?.SetEnabled(idle);
        }

        void RefreshSettings()
        {
            var match = HustleMatch.Instance;
            var manager = NetworkManager.Singleton;
            var connected = manager != null && manager.IsConnectedClient;
            var playing = connected && match != null && match.IsSpawned && match.Phase.Value == RoundPhase.Playing;
            SetText(settingsEyebrow, playing ? "THE ROUND CLOCK KEEPS RUNNING" : "AUDIO AND CONTROLS");
            settingsEyebrow?.EnableInClassList(Classes.AlertEyebrow, playing);
            if (resumeButton != null) resumeButton.text = playing ? "Resume" : "Close";
            Show(settingsLeave, connected);
        }

        public static string MusicTrack(bool connected, RoundPhase phase, int weather, bool finished, bool chase)
        {
            return !connected || phase == RoundPhase.Waiting ? SoundIds.MusicMenu
                : phase == RoundPhase.Playing ? chase ? SoundIds.MusicChase : weather == 1 ? SoundIds.MusicRoundRainy : SoundIds.MusicRoundSunny
                : finished ? SoundIds.MusicMatchVictory : SoundIds.MusicBriefing;
        }

        void UpdateMusic(bool connected, RoundPhase phase, int weather, bool finished, bool chase)
        {
            var track = MusicTrack(connected, phase, weather, finished, chase);
            // Retried until an AudioManager exists, so the first track is not lost.
            if (track == music || AudioManager.Instance == null) return;
            music = track;
            AudioManager.PlayMusic(track);
        }

        void TrackNotice(HustleMatch match, bool playing)
        {
            var notice = match.Notice;
            if (notice == lastNotice) return;
            var first = lastNotice == null;
            lastNotice = notice;
            // The notice that was already there when this UI started is old news; lobby notices stay in the lobby.
            if (!first && playing && !string.IsNullOrEmpty(notice)) ShowEvent(notice);
        }

        void TrackResults(HustleMatch match)
        {
            var json = match.ResultsJson.Value;
            if (json.Equals(resultsJson)) return;
            resultsJson = json;
            resultsTable = json.Length > 0 ? JsonUtility.FromJson<ResultTable>(json.ToString()) : null;
            resultsBuilt = false;
        }

        void RefreshLobby(HustleMatch match, HustleConnection connection, NetworkManager manager)
        {
            var config = match.config;
            var solo = roomKind == RoomKind.Solo;
            SetText(lobbyRoomCode, RoomLabel(connection, out var hint));
            SetText(lobbyRoomHint, hint);
            SetText(lobbyPlayerCount, $"Players {match.PlayerCount.Value} / {MaxPlayers}");
            var owner = connection != null ? connection.PlayerName : "";
            var current = match.LobbyRoster.Value;
            if (!rosterBuilt || !current.Equals(roster) || owner != rosterOwner)
            {
                roster = current; rosterOwner = owner; rosterBuilt = true;
                BuildLobbyRows(ParseRoster(current.ToString()), owner);
            }
            SetText(lobbyRole, "Role: " + (PlayerCharacter)CurrentCharacter(match));
            var ready = match.LocalState.ready;
            if (readyButton != null)
            {
                readyButton.text = ready ? "Ready ✓  (click to cancel)" : "I'm ready";
                readyButton.EnableInClassList(Classes.IsReady, ready);
                readyButton.SetEnabled(match.Registered);
            }
            startButton?.SetEnabled(manager.IsHost && match.Registered && !match.MatchFinished.Value && (!match.RequireReady || match.ReadyCount.Value >= config.minReadyPlayers));
            SetText(lobbyCaption, solo ? "Solo practice starts on its own."
                : $"Host can start when at least {config.minReadyPlayers} players are ready  ·  {match.ReadyCount.Value} ready now");
            SetText(roomStatus, (connection != null ? connection.Status : "") + "\n" + match.Notice);
        }

        string RoomLabel(HustleConnection connection, out string hint)
        {
            if (connection != null && !string.IsNullOrEmpty(connection.RoomCode)) { hint = "Share this code with the other players"; return connection.RoomCode; }
            switch (roomKind)
            {
                case RoomKind.OnlineHost: hint = "Creating the online room…"; return "…";
                case RoomKind.OnlineJoin: hint = "Online room"; return string.IsNullOrEmpty(joinedCode) ? "–" : joinedCode;
                case RoomKind.LanHost: hint = $"Others join {localAddress} (port 7777)"; return "LAN";
                case RoomKind.LanJoin: hint = $"Host at {joinedAddress}"; return "LAN";
                case RoomKind.Solo: hint = "Solo practice"; return "SOLO";
                default: hint = ""; return "–";
            }
        }

        void BuildLobbyRows(RosterEntry[] entries, string owner)
        {
            if (lobbyPlayers == null) return;
            lobbyPlayers.Clear();
            var ownMarked = false;
            for (var i = 0; i < MaxPlayers; i++)
            {
                var row = NewBox("lobby-row");
                row.Add(NewLabel((i + 1).ToString(Culture), "lobby-row__index"));
                if (i < entries.Length)
                {
                    // The roster has names only, so the first row with this player's name is marked as theirs.
                    var own = !ownMarked && entries[i].Name == owner;
                    ownMarked |= own;
                    row.Add(NewLabel(entries[i].Name + (own ? "  (you)" : ""), "lobby-row__name"));
                    row.Add(NewLabel(entries[i].Ready ? "Ready" : "Not ready", "badge", entries[i].Ready ? "badge--ready" : "badge--not-ready"));
                }
                else
                {
                    row.AddToClassList("lobby-row--waiting");
                    row.Add(NewLabel("(waiting…)", "lobby-row__name"));
                }
                lobbyPlayers.Add(row);
            }
        }

        void RefreshCharacterCards(HustleConfig config)
        {
            for (var i = 0; i < characterCards.Length; i++)
            {
                characterCards[i]?.EnableInClassList(Classes.Selected, i == selectedCharacter);
                if (config == null) continue;
                SetText(characterStats[i], CharacterStats((PlayerCharacter)i, config));
                SetText(characterFlavours[i], CharacterFlavour((PlayerCharacter)i, config));
            }
        }

        void RefreshHud(HustleMatch match)
        {
            var state = match.LocalState;
            var config = match.config;
            var seconds = Mathf.CeilToInt((float)match.Remaining);
            SetText(timer, seconds.ToString(Culture) + " s");
            timer?.EnableInClassList(Classes.TimerLow, seconds < 30);
            SetText(roundInfo, $"ROUND {match.RoundNumber.Value} · {WeatherName(match.Weather.Value).ToUpperInvariant()}");

            var required = Required(match);
            RebuildItemRows(itemListRows, ref itemRowsKey, required, state.deposited);
            var completion = "Completion time: " + (match.Registered && state.completionTime >= 0 ? FormatSeconds(state.completionTime) : "–");
            SetText(completionTime, completion);
            SetText(cashValue, "Cash " + FormatNumber(state.cash));
            SetText(toolsValue, $"Lockpick ×{state.lockpicks} · Wrench ×{state.wrenches}");

            var carried = state.items.Sum(i => i.value);
            var secured = state.deposited.Sum(i => i.value);
            SetText(carriedValue, $"Carried Loot Value {FormatNumber(carried)}  (lost on Capture)");
            SetText(securedValue, $"Secured Loot Value {FormatNumber(secured)}  (safe at the Deposit)");

            var player = HustlePlayer.Local;
            var staminaNow = player != null ? player.Stamina.Value : config.maxStamina;
            var locked = player != null && player.SprintLocked.Value;
            var capacity = Mathf.Max(1, state.capacity);
            var used = state.items.Length + state.lockpicks + state.wrenches;
            SetText(staminaText, $"Stamina {staminaNow.ToString("0", Culture)}/{config.maxStamina.ToString("0", Culture)} · Backpack {used}/{capacity}");
            if (stamina != null)
            {
                stamina.highValue = config.maxStamina;
                stamina.value = staminaNow;
                stamina.title = locked ? $"REST TO {config.sprintUnlockThreshold.ToString("0", Culture)}" : "";
                stamina.EnableInClassList(Classes.StaminaLocked, locked);
            }
            RebuildSlots(state, capacity);

            var promptText = player != null && match.Now < player.StunnedUntil.Value
                ? "CAUGHT — released in " + Mathf.CeilToInt((float)(player.StunnedUntil.Value - match.Now)) + " s"
                : player != null ? player.Prompt : "";
            SetText(prompt, promptText);
            Show(prompt, !string.IsNullOrEmpty(promptText));
            var alert = ReadGuardAlert(player);
            Show(guardEye, alert != GuardAlert.None);
            guardEye?.EnableInClassList(Classes.Chase, alert == GuardAlert.Chase);
            SetText(guardEyeText, alert == GuardAlert.Chase ? "Chase!" : "Investigate");
            Show(chaseVignette, alert == GuardAlert.Chase);

            Show(depositPanel, state.queuePosition > 0 || state.protectedAtDeposit);
            SetText(depositQueue, state.queuePosition > 0 ? $"At the Deposit — Queue position {state.queuePosition}" : "At the Deposit");
            Show(depositProtected, state.protectedAtDeposit);
            SetText(depositWarning, depositWarningText);
            Show(depositWarning, depositWarningText.Length > 0);

            Show(eventBanner, Time.unscaledTime < eventUntil);
            if (Time.unscaledTime - briefingStart < BriefingSeconds) RefreshBriefing(match);
            UpdateTip(match, player, alert, required, state);

            if (!missionOpen) return;
            RebuildItemRows(missionItemRows, ref missionRowsKey, required, state.deposited);
            SetText(missionCompletion, completion);
            SetText(missionBackpack, BackpackSummary(state, used, capacity));
            SetText(missionValues, $"Carried Loot Value {FormatNumber(carried)} (lost on Capture)  ·  Secured Loot Value {FormatNumber(secured)}");
        }

        void RefreshBriefing(HustleMatch match)
        {
            var round = match.RoundNumber.Value;
            SetText(briefingTitle, $"ĐẠI CA'S BRIEFING · ROUND {round} · {DifficultyName(match.Difficulty.Value)}");
            SetText(briefingLine, "Đại Ca: “" + BriefingLine(round) + "”");
            SetText(briefingItems, $"Item List:  Helmet ×{match.RequiredHelmets.Value} · Raincoat ×{match.RequiredRaincoats.Value} · Mirror ×{match.RequiredMirrors.Value}");
            SetText(briefingCash, "Cash:  " + FormatNumber(match.LocalState.cash));
            SetText(briefingWeather, "Weather:  " + WeatherName(match.Weather.Value) + (match.Weather.Value == 1 ? " — wet ground, sprint with care" : ""));
        }

        static int[] Required(HustleMatch match) => new[] { match.RequiredHelmets.Value, match.RequiredRaincoats.Value, match.RequiredMirrors.Value };

        static void RebuildItemRows(VisualElement container, ref string key, int[] required, LootEntry[] deposited)
        {
            if (container == null) return;
            var next = string.Join(",", required) + "|" + string.Join(",", deposited.Select(d => d.kind + ":" + d.value));
            if (next == key) return;
            key = next;
            container.Clear();
            for (var i = 0; i < Kinds.Length; i++)
            {
                var values = DepositedValues(deposited, Kinds[i]);
                var row = NewBox("item-row");
                row.Add(NewLabel(Kinds[i].ToString(), "item-row__name"));
                var count = NewLabel(ItemCount(values.Length, required[i]), "item-row__count");
                count.EnableInClassList(Classes.Complete, required[i] > 0 && values.Length >= required[i]);
                row.Add(count);
                row.Add(NewLabel(ItemValues(values), "item-row__values"));
                container.Add(row);
            }
        }

        void RebuildSlots(PrivateState state, int capacity)
        {
            if (backpackSlots == null) return;
            var next = capacity + "|" + string.Join(",", state.items.Select(i => i.tier)) + "|" + state.lockpicks + "|" + state.wrenches;
            if (next == slotsKey) return;
            slotsKey = next;
            backpackSlots.Clear();
            // Items first, coloured by tier, then tools, then the free slots.
            foreach (var item in state.items) backpackSlots.Add(NewBox("slot", TierSlots[Mathf.Clamp(item.tier, 0, TierSlots.Length - 1)]));
            for (var i = 0; i < state.lockpicks + state.wrenches; i++) backpackSlots.Add(NewBox("slot", "slot--tool"));
            for (var i = state.items.Length + state.lockpicks + state.wrenches; i < capacity; i++) backpackSlots.Add(NewBox("slot"));
        }

        GuardAlert ReadGuardAlert(HustlePlayer player)
        {
            if (player == null) return GuardAlert.None;
            if (Time.unscaledTime >= nextGuardScan)
            {
                nextGuardScan = Time.unscaledTime + GuardScanSeconds;
                guards = FindObjectsByType<CampusGuard>();
            }
            var position = player.transform.position;
            return NearestGuardAlert(guards.Where(g => g != null && g.IsSpawned)
                .Select(g => (Vector3.Distance(position, g.transform.position), g.Mode.Value)));
        }

        void RefreshResults(HustleMatch match, NetworkManager manager, bool finished)
        {
            if (nextRoundButton != null)
            {
                nextRoundButton.SetEnabled(manager.IsHost && !match.MatchFinished.Value);
                nextRoundButton.text = manager.IsHost ? $"Next round (+{match.config.roundCashGrant} Cash)" : "Waiting for the host…";
                Show(nextRoundButton, !finished);
            }
            if (resultsBuilt) return;
            resultsBuilt = true;
            var table = resultsTable ?? new ResultTable();
            var localId = manager.LocalClientId;
            var own = table.rows.FirstOrDefault(r => r != null && r.playerId == localId);
            var heading = ResultsHeading(table);

            SetText(resultsHeading, heading);
            BuildResultRows(table, localId, Required(match).Sum());
            SetText(matchScore, MatchScore(table, localId));
            SetText(resultsDaiCa, "Đại Ca: “" + ResultsDaiCaLine(own != null ? own.rank : 0) + "”");
            SetText(rewardStatus, own != null ? $"Round earnings +{own.cashReward} Cash  ·  now {FormatNumber(own.cashEnd)} Cash" : "");

            var winner = table.rows.FirstOrDefault(r => r != null && r.playerId == table.matchWinnerId);
            SetText(victoryHeading, heading);
            SetText(victoryTitle, WinnerPrefix(table));
            SetText(victoryWinner, winner == null ? "Crew" : winner.name + (winner.playerId == localId ? "  (you)" : ""));
            SetText(victorySubtitle, table.wonByForfeit ? "Everyone else left the room" : "First to 3 round wins");
            BuildPodium(table, localId);
            SetText(victoryDaiCa, "Đại Ca: “" + VictoryDaiCaLine(table.matchFinished && table.matchWinnerId == localId) + "”");

            // GDD 1.6 round stingers: a fanfare for the round winner, a trombone for the others. Once per round.
            var sting = table.matchId + ":" + table.round;
            if (resultsTable == null || table.matchFinished || sting == stingKey) return;
            stingKey = sting;
            AudioManager.Play(own != null && own.rank == 1 ? SoundIds.StingRoundWin : SoundIds.StingRoundLose);
        }

        void BuildResultRows(ResultTable table, ulong localId, int required)
        {
            if (resultsRows == null) return;
            resultsRows.Clear();
            foreach (var row in table.rows.Where(r => r != null).OrderBy(r => r.rank > 0 ? r.rank : int.MaxValue))
            {
                var own = row.playerId == localId;
                var line = NewBox("results-row");
                line.EnableInClassList(Classes.OwnRow, own);
                line.Add(NewLabel(row.rank > 0 ? row.rank.ToString(Culture) : "–", "col-rank"));
                line.Add(NewLabel(row.name + (own ? "  (you)" : ""), "col-name"));
                line.Add(NewLabel(ResultItemListCell(row, required), "col-list"));
                line.Add(NewLabel(FormatNumber(row.value), "col-value"));
                line.Add(NewLabel(FormatSeconds(row.fullList ? row.completionTime : -1), "col-time"));
                resultsRows.Add(line);
            }
        }

        void BuildPodium(ResultTable table, ulong localId)
        {
            if (podium == null) return;
            podium.Clear();
            var order = PodiumOrder(table);
            // Drawn 2nd, 1st, 3rd from left to right.
            foreach (var place in new[] { 2, 1, 3 })
            {
                var row = place <= order.Length ? order[place - 1] : null;
                var column = NewBox("podium-column");
                if (row == null) column.AddToClassList("podium-column--empty");
                column.Add(NewLabel(row == null ? "—" : row.name + (row.playerId == localId ? " (you)" : ""), "podium-name"));
                column.Add(NewLabel(row == null ? "" : row.roundWins + (row.roundWins == 1 ? " round win" : " round wins"), "podium-wins"));
                var block = NewBox("podium-block", "podium-block--" + place);
                block.Add(NewLabel(place == 1 ? "1st" : place == 2 ? "2nd" : "3rd"));
                column.Add(block);
                podium.Add(column);
            }
        }

        void RefreshShopSummary(HustleMatch match)
        {
            if (shopSummary == null || match == null) return;
            var config = match.config;
            var lockpicks = Mathf.Max(0, lockpickCount != null ? lockpickCount.value : 0);
            var wrenches = Mathf.Max(0, wrenchCount != null ? wrenchCount.value : 0);
            var cost = lockpicks * config.lockpickPrice + wrenches * config.wrenchPrice;
            SetText(shopSummary, $"Lockpick {config.lockpickPrice} Cash  ·  Wrench {config.wrenchPrice} Cash  ·  this order {cost} Cash  ·  you have {FormatNumber(match.LocalState.cash)} Cash\n" +
                "Tools use backpack slots and do not carry over to the next round.");
        }

        static string BackpackSummary(PrivateState state, int used, int capacity)
        {
            var lines = state.items.Select(i => $"{(ItemKind)Mathf.Clamp(i.kind, 0, 2)} · {(LootTier)Mathf.Clamp(i.tier, 0, 3)} · {FormatNumber(i.value)}").ToList();
            if (lines.Count == 0) lines.Add("No items yet.");
            lines.Add($"Lockpick ×{state.lockpicks}  ·  Wrench ×{state.wrenches}  ·  {used}/{capacity} slots used");
            return string.Join("\n", lines);
        }

        static string LocalAddress()
        {
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var address in adapter.GetIPProperties().UnicastAddresses)
                        if (address.Address.AddressFamily == AddressFamily.InterNetwork) return address.Address.ToString();
                }
            }
            catch (Exception) { /* Some platforms do not list adapters; the hint below still works. */ }
            return "this computer's IP";
        }

        static void Show(VisualElement element, bool visible)
        {
            if (element != null) element.EnableInClassList(Classes.Hidden, !visible);
        }

        static void SetText(TextElement element, string text)
        {
            if (element != null && element.text != text) element.text = text;
        }

        static Label NewLabel(string text, params string[] classes)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var name in classes) label.AddToClassList(name);
            return label;
        }

        static VisualElement NewBox(params string[] classes)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var name in classes) box.AddToClassList(name);
            return box;
        }

        // ---- Pure text and ordering rules, kept static so EditMode tests can check them. ----

        // LobbyRoster lines look like "Name  -  READY" or "Name  -  not ready" (HustleMatch.Publish).
        public static RosterEntry[] ParseRoster(string roster)
        {
            if (string.IsNullOrWhiteSpace(roster)) return Array.Empty<RosterEntry>();
            var entries = new List<RosterEntry>();
            foreach (var raw in roster.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var cut = line.LastIndexOf(RosterSeparator, StringComparison.Ordinal);
                var status = cut >= 0 ? line.Substring(cut + RosterSeparator.Length).Trim() : "";
                var known = status == "READY" || status == "not ready";
                entries.Add(new RosterEntry(known ? line.Substring(0, cut).Trim() : line, status == "READY"));
            }
            return entries.ToArray();
        }

        public static int[] DepositedValues(IEnumerable<LootEntry> deposited, ItemKind kind) =>
            deposited == null ? Array.Empty<int>() : deposited.Where(d => d != null && d.kind == (int)kind).Select(d => d.value).ToArray();

        public static string ItemCount(int have, int need) => need > 0 && have >= need ? $"{have}/{need} ✓" : $"{have}/{need}";

        public static string ItemValues(IReadOnlyCollection<int> values) =>
            values == null || values.Count == 0 ? "–" : string.Join(" + ", values.Select(FormatNumber));

        public static string ResultItemListCell(ResultRow row, int required) =>
            row != null && row.fullList ? "Complete ✓" : $"{(row != null ? row.depositedCount : 0)} / {required} ✗";

        public static string FormatSeconds(double seconds) => seconds >= 0 ? Math.Round(seconds).ToString("0", Culture) + " s" : "–";

        public static string FormatNumber(int value) => value.ToString("N0", Culture);

        public static string ResultsHeading(ResultTable table) => table != null && table.wonByForfeit ? "EVERYONE ELSE LEFT" : "TIME'S UP";

        public static string WinnerPrefix(ResultTable table) => table != null && table.wonByForfeit ? "WINNER BY FORFEIT" : "MATCH WINNER";

        public static string ResultsDaiCaLine(int ownRank) => ownRank == 1 ? DaiCaRoundWin : DaiCaRoundLoss;

        public static string VictoryDaiCaLine(bool localWon) => localWon ? DaiCaMatchWin : DaiCaMatchLoss;

        public static string BriefingLine(int round) => round <= 1 ? DaiCaFirstBriefing : DaiCaLaterBriefing;

        public static string MatchScore(ResultTable table, ulong localId)
        {
            if (table == null || table.rows == null || table.rows.Length == 0) return "";
            var scores = table.rows.Where(r => r != null).Select(r => (r.playerId == localId ? "You" : r.name) + " " + r.roundWins);
            return "Match score:  " + string.Join("  ·  ", scores) + "   (first to 3 wins)";
        }

        // Most round wins first, then the last round's rank; unranked rows (rank 0) go last. The match winner,
        // the only player with 3 wins, therefore always stands on the top step.
        public static ResultRow[] PodiumOrder(ResultTable table)
        {
            if (table == null || table.rows == null) return Array.Empty<ResultRow>();
            return table.rows.Where(r => r != null)
                .OrderByDescending(r => r.roundWins)
                .ThenBy(r => r.rank > 0 ? r.rank : int.MaxValue)
                .ToArray();
        }

        public static string CharacterStats(PlayerCharacter character, HustleConfig config)
        {
            var sprint = character == PlayerCharacter.Runner ? config.runnerSprintSpeed : config.sprintSpeed;
            var interact = character == PlayerCharacter.Technician ? config.technicianMultiplier : 1f;
            var backpack = character == PlayerCharacter.Carrier ? config.carrierCapacity : config.standardCapacity;
            return $"Sprint {sprint.ToString("0.0", Culture)} m/s\nInteract ×{interact.ToString("0.0", Culture)}\nBackpack {backpack}";
        }

        public static string CharacterFlavour(PlayerCharacter character, HustleConfig config)
        {
            switch (character)
            {
                case PlayerCharacter.Runner: return "Fastest sprint";
                case PlayerCharacter.Technician: return "Opens trunks faster";
                default: return $"Carries {config.carrierCapacity - config.standardCapacity} more";
            }
        }

        // Guard mode is per guard, not per target: a guard chasing someone else nearby also lights the eye.
        // Any chase within range wins; otherwise the nearest guard in range decides whether to show Investigate.
        public static GuardAlert NearestGuardAlert(IEnumerable<(float distance, GuardMode mode)> guards, float range = GuardAlertRange)
        {
            var nearby = (guards ?? Enumerable.Empty<(float distance, GuardMode mode)>()).Where(g => g.distance <= range).ToArray();
            if (nearby.Any(g => g.mode == GuardMode.Chase || g.mode == GuardMode.Warning)) return GuardAlert.Chase;
            return nearby.Length > 0 && nearby.OrderBy(g => g.distance).First().mode == GuardMode.Investigate ? GuardAlert.Investigate : GuardAlert.None;
        }

        public static string DifficultyName(int difficulty)
        {
            switch ((MissionDifficulty)difficulty)
            {
                case MissionDifficulty.Easy: return "EASY";
                case MissionDifficulty.Medium: return "MEDIUM";
                case MissionDifficulty.MediumPlus: return "MEDIUM+";
                default: return "HARD";
            }
        }

        public static string WeatherName(int weather) => weather == 1 ? "Rainy" : "Sunny";

        static string VolumeCaption(AudioManager.Channel channel, float value)
        {
            var name = channel == AudioManager.Channel.Sfx ? "Sound effects" : channel.ToString();
            return $"{name}  {Mathf.RoundToInt(value * 100)}%";
        }

        static string SensitivityCaption(float value) => "Mouse sensitivity  " + value.ToString("0.00", Culture);
    }
}
