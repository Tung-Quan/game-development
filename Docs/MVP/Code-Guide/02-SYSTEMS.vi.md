# 02 — Player, kết nối, NPC, UI và scene

[Về mục lục](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/README.vi.md) · [Luật và dữ liệu](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/01-RULES-AND-DATA.vi.md) · [Chỗ cần chỉnh](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/03-TUNING-AND-DEBUG.vi.md)

## 1. Scene bắt đầu chạy như thế nào?

Mở [CampusLevel1](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Scenes/CampusLevel1.unity) rồi Play. Các object quan trọng trong scene đã lưu:

| Object/hệ | Component chính | Công việc |
|---|---|---|
| Helmet Hustle Network | NetworkManager + UnityTransport + HustleConnection | Bắt đầu host/client và spawn player |
| Authoritative Match | NetworkObject + HustleMatch, reference config | Network-spawn rồi tạo Model ở server |
| Helmet Hustle UI | UIDocument + HustleUI | Hiện menu ngay cả trước khi mở mạng |
| Campus Geometry | NavMeshSurface và geometry | Nạp NavMesh/địa hình/vật cản |
| Campus Guard | NetworkObject, NetworkTransform, NavMeshAgent, CampusGuard | Host chạy AI; client nhận vị trí/mode |
| Guard Patrol Points | Các Transform waypoint | Điểm đến tuần tra được guard tham chiếu |
| Các station | CampusInteractable, collider và visual con | Gắn ID với đồ/clue/locker trong scene |
| Synchronized Weather | CampusWeather, AudioSource, child Rain | Đọc thời tiết chung và dựng hiệu ứng cục bộ |
| Core Director / Main Camera | CoreDirector, sound/mixer; Camera, CinemachineBrain | Dịch vụ template và camera hiển thị |

Không có một `main()` gọi tuần tự mọi file. Unity gọi vòng đời từng component; khi vào mạng, Netcode gọi thêm `OnNetworkSpawn`. Vì thế code thường chặn bằng `IsSpawned`, `IsServer`, `IsOwner` và kiểm tra singleton trước khi làm việc. Đừng suy rằng thứ tự các file trong thư mục chính là thứ tự thực thi.

## 2. Menu nối vào kết nối bằng cách nào?

<!-- source-snippet:ui-buttons -->
[Trích source: HustleUI.cs, dòng 36–42](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleUI.cs:36)

```csharp
root.Q<Button>("soloButton").clicked += () => { SetName(); HustleConnection.Instance.StartLocal(true); };
root.Q<Button>("localHostButton").clicked += () => { SetName(); HustleConnection.Instance.StartLocal(false); };
root.Q<Button>("localJoinButton").clicked += () => { SetName(); HustleConnection.Instance.JoinLocal(addressInput.value); };
root.Q<Button>("onlineHostButton").clicked += () => { SetName(); HustleConnection.Instance.CreateOnline(); };
root.Q<Button>("onlineJoinButton").clicked += () => { SetName(); HustleConnection.Instance.JoinOnline(codeInput.value); };
root.Q<Button>("startButton").clicked += () => HustleConnection.Instance.StartRound();
foreach (var button in root.Query<Button>(className: "leave-button").ToList()) button.clicked += () => HustleConnection.Instance.Leave();
```

`HustleUI.OnEnable` dùng `root.Q<Button>("...")` tìm phần tử có cùng `name` trong UXML và gắn callback. Ví dụ **Solo Practice** gọi `SetName()` rồi `StartLocal(true)`. UXML chỉ khai báo button; callback C# mới làm nó hoạt động.

<!-- source-snippet:connection-local -->
[Trích source: HustleConnection.cs, dòng 56–69](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConnection.cs:56)

```csharp
public void StartLocal(bool solo)
{
    if (Busy || manager.IsListening) return;
    manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7777, "0.0.0.0");
    autoStart = solo;
    Status = manager.StartHost() ? solo ? "Starting solo practice..." : "Local room ready on port 7777. Wait for players, then start." : "Could not start host. Port 7777 may be in use.";
}
public void JoinLocal(string address)
{
    if (Busy || manager.IsListening) return;
    if (!System.Net.IPAddress.TryParse(address.Trim(), out _)) { Status = "Enter a valid IP address."; return; }
    manager.GetComponent<UnityTransport>().SetConnectionData(address.Trim(), 7777);
    Status = manager.StartClient() ? "Connecting to local room..." : "Could not start the client.";
}
```

Solo hiện là **host và local client trong cùng tiến trình**, sau khi đăng ký xong thì `HustleConnection.Update` tự gửi StartRoundRpc. Local room cũng StartHost nhưng đợi host bấm Start. Join IP gọi StartClient tới cổng7777. Host nghe `0.0.0.0`; `127.0.0.1` chỉ dùng để nối trên cùng máy, còn máy khác dùng IP của máy host.

### Phân biệt ID kết nối, profile, vật phẩm và loại đồ

| ID | Kiểu | Ý nghĩa |
|---|---|---|
| `OwnerClientId` / sender ID | `ulong` | Danh tính kết nối do Netcode cấp trong phiên; dùng ownership, RPC, result row |
| `LocalPlayerId` | Chuỗi GUID | Profile lưu bằng PlayerPrefs theo tên trên máy; dùng receipt thưởng và profile Services |
| `CampusInteractable.id` | `int` | Danh tính một trạm/món cụ thể trong map; ví dụ helmet10, mirror15 |
| `ItemKind` | Enum, truyền qua mạng dạng số trong inventory | Loại món: Helmet0, Raincoat1, Mirror2; hai helmet có ID khác nhau nhưng cùng kind |

`SelectProfile` cắt tên còn tối đa24 ký tự và lấy/tạo GUID cục bộ. Đổi tên có thể chọn một profile/ledger khác; đây chưa phải đăng nhập tài khoản. Khi chạy hai cửa sổ, tham số `--hustle-profile SmokeClient` chọn tên/profile riêng cho bản exe.

### Giới hạn phòng và khóa vào giữa trận

<!-- source-snippet:connection-approve -->
[Trích source: HustleConnection.cs, dòng 46–55](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConnection.cs:46)

```csharp
void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
{
    var waiting = HustleMatch.Instance == null || !HustleMatch.Instance.IsSpawned || HustleMatch.Instance.Phase.Value == Domain.RoundPhase.Waiting;
    response.Approved = waiting && manager.ConnectedClientsIds.Count < 4;
    response.CreatePlayerObject = response.Approved;
    response.Position = HustlePlayer.SpawnPoint(request.ClientNetworkId);
    response.Rotation = Quaternion.identity;
    response.Reason = waiting ? "Room full (maximum four players)." : "Round already started. Join the next room.";
    response.Pending = false;
}
```

Approval kiểm tra Waiting và dưới4 người, cấp spawn theo ID. `MatchModel.AddPlayer` cũng giới hạn4, và StartRoundRpc đợi tất cả người kết nối đăng ký. UI Start chỉ bật cho host nhưng quyền cuối vẫn phải được host kiểm tra trong RPC. Code hiện cho Start khi có ít nhất một người; dòng “2–4 players for PvP” là hướng dẫn trong UI, chưa phải validation bắt buộc tối thiểu hai người ở local room.

### Online bằng mã phòng: có code, chưa có chứng nhận internet

`CreateOnline/JoinOnline` khởi tạo Unity Services với profile riêng, đăng nhập anonymous rồi dùng Multiplayer Sessions. Tạo phòng gọi `CreateSessionAsync` với `MaxPlayers=4`, private, `Type="helmet-hustle"` và `WithRelayNetwork`; join gọi `JoinSessionByCodeAsync`. Khi host Start, session được khóa nếu có host session. Lỗi được đưa vào `Status` và manager được shutdown nếu cần.

Đường này khác direct IP và cần quyền/cấu hình dịch vụ của project. Không có API key LLM trong source. Kết quả localhost không chứng minh tạo/join phòng qua internet đã chạy được.

## 3. Player mới dùng motor template như thế nào?

`HustlePlayer` implement `IPlayerAddon`. `CorePlayerManager.Awake` cache reference và tìm các addon; template gọi Initialize:

<!-- source-snippet:core-addons -->
[Trích source: CorePlayerManager.cs, dòng 190–201](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CorePlayerManager.cs:190)

```csharp
private void InitializeAddons()
{
    if (m_Addons == null) m_Addons = new List<IPlayerAddon>();
    else m_Addons.Clear();

    GetComponents(m_Addons);

    foreach (var addon in m_Addons)
    {
        addon.Initialize(this);
    }
}
```

`HustlePlayer.Initialize` nhận CorePlayerManager để dùng `CoreMovement` và `CoreCamera`. Khi network-spawn, owner được ghi vào singleton `HustlePlayer.Local`, đặt về spawn và đổi skinned mesh của chính mình sang ShadowsOnly để camera thứ nhất không bị body che.

### Hai đường input đang tồn tại

```mermaid
flowchart LR
    I[Input Actions: Move / Look / Sprint] --> E[CoreInputHandler phát event]
    E --> C[CorePlayerManager]
    C --> M[CoreMovement + WalkAbility + CharacterController]
    C --> K[CoreCameraController + Cinemachine]
    B[Keyboard.current: E / G / Tab / Esc / Ctrl] --> H[HustlePlayer.Update]
    H --> R[RPC tương tác / chôm / trả đồ]
    H --> C
    H --> U[HustleUI local panels]
```

Move/look/sprint đi qua [Input Actions asset](C:/Users/tungq/HelmetHustle/Assets/Core/Settings/GameplayInputSystem_Actions.inputactions), `CoreInputHandler`, template events và motor. E/G/Tab/Esc/Ctrl lại đọc trực tiếp Keyboard trong `HustlePlayer`. Sửa binding Input Actions không tự đổi E thành F. Generated wrapper [GameplayKitInputSystem_Actions.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Framework/GameplayKitInputSystem_Actions.cs) là nơi cần lần theo class `GameplayInputSystem_Actions`; không ưu tiên sửa generated wrapper thay vì asset binding.

### Quyền di chuyển và tốc độ

<!-- source-snippet:player-movement -->
[Trích source: HustlePlayer.cs, dòng 54–59](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:54)

```csharp
var canMove = match.Phase.Value == RoundPhase.Playing && match.Now >= StunnedUntil.Value && !(ui != null && ui.ModalOpen);
core.SetMovementInputEnabled(canMove);
core.CoreCamera.SetLookSensitivity(canMove ? .08f : 0);
core.CoreMovement.moveSpeed = keyboard.leftCtrlKey.isPressed ? 1.6f : 3.6f;
core.CoreMovement.sprintSpeed = keyboard.leftCtrlKey.isPressed ? 1.6f : 6;
if (!canMove) { CancelSteal(match); Prompt = ""; return; }
```

Chỉ owner chạy nhánh này. `canMove` yêu cầu đang Playing, hết stun và không mở modal. `SetMovementInputEnabled(false)` của template xóa move input/sprint; camera sensitivity chuyển0. Menu không đổi Time.timeScale, nên server clock, NPC và người khác vẫn chạy.

Tốc độ **thực tế được gán mỗi frame**: walk3.6, sprint6, Ctrl cả hai1.6. Prefab đang lưu moveSpeed3/sprintSpeed9 nhưng bị các dòng trên ghi đè. `WalkAbility` dùng hai field motor đó, còn acceleration/gravity/grounding nằm trong template. Ctrl hiện không đổi chiều cao collider/camera, nên đây là đi chậm, chưa phải crouch.

Motor `CoreMovement` kế thừa NetworkTransform và movement của prefab là owner-authoritative. Host kiểm tra tương tác bằng vị trí mà nó quan sát qua đồng bộ; chưa có bộ xác thực chống teleport/tốc độ gian lận.

## 4. Tìm mục tiêu và điểm nhìn

<!-- source-snippet:player-target -->
[Trích source: HustlePlayer.cs, dòng 92–107](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:92)

```csharp
void FindTarget()
{
    target = null; victim = null;
    var camera = Camera.main;
    if (camera == null) return;
    var hits = Physics.RaycastAll(camera.transform.position, camera.transform.forward, 3.1f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
    foreach (var hit in hits)
    {
        if (hit.transform.IsChildOf(transform)) continue;
        var other = hit.collider.GetComponentInParent<HustlePlayer>();
        if (other != null && other != this) { victim = other; return; }
        var station = hit.collider.GetComponentInParent<CampusInteractable>();
        if (station != null && station.Available) target = station;
        return; // Solid walls block interaction targeting.
    }
}
```

Camera raycast tối đa3.1m, sắp hit gần trước. Bỏ collider của chính player, gặp player khác thì lấy victim; gặp station còn available thì lấy target; gặp tường thì return ngay. Đây là bước chọn mục tiêu cục bộ. Host vẫn kiểm tra `InReach` với range2.7m và eye point cao1.45m để quyết định nhặt.

Có ba điểm cao khác nhau cần phân biệt: camera root1.55m trong prefab; `HustlePlayer.Eye`1.45m cho kiểm tra host; guard Eye1.65m. Đổi chiều cao camera không tự đổi điểm host raycast.

Camera first-person được tạo bằng Cinemachine HardLockToTarget + RotateWithFollowTarget và CoreCameraMode xoay player Coupled. Mặc định generator đặt FOV75 và camera sensitivity0.08; sensitivity tiếp tục bị HustlePlayer gán mỗi frame. Đổi FOV nên chỉnh prefab camera hiện dùng; chỉ sửa dòng generator sẽ không cập nhật prefab đã tạo.

## 5. Các vật phẩm, clue và cửa

`CampusInteractable` không tự nghe phím E và không tự tính reward. Nó giữ metadata và nhận state hiển thị từ HustleMatch:

<!-- source-snippet:station-apply -->
[Trích source: CampusInteractable.cs, dòng 17–21](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusInteractable.cs:17)

```csharp
public void Apply(bool available, int revision)
{
    Available = available; Revision = revision;
    if (visual != null) visual.SetActive(available);
}
```

`ApplyWorld` gọi `station.Apply` khi NetworkList thay đổi. Item có holder → available=false → visual con bị tắt. Reset item → available=true → hiện lại đúng vị trí trạm đã lưu.

`InteractionKind` gồm Item/Ticket/Attendant/Sign/Locker. Các trạm clue không phải item trong inventory. Station ID phải duy nhất trong toàn scene; `stations.Add` và Model dictionary sẽ không chấp nhận ID trùng.

`LockerDoor.Update` đọc shared LockerOpen và MoveTowards vị trí đóng cộng3.2m theo trục y, tốc độ4 đơn vị/giây. Cánh cửa có collider và NavMeshObstacle carving; generator bỏ cánh cửa khỏi dữ liệu bake tĩnh để trạng thái mở không bị một bức tường NavMesh cố định giữ lại.

## 6. Guard nhìn và quyết định như thế nào?

Đây là **FSM viết bằng C#**, không có model ML. Chỉ host bật NavMeshAgent khi network-spawn; agent được lưu disabled trong scene để không tìm mesh trước lúc NavMeshSurface nạp dữ liệu. Client giữ visual/NetworkTransform/mode, không tự đưa quyết định bắt người.

### Bước nhìn thấy

<!-- source-snippet:guard-see -->
[Trích source: CampusGuard.cs, dòng 28–36](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:28)

```csharp
public bool CanSee(HustlePlayer player)
{
    var match = HustleMatch.Instance;
    if (match == null || player == null) return false;
    var delta = player.Eye - Eye;
    return delta.sqrMagnitude <= match.config.guardViewRange * match.config.guardViewRange &&
        Vector3.Dot(transform.forward, delta.normalized) >= Mathf.Cos(match.config.guardFov * Mathf.Deg2Rad * .5f) &&
        HustleMatch.HasLine(Eye, player.Eye, transform, player.transform);
}
```

Range mặc định12m, FOV toàn góc100° tức ±50° quanh hướng nhìn. Dot phải từ cos50° trở lên và LOS không bị vật cản. Mắt guard là position+(0,1.65,0); `HasLine` bỏ qua collider thuộc guard/player, bỏ trigger, gặp collider rắn khác thì chặn.

### Bước tích lũy nghi ngờ

<!-- source-snippet:guard-evidence -->
[Trích source: CampusGuard.cs, dòng 85–106](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:85)

```csharp
void Scan(HustleMatch match)
{
    var strongest = 0f; var sawEvidence = false;
    foreach (var state in match.Model.Players.Values)
    {
        if (!state.Connected || !match.Model.CanAct(state.Id, match.Now)) continue;
        var p = match.Player(state.Id);
        if (p == null || match.Now < p.ProtectedUntil.Value) continue;
        suspicion.TryGetValue(state.Id, out var amount);
        // The orange marked zone is public evidence, not hidden inventory inspection.
        var restricted = p.transform.position.x > 6 && p.transform.position.z > 3;
        var witnessed = evidenceUntil.TryGetValue(state.Id, out var expiry) && match.Now < expiry;
        var visible = CanSee(p);
        amount = Mathf.Clamp01(amount + (visible && (restricted || witnessed) ? .12f : -.045f));
        suspicion[state.Id] = amount;
        if (!visible || amount <= strongest) continue;
        strongest = amount; target = state.Id; lastSeen = p.transform.position; sawEvidence = true;
    }
    if (sawEvidence && strongest >= .99f) Mode.Value = GuardMode.Chase;
    else if (sawEvidence && strongest > .2f && Mode.Value != GuardMode.Chase) Mode.Value = GuardMode.Suspicious;
    else if (Mode.Value == GuardMode.Suspicious) { Mode.Value = GuardMode.Search; searchUntil = Time.time + 3; }
}
```

Scan mỗi0.12 giây. Mỗi người có một mức0..1. Nếu nhìn thấy và người đó đang ở vùng restricted hoặc có chứng cứ trộm còn hạn thì +0.12 mỗi scan; nếu không thì -0.045. Trên0.2 có thể Suspicious, từ0.99 chuyển Chase. Các bước rời rạc theo scan nên không nên mô tả đây là công thức tăng chính xác mỗi giây; không có cản trở thì cỡ9 lần scan để từ0 lên1.

`WitnessTheft` được gọi **sau** pickup/steal thành công. Guard `Witness` chỉ gán evidence10 giây và suspicion1 khi thật sự CanSee actor lúc đó. Guard không đọc inventory bí mật để kết luận ai là trộm. Không có bằng chứng “nghe tiếng bước chân” trong thuật toán hiện tại.

Vùng restricted đang hardcode `x>6 && z>3`, không tự khớp theo mesh màu cam. Khi sửa map, cần sửa logic vùng hoặc thiết kế một component vùng mới.

### Các state và di chuyển

| State | Hành vi hiện tại |
|---|---|
| Patrol | Đi waypoint tuần tự, tốc độ2.3; gần điểm dưới0.65m thì sang điểm tiếp |
| Suspicious | Đi tới lastSeen tốc độ2.5; Scan có thể nâng lên Chase hoặc chuyển Search |
| Chase | Nếu còn thấy: cập nhật lastSeen, đi tốc độ5; gần dưới1.25m và LOS thì gọi Capture |
| Search | Đi lastSeen tốc độ3.5; timeout4s khi mất mục tiêu Chase, hoặc3s từ Suspicious |
| Return | Nhánh đi waypoint hiện tại, tốc độ2.3, rồi trở lại Patrol |

Không thấy mục tiêu trong Chase thì không tiếp tục cập nhật vị trí bí mật của mục tiêu; chỉ dùng lastSeen. `Move` cập nhật destination không quá một lần mỗi0.25s. NavMeshAgent tìm đường trên mesh, còn FSM chọn destination; hai phần khác nhau.

## 7. Thời tiết tác động phần nào?

Host chọn Weather0/1; `CampusWeather` trên từng client đọc enum này và áp dụng visual khi giá trị đổi:

<!-- source-snippet:weather-apply -->
[Trích source: CampusWeather.cs, dòng 16–21](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusWeather.cs:16)

```csharp
applied = match.Weather.Value; var rainy = applied == 1;
if (sun != null) { sun.intensity = rainy ? .7f : 1.8f; sun.color = rainy ? new Color(.72f, .82f, 1) : new Color(1, .91f, .74f); }
RenderSettings.fog = rainy; RenderSettings.fogColor = new Color(.3f, .38f, .42f); RenderSettings.fogDensity = .012f;
RenderSettings.ambientLight = rainy ? new Color(.45f, .52f, .58f) : new Color(.65f, .7f, .73f);
if (rain != null) { if (rainy) rain.Play(); else rain.Stop(); }
if (ambience == null) return;
```

| Thành phần | Sunny | Rainy |
|---|---|---|
| Sun intensity | 1.8 | 0.7 |
| Sun color | Ấm | Xanh lạnh |
| Fog | Tắt | Bật, density0.012 |
| Rain particle | Stop | Play |
| Audio ambience | Stop | Clip noise sinh bằng code, loop volume0.28 |

Noise dùng random seed731 chỉ để sinh âm thanh prototype lặp lại. Nó không quyết định mã locker hay weather. Số sample44100 ở sample rate22050 tạo clip2 giây, không phải clip1 giây. Mưa hiện chưa thay độ bám đường, tốc độ player hoặc tầm nhìn logic của guard; đổi fog là đổi trình bày, không tự đổi CanSee.

## 8. UI Toolkit: layout, style, state

| Chỗ sửa | Dùng cho |
|---|---|
| [Hustle.uxml](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uxml) | Thêm/sắp phần tử, caption tĩnh, field, button |
| [Hustle.uss](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uss) | Màu, font size, padding, width, vị trí, class `.hidden` |
| [HustleUI.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleUI.cs:62) | Chuỗi sinh động, panel theo phase, đồng hồ, objective, inventory, cursor |
| [HustlePanelSettings.asset](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Settings/HustlePanelSettings.asset) | ScaleWithScreenSize, reference1440×900 và theme |

<!-- source-snippet:ui-uxml-hud -->
[Trích source: Hustle.uxml, dòng 8–9](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uxml:8)

```xml
<ui:Label name="weather" text="LEVEL 01" />
<ui:Label name="timer" text="03:00" class="timer" />
```

Ví dụ `name="timer"` được C# tìm bằng `root.Q<Label>("timer")` rồi gán text. Đổi name trong UXML phải sửa nơi query trong C#. `class="timer"` lại nối tới `.timer` trong USS để đổi kiểu dáng; name và class có vai trò khác nhau.

`Update` điều khiển panel mỗi frame; phần cập nhật text được throttle0.1s. Menu hiện khi chưa IsConnectedClient; lobby ởWaiting; HUD ởPlaying; results ởResults. Journal/pause/locker là modal local. Trong modal cursor hiện và unlock; ngoài modal cursor lock. Không có `Time.timeScale=0` trong flow pause.

`RenderResults` vừa tạo dòng bảng xếp hạng vừa gọi ledger cục bộ; xem chương01. Các text trong UI hiện chủ yếu tiếng Anh, không có Localization table. Muốn Việt hóa đầy đủ phải tìm cả UXML lẫn chuỗi C# trong UI/Match/Puzzle/Connection.

## 9. Khi bấm Leave hoặc mất host

<!-- source-snippet:connection-leave -->
[Trích source: HustleConnection.cs, dòng 128–143](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConnection.cs:128)

```csharp
public async void Leave()
{
    if (leaving) return;
    leaving = true; Busy = true;
    try { if (session != null) await session.LeaveAsync(); }
    catch (Exception) { /* Shutdown and reload still release local objects if the service is unreachable. */ }
    if (manager != null && manager.IsListening) manager.Shutdown();
    var director = Blocks.Gameplay.Core.CoreDirector.GetInstance();
    if (director != null) Destroy(director.gameObject);
    var soundPool = GameObject.Find("SoundSystemSources");
    if (soundPool != null) Destroy(soundPool);
    Destroy(manager.gameObject);
    // Let deferred destruction finish before the replacement scene's singleton Awakes.
    await Task.Delay(100);
    SceneManager.LoadScene("CampusLevel1");
}
```

Leave thoát session nếu có, shutdown manager, dọn CoreDirector và sound pool persistent, hủy manager, đợi100ms để deferred destruction hoàn tất rồi load lại CampusLevel1. Đây là reload scene để tạo menu/lobby sạch; không phải reset vài label trên scene đang chạy. Tên scene và tên object sound pool hiện là chuỗi cố định.

Khi client rời, host còn sống nên `PlayerLeft` xử lý trả đồ. Khi host mất, client không còn Model để tiếp tục trận. `Disconnected` đặt ConnectionLost/Status và mở đường Return to menu; không có host migration/reconnect. `RoundPhase.Aborted`/`MatchModel.Abort` có ở Domain/test, nhưng nhánh mất host thực tế chưa có một lệnh server broadcast Aborted.

## 10. CampusBuilder tạo gì, chạy vào lúc nào?

<!-- source-snippet:builder-safety -->
[Trích source: CampusBuilder.cs, dòng 30–35](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Editor/CampusBuilder.cs:30)

```csharp
public static void Create()
{
    if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
    if (File.Exists(ScenePath)) throw new InvalidOperationException("Campus already exists; open it instead. Generator does not overwrite authored scenes.");
    for (int i = 0; i < SceneManager.sceneCount; i++)
        if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save your current scene changes before generating the campus.");
```

Menu **Create MVP Campus (once)** chỉ để tạo lần đầu. Nó từ chối nếu file scene đã tồn tại hoặc còn scene chưa lưu. Không xóa scene để chạy lại chỉ nhằm áp một thay đổi nhỏ: hãy sửa asset hiện có bằng Unity Editor và lưu.

`Create` tạo map40×40, scooter blockout, tường/booth/storage,10 station, config, player/camera prefab, network manager, NavMesh, guard, weather, UI và đăng ký build scene. `MakePlayer` nạp CorePlayer vào vùng chỉnh prefab, thay thành playerMVP rồi SaveAsPrefabAsset dưới thư mục riêng; Core prefab gốc không bị ghi đè.

Định nghĩa vị trí khi tạo lần đầu:

| Station ID | Loại | Vị trí x,y,z | Gate |
|---:|---|---|---|
| 10 / 11 | Helmet | (-10,0,-1) / (-5,0,6) | Không locker |
| 12 / 13 | Raincoat | (10,0,11) / (13,0,11) | NeedsLocker |
| 14 / 15 | Mirror | (5,0,10) / (7,0,-6) | Không locker |
| 100 | Ticket | (-8,0,-10) | Clue |
| 101 | Attendant | (-13,0,-7) | Clue |
| 102 | Sign | (5,0,4) | Clue thứ tự |
| 103 | Locker | (9,0,6.8) | Nhập mã |

Bảng này là tọa độ trong generator, không phải cơ chế ép các object về đó mỗi frame. Nếu designer đã move object và Save Scene, tọa độ scene mới là tọa độ chạy thật.

## 11. Build Windows đọc scene nào?

<!-- source-snippet:builder-build -->
[Trích source: CampusBuilder.cs, dòng 229–247](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Editor/CampusBuilder.cs:229)

```csharp
public static void BuildWindows()
{
    if (EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) throw new InvalidOperationException("Wait for current compilation/build to finish.");
    PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
    PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
    Directory.CreateDirectory("Builds/Windows");
    // Pipeline's preprocessor also reads this flag for custom scripted builds.
    var previousDevelopment = EditorUserBuildSettings.development;
    UnityEditor.Build.Reporting.BuildReport report;
    try
    {
        EditorUserBuildSettings.development = true;
        report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/Windows/HelmetHustle.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
    }
    finally { EditorUserBuildSettings.development = previousDevelopment; }
    Directory.CreateDirectory("Docs/MVP");
    File.WriteAllText("Docs/MVP/build-result.txt", report.summary.result + "\nErrors: " + report.summary.totalErrors + "\nWarnings: " + report.summary.totalWarnings);
    if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new InvalidOperationException("Windows build failed. See build-result.txt and Editor log.");
}
```

Menu **Helmet Hustle → Build Windows MVP** build đúng CampusLevel1 thành Windows64 Development, D3D11 và ghi build-result.txt. Các sample scenes có thể còn trong Editor Build Settings, nhưng helper BuildWindows truyền mảng chỉ chứaScenePath.

`EditorUserBuildSettings.development` được bật tạm trong try/finally để Pipeline build processor nhận đúng Development build, rồi trả giá trị cũ. Việc có runtime inspector trong exe còn phụ thuộc setting Pipeline lúc build. Project hiện tắt inspector cho build tiếp theo; bản QA đã build trước đó vẫn chứa inspector loopback dùng trong smoke test.

Build tạo exe, thư mục Data và MonoBleedingEdge đi kèm. Chuyển/chia sẻ bản chạy phải giữ cả thư mục output. Những `Docs/MVP/*.json` là artifact kiểm chứng, không phải input gameplay trong Player.

## 12. Dependencies hiện tại lấy từ đâu?

Đối chiếu [ProjectVersion.txt](C:/Users/tungq/HelmetHustle/ProjectSettings/ProjectVersion.txt) và [manifest.json](C:/Users/tungq/HelmetHustle/Packages/manifest.json): Unity6000.6.6f1, NGO2.13.3, Services Multiplayer2.3.3, Input System1.20.0, URP17.6.0, Cinemachine6.6.0, AI Navigation2.0.16, Test Framework1.8.0, Pipeline0.8.0-exp.1. Đây là phiên bản project đang khai báo, không phải đề nghị nâng cấp.

AI Navigation dùng cho NavMeshSurface/bake và guard; Pipeline dùng công cụ Editor/QA; Test Framework dùng NUnit. Không coi Pipeline là hệ gameplay hoặc thư viện AI NPC. PackageCache là code package đã resolve, không phải nơi ưu tiên viết thay đổi gameplay vì Unity có thể thay cache khi resolve lại.
