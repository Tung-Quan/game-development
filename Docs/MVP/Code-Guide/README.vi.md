# Đọc code Helmet Hustle từ đâu?

> **Lưu ý (15/11/2026):** mã v1.1 đã bị xóa khỏi dự án: `MatchModel.cs`, `MatchModelTests.cs`, `LockerDoor.cs` và `CampusBuilder.cs`. Các đoạn bên dưới nhắc tới những file này chỉ còn giá trị tham khảo lịch sử. Luật hiện tại nằm trong `Gdd33RoundModel.cs`; lệnh build Windows nằm trong `Editor/WindowsBuild.cs`.

Tài liệu được đối chiếu trực tiếp với source ngày **19/10/2026** tại `C:\Users\tungq\HelmetHustle`. Đây là project Multiplayer Third-person Gameplay đã triển khai MVP; project FPS cũ `C:\Users\tungq\My project` không phải nơi sửa gameplay hiện tại.

Mục tiêu của bộ docs: biết **phần nào đã viết, file nào chịu trách nhiệm, dữ liệu đi qua đâu và cần sửa chỗ nào để đổi hành vi**. Những khối C#/UXML/USS ghi “trích source” là mã lấy từ file hiện tại, chỉ bỏ khoảng thụt đầu dòng chung; ví dụ tính toán và phương án mở rộng được ghi riêng. Một số khối chỉ trích một phần hàm để đọc, không phải file hoàn chỉnh để copy đè lên source.

## 1. Thứ tự đọc đề nghị

| Bước | Đọc gì | Câu hỏi cần trả lời |
|---|---|---|
| 1 | Trang này | Phần nào viết mới, phần nào lấy từ template? |
| 2 | [01 — Luật chơi và luồng dữ liệu](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/01-RULES-AND-DATA.vi.md) | Bấm E thì ai kiểm tra, đồ thuộc về ai, điểm thay đổi lúc nào? |
| 3 | [02 — Player, kết nối, NPC, UI và scene](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/02-SYSTEMS.vi.md) | Component nào chạy ở host/client và tạo thứ nhìn thấy trên màn hình? |
| 4 | [03 — Đổi thông số, mở rộng và tìm lỗi](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/03-TUNING-AND-DEBUG.vi.md) | Đổi tốc độ, luật chôm, guard, map hoặc thêm objective ở đâu? |
| 5 | [Bằng chứng kiểm thử](C:/Users/tungq/HelmetHustle/Docs/MVP/VALIDATION.md) | Điều gì đã thực thi, điều gì mới có code? |

Lần đọc source đầu tiên nên theo chuỗi ngắn: `HustleConfig → MatchModel.TryPickup → HustleMatch.InteractRpc → HustleMatch.Publish/SendPrivate → HustleUI.Update`. Sau đó mới đọc toàn bộ `Update`, NPC và phần tạo scene.

## 2. Game được ghép từ những lớp nào?

```mermaid
flowchart TD
    U[Người chơi: bàn phím / chuột] --> P[HustlePlayer: chọn mục tiêu, gửi yêu cầu]
    P --> R[HustleMatch trên host: kiểm tra RPC / vị trí / tầm nhìn]
    R --> D[MatchModel: luật sở hữu, thời gian, điểm]
    G[CampusGuard trên host] --> R
    D --> R
    R --> W[NetworkVariables + WorldSlot: dữ liệu chung]
    R --> V[PrivateRpc: túi đồ và journal từng người]
    W --> C[CampusInteractable / LockerDoor / CampusWeather]
    V --> UI[HustleUI: HUD, journal, kết quả]
    UI --> L[RewardLedger: receipt cục bộ]
```

Đọc sơ đồ theo một hành động cụ thể: bạn bấm E trước helmet; `HustlePlayer` gửi ID; host kiểm tra; `MatchModel` đổi người giữ; `Publish` thông báo đồ đã biến khỏi bãi; `SendPrivate` thông báo túi của bạn có helmet; UI hiển thị 100 điểm tạm tính. UI không tự quyết định bạn đã nhặt được đồ.

| Lớp/thư mục | Trách nhiệm | Không nên đặt ở đây |
|---|---|---|
| `Domain` | Luật C# thuần: đồ thuộc ai, đủ objective chưa, hết giờ chưa, receipt | Raycast, camera, `GameObject`, màu giao diện |
| `Runtime` | Nối luật với Unity, Netcode, input, UI, NPC, thời tiết | Tạo lại scene/prefab trong lúc người chơi đang chạy trận |
| `Editor` | Công cụ tạo asset ban đầu và build Windows | Logic quyết định ai thắng trong trận |
| `UI` | Cấu trúc UXML, kiểu dáng USS | Tự cộng điểm hoặc đổi quyền sở hữu item |
| `Tests/Editor` | Kiểm tra quy tắc và lưu thưởng bằng NUnit | Thay thế kiểm tra mạng/đồ họa trên thiết bị thật |

## 3. Phần đã viết mới

Các đường dẫn dưới đây đều nằm trong `Assets/HelmetHustle`. Có **15 file C#**, 2 file UI và 4 assembly definition trong phần MVP này.

| File | Điều khiển gì? | Hàm/kiểu nên đọc trước |
|---|---|---|
| [Domain/MatchModel.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:79) | Enum loại đồ/trạng thái; cấu trúc objective/item/player/result; puzzle; toàn bộ luật trận | `TryPickup`, `TrySteal`, `Score`, `Advance`, `RemovePlayer` |
| [Domain/RewardLedger.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/RewardLedger.cs:12) | File receipt thưởng cục bộ, chống cộng lặp cùng match/profile | `Credit`, `Read`, `Balance` |
| [Runtime/HustleConfig.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConfig.cs:6) | Định nghĩa các thông số được chỉnh trong Inspector | Các field `roundSeconds`, `stealSeconds`… |
| [Runtime/HustleMatch.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:11) | Bộ điều phối host: nhận RPC, kiểm tra không gian, cập nhật Model, đồng bộ | `OnNetworkSpawn`, `InteractRpc`, `Update`, `Publish` |
| [Runtime/HustlePlayer.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:11) | Phím E/G/Tab/Esc/Ctrl, mục tiêu trước camera, thanh chôm, khóa input, respawn | `Update`, `FindTarget`, `ReturnToSpawn` |
| [Runtime/HustleConnection.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConnection.cs:14) | Profile, Solo/host/join IP, tạo/join phòng bằng code, rời trận | `Awake`, `StartLocal`, `Approve`, `Leave` |
| [Runtime/MatchMessages.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/MatchMessages.cs:6) | Hình dạng dữ liệu gửi qua mạng và JSON | `WorldSlot`, `PrivateState`, `ResultTable` |
| [Runtime/CampusInteractable.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusInteractable.cs:7) | Dữ liệu trạm tương tác và bật/tắt phần nhìn thấy | `id`, `interaction`, `Apply` |
| [Runtime/LockerDoor.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/LockerDoor.cs:5) | Cửa vật lý đi lên khi trạng thái locker mở | `Update` |
| [Runtime/CampusGuard.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:11) | NPC patrol/nghi ngờ/đuổi/tìm kiếm/bắt | `CanSee`, `Scan`, `Update` |
| [Runtime/CampusWeather.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusWeather.cs:5) | Ánh sáng, fog, particle và âm thanh theo thời tiết host chọn | `Update` |
| [Runtime/HustleUI.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleUI.cs:14) | Nút menu, lobby, HUD, journal, nhập mã, kết quả và gọi lưu thưởng | `OnEnable`, `Update`, `RenderResults` |
| [Editor/CampusBuilder.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Editor/CampusBuilder.cs:21) | Tạo scene/prefab/map ban đầu; build Windows | `Create`, `MakePlayer`, `Station`, `BuildWindows` |
| [Tests/Editor/MatchModelTests.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Tests/Editor/MatchModelTests.cs:7) | 12 test luật trận/puzzle | Đọc từng tên `[Test]` như một yêu cầu thiết kế |
| [Tests/Editor/RewardLedgerTests.cs](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Tests/Editor/RewardLedgerTests.cs:8) | 2 test lưu thưởng/chống cộng lặp | `RestartAndReplayCannotCreditTwice` |
| [UI/Hustle.uxml](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uxml:1) | Panel, label, text field, button; các `name` để C# tìm | `menuPanel`, `hud`, `resultsPanel` |
| [UI/Hustle.uss](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uss:1) | Màu, kích cỡ, vị trí, class `hidden` | `.card`, `.timer`, `.inventory`, `.hidden` |

### Asset đã tạo cho phần code này

| Asset | Vai trò | Sửa khi nào? |
|---|---|---|
| [CampusLevel1.unity](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Scenes/CampusLevel1.unity) | Map đang chơi; chứa các GameObject và reference thật | Đặt/move vật phẩm, tường, guard, waypoint |
| [HustlePlayer.prefab](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Prefabs/HustlePlayer.prefab) | Bản player riêng được tạo từ CorePlayer | Component, model, collider và reference camera |
| [HustleFirstPerson.prefab](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Prefabs/HustleFirstPerson.prefab) | Camera mode góc nhìn thứ nhất | Lens/FOV và chế độ bám player |
| [MvpRoundConfig.asset](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Settings/MvpRoundConfig.asset) | Giá trị cấu hình đã lưu, hiện được scene tham chiếu | Balance trận, thời gian, khoảng cách |
| [HustleNetworkPrefabs.asset](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Settings/HustleNetworkPrefabs.asset) | Registry chỉ chứa player MVP | Thêm prefab spawn động qua mạng |
| [CampusNavMesh.asset](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Settings/CampusNavMesh.asset) | Dữ liệu đường đi đã bake | Bake lại khi đổi hình học đi lại |
| [HustlePanelSettings.asset](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Settings/HustlePanelSettings.asset) | Cách UI scale theo màn hình | Reference resolution/theme |
| [Materials](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Materials) | Vật liệu blockout URP Simple Lit, vật liệu mưa | Đổi diện mạo prototype |

`CampusBuilder` là công thức tạo những asset này lần đầu. **Khi game chạy, scene và prefab đã lưu mới được nạp.** Không có bước tự gọi lại `CampusBuilder.Create` mỗi lần Play.

## 4. Phần dùng lại từ Unity template

| Source gốc | Được dùng thế nào trong MVP? |
|---|---|
| [CorePlayerManager.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CorePlayerManager.cs:11) | Ghép input, movement, stats, camera và addon; gọi `HustlePlayer.Initialize` |
| [CoreInputHandler.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CoreInputHandler.cs:11) | Input System cho Move/Look/Sprint, phát GameEvent |
| [CoreMovement.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CoreMovement.cs:16) | Motor kế thừa NetworkTransform, gravity, rotation và CharacterController |
| [WalkAbility.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/WalkAbility.cs:62) | Chuyển input thành vận tốc đi/chạy dựa trên `moveSpeed`/`sprintSpeed` |
| [CoreCameraController.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CoreCameraController.cs:13) | Quản lý camera mode, look input và sensitivity |
| [CoreCameraMode.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CoreCameraMode.cs:11) | Kết nối Cinemachine camera với target và cách xoay player |
| [CoreStatsHandler.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CoreStatsHandler.cs:14) | Stats/stamina có sẵn; không phải hệ tính objective |
| [CoreDirector.cs](C:/Users/tungq/HelmetHustle/Assets/Core/Scripts/Runtime/Components/CoreDirector.cs:7) | Dịch vụ chung/audio của template; scene gán sound prefab và mixer |
| [GameplayInputSystem_Actions.inputactions](C:/Users/tungq/HelmetHustle/Assets/Core/Settings/GameplayInputSystem_Actions.inputactions) | Asset binding phím movement/look/sprint |

MVP không viết lại motor. Phím tương tác riêng lại đang đọc trực tiếp `Keyboard.current` trong `HustlePlayer`; vì vậy hiện có **hai đường input**, được giải thích ở chương 02. Chỉ đổi Input Actions chưa đủ để đổi phím E của MVP.

Prefab player mới bỏ `CoreHUD`, UIDocument HUD cũ, `InteractionAddon`, `JumpAbility`, `DoubleJumpAddon` trên **bản sao player**. Các file template vẫn giữ nguyên. Scene MVP dùng `Unity.Netcode.NetworkManager` chuẩn; không dùng wrapper `GameNetworkManager` của template vì xung đột khởi tạo đã thấy trên bản Windows.

## 5. Những hệ thống có tới đâu?

| Hệ thống | Đã có trong source | Giới hạn hiện tại |
|---|---|---|
| Vòng chơi | Waiting → Playing → Results, deadline cố định, hoàn thành sớm vẫn tiếp tục | Host rời chưa có chuyển host; `Aborted` có trong Domain nhưng nhánh mất host thực tế hiện đưa về UI lỗi |
| PvP | Nhặt/chôm, kiểm tra phía sau, tầm nhìn, giữ phím, revision, ownership | Movement do owner điều khiển; chưa phải hệ chống gian lận vị trí |
| Objectives | Helmet/raincoat/mirror, điểm theo món đang giữ, đồ trùng không cộng thêm | Chưa có kho objective ScriptableObject mở rộng hoặc điểm riêng từng loại trong Runtime |
| Puzzle | Ba clue tạo từ cùng đáp án locker; journal riêng | Một mẫu puzzle trực tiếp, chưa có bộ sinh puzzle tổng quát |
| NPC | NavMesh + FSM + khoảng cách/FOV/LOS + last-seen | Chưa dùng ML; cân bằng/chase/search cần playtest thêm |
| Hội thoại | Attendant trả fact đã định nghĩa, dùng được offline | Chưa có ô chat tự do, LLM, RAG hay API AI |
| Multiplayer | Solo dùng local host; host/join IP; API tạo/join session bằng code | Đã có bằng chứng hai tiến trình localhost; internet/đủ bốn máy chưa xác nhận |
| Thưởng | Receipt file theo match/profile, ghi atomically, từ chối ledger lỗi | Profile và file là cục bộ, chưa có tài khoản/economy backend |
| Nội dung | Một map blockout, item hình khối, audio mưa sinh bằng code | Chưa có art/audio hoàn chỉnh, Level 2, shop, cosmetic, reflection puzzle |

## 6. Các khái niệm cần biết khi đọc

| Từ trong code | Nghĩa trong project |
|---|---|
| `MonoBehaviour` | Component Unity thông thường; `Awake/OnEnable/Update` do Unity gọi |
| `NetworkBehaviour` | Component có vòng đời spawn/despawn của Netcode; `Awake` chưa đồng nghĩa đã vào mạng |
| `IsServer` | Instance đang có quyền xử lý Model/NPC; trong local host, cùng tiến trình cũng là client |
| `IsOwner` | Player object thuộc người đang điều khiển trên máy này |
| `Rpc(SendTo.Server)` | Client gửi yêu cầu lên host; host lấy ID thật từ `SenderClientId` |
| `NetworkVariable` | Trạng thái được đồng bộ; MVP dùng cho phase/deadline/weather/locker |
| `ScriptableObject` | Kiểu asset dữ liệu; `HustleConfig.cs` là định nghĩa, `.asset` giữ giá trị đã lưu |
| `Revision` | Số phiên bản item, tăng mỗi lần đổi chủ/trả về; chặn thao tác dựa trên state cũ |
| `Deadline` | Mốc kết thúc theo đồng hồ server; không phải số giây bị trừ bởi UI |
| `LocalState` | Bản dữ liệu cá nhân đã nhận từ host, dùng để vẽ UI |

Các `.asmdef` chia assembly: [Domain](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/HelmetHustle.Domain.asmdef) không tham chiếu Unity; [Runtime](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HelmetHustle.Runtime.asmdef) nối Domain/Core/Netcode/Input/Services; [Editor](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Editor/HelmetHustle.Editor.asmdef) chỉ chạy trong Editor; [Tests](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Tests/Editor/HelmetHustle.Tests.asmdef) tham chiếu Domain và NUnit TestAssemblies.

## 7. Kết quả chạy đã lưu và phạm vi lượt viết docs

Lượt triển khai trước lưu **14/14 EditMode tests**, **9/9 kiểm tra host/client localhost**, Solo timeout thật, guard bắt người và mưa. Build Windows lưu kết quả **0 lỗi, 1 cảnh báo shader TMP**. Đây là kết quả trong [VALIDATION.md](C:/Users/tungq/HelmetHustle/Docs/MVP/VALIDATION.md), không phải một lần chạy test mới khi viết bộ docs này.

Lượt viết docs chỉ đọc source/asset và thêm tài liệu. Các trích đoạn có đường dẫn và dòng để mở đúng nơi. Khi source thay đổi về sau, line number và bản trích trong docs có thể cần cập nhật; ưu tiên file source hiện tại. [DOC-CHECK.json](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/DOC-CHECK.json) ghi kiểm tra links/snippets và so sánh hash để xác nhận lượt này không đổi code/asset gameplay.
