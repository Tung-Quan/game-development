# 03 — Muốn đổi gì thì sửa ở đâu?

[Về mục lục](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/README.vi.md) · [Luật và dữ liệu](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/01-RULES-AND-DATA.vi.md) · [Các hệ thống Unity](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/02-SYSTEMS.vi.md)

## 1. Quy tắc đầu tiên: phân biệt source, asset và runtime

| Bạn sửa | Hiệu lực |
|---|---|
| Giá trị `=180` trong `HustleConfig.cs` | Default khi tạo instance/asset mới; không tự đổi180 đã serialize trong asset cũ |
| Field trong Inspector của `MvpRoundConfig.asset` | Đổi dữ liệu của asset mà scene đang tham chiếu; lưu khi không ở Play Mode |
| Field trong Inspector lúc Play | Có thể chỉ là thử tạm; phải xác định đang sửa scene instance hay asset; đừng coi việc thoát Play là cách lưu thay đổi |
| `CampusBuilder.Create/MakePlayer` | Công thức tạo mới; scene/prefab hiện có không được tái tạo tự động |
| Scene/Prefab Editor → Save | Thay vị trí/component/reference hiện có thật sự được nạp ở lần Play/build sau |
| Source C# trong Runtime/Domain | Unity cần compile lại; exe đã build không tự cập nhật |
| UXML/USS | Editor refresh asset UI; bản exe cũ vẫn giữ UI của lần build cũ |

Mặc định nên dừng Play, sửa asset hoặc source, chờ compile xong, thử lại rồi build. Không sửa trực tiếp YAML scene/prefab hoặc thay `.meta` để đổi giá trị Inspector. Nếu chỉnh cả host/client, dùng cùng phiên bản build/config: `HustleConfig` **không được tự replicate toàn bộ qua mạng**. Deadline/weather/results có state mạng riêng, nhưng điểm/hint/thanh tiến độ của UI vẫn đọc config asset cục bộ.

## 2. Các thông số đã đưa ra Inspector

Định nghĩa kiểu dữ liệu:

<!-- source-snippet:config-fields -->
[Trích source: HustleConfig.cs, dòng 6–19](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConfig.cs:6)

```csharp
public sealed class HustleConfig : ScriptableObject
{
    [Min(20)] public float roundSeconds = 180;
    [Range(1, 8)] public int capacity = 4;
    [Min(0)] public int objectivePoints = 100;
    [Min(.2f)] public float interactionRange = 2.7f;
    [Min(.2f)] public float stealRange = 1.5f;
    [Min(.2f)] public float stealSeconds = 1.2f;
    [Min(0)] public float captureSeconds = 4;
    [Min(0)] public float spawnProtectionSeconds = 3;
    [Range(0, 1)] public float rainChance = .5f;
    [Min(1)] public float guardViewRange = 12;
    [Range(10, 170)] public float guardFov = 100;
}
```

Các giá trị dưới đây đã đối chiếu với [MvpRoundConfig.asset](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Settings/MvpRoundConfig.asset), không chỉ đọc initializer trong C#.

| Field | Giá trị đang lưu | Điều chỉnh gì? | Nơi đọc / lưu ý |
|---|---:|---|---|
| `roundSeconds` | 180s | Thời lượng trận | `StartRoundRpc → Model.Start`; chốt deadline lúc Start |
| `capacity` | 4 món | Sức chứa túi | Model nhận khi khởi tạo; Runtime/UI cũng đọc config; không đổi giữa trận |
| `objectivePoints` | 100 | Điểm mỗi category | Model tạo rule lúc network-spawn; UI đọc config; không phải điểm mỗi lần nhặt |
| `interactionRange` | 2.7m | Host cho nhặt/đọc/nhập mã xa đến đâu | `InReach`; camera còn có raycast3.1m riêng |
| `stealRange` | 1.5m | Khoảng cách ngang để chôm | `ValidSteal`; góc và LOS vẫn phải đạt |
| `stealSeconds` | 1.2s | Thời gian phải giữ điều kiện chôm | Host Update + thanh progress của owner |
| `captureSeconds` | 4s | Thời gian stun khi bị bắt | Model.CanAct và player input |
| `spawnProtectionSeconds` | 3s | Chống bị chôm/guard ngay khi vào hoặc sau stun | Registration và Capture; không cấm pickup sau hết stun |
| `rainChance` | 0.5 | Xác suất chọn Rainy | Chọn khi match network-spawn, không mỗi lần Start/frame |
| `guardViewRange` | 12m | Tầm nhìn logic của guard | `CampusGuard.CanSee` |
| `guardFov` | 100° | Toàn góc nhìn guard | CanSee dùng cos(FOV/2), không phải ±100° |

`[Min]`/`[Range]` là ràng buộc Inspector, không thay thế validation server cho dữ liệu tùy ý. Ví dụ capacity cho kéo1..8 nhưng số player tối đa vẫn4. Hai giới hạn này không cùng khái niệm.

### Ví dụ thử balance, chưa phải thay đổi đã áp dụng

Muốn trận ngắn120s và chôm chậm1.8s: chọn MvpRoundConfig trong Project → Inspector đổi `roundSeconds=120`, `stealSeconds=1.8` → Save → bắt đầu một host mới. Kiểm tra timer ban đầu02:00 và theft chỉ thành công sau1.8s liên tục. Đổi `roundSeconds` sau Start không làm deadline hiện tại đổi theo.

## 3. Các thông số vẫn hardcode trong source

| Muốn đổi | Mở đúng chỗ | Giá trị đang có | Điều cần phối hợp |
|---|---|---|---|
| Tốc độ đi/chạy/Ctrl | [HustlePlayer.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:57) | 3.6 / 6 / 1.6 | Gán mỗi frame, prefab không thắng được dòng này |
| Sensitivity mouse khi đang chơi | [HustlePlayer.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:56) | 0.08 | Khi không canMove thì0; giữ nhánh khóa input |
| Camera FOV | [HustleFirstPerson.prefab](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Prefabs/HustleFirstPerson.prefab) | Generator đặt75° | Sửa Lens của camera đang được CoreCameraController tham chiếu |
| Chiều cao camera/collider | [HustlePlayer.prefab](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Prefabs/HustlePlayer.prefab) | root camera1.55m; controller height1.8m, center0.9m | Eye host1.45m là code riêng |
| Phím E/G/Tab/Esc/Ctrl | [HustlePlayer.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:50) | Truy cập Keyboard trực tiếp | Sửa text hướng dẫn UXML nếu đổi phím |
| WASD/look/sprint binding | [Input Actions](C:/Users/tungq/HelmetHustle/Assets/Core/Settings/GameplayInputSystem_Actions.inputactions) | Binding template | Sửa bằng Input Actions Editor; không chỉ sửa generated wrapper |
| Raycast chọn đồ | [HustlePlayer.FindTarget](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:97) | 3.1m | Chỉnh cùng interactionRange/stealRange nếu tăng tầm |
| Spawn | [HustlePlayer.SpawnPoint](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:25) | x=-13+(id%4)×2.2, y0.15, z=-13 | Approval, owner spawn và respawn đều dùng hàm này |
| Góc chôm | [HustleMatch.ValidSteal](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:169) | Dot nạn nhân<-0.5, actor>0.5 | Đổi thông báo hướng dẫn nếu đổi yêu cầu đứng sau |
| Heartbeat chôm | [HustlePlayer.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:82) và [HustleMatch.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:75) | Gửi0.1s, timeout0.5s | Tuning theo latency; đừng giảm timeout thấp hơn chu kỳ gửi |
| Throttle thao tác | [HustleMatch.Throttle](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:91) | 0.12s; unlock0.5s | Test tự động gửi liên tiếp có thể bị chặn đúng luật |
| Cổng local | [StartLocal/JoinLocal](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConnection.cs:56) | 7777 | Đổi cả host và client, cùng text status |
| Tối đa player | [Approve](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleConnection.cs:46) + [AddPlayer](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:109) + CreateOnline + UI | 4 | Không có một `maxPlayers` config dùng chung |
| Tốc độ guard | [CampusGuard.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:43) | Patrol2.3, suspicious2.5, chase5, search3.5 | So với walk/sprint để tune khả năng thoát |
| Tầm bắt guard | [CampusGuard.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:60) | <1.25m + LOS | Không phải guardViewRange |
| Scan/nghi ngờ | [CampusGuard.Scan](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:85) | Scan0.12s, tăng0.12, giảm0.045, chase0.99 | Thời gian suspicion phụ thuộc cả bước tăng và chu kỳ scan |
| Bằng chứng trộm | [CampusGuard.Witness](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:37) | 10s | Chỉ ghi nếu CanSee lúc Witness được gọi |
| Vùng cấm | [CampusGuard.Scan](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:95) | x>6 && z>3 | Mesh màu cam không định nghĩa biên logic |
| Tìm kiếm/mục tiêu path | [CampusGuard.Move/Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusGuard.cs:107) | Path0.25s; Search3 hoặc4s | Cần test tường/che khuất, không chỉ sân trống |
| Mở cửa | [LockerDoor.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/LockerDoor.cs:13) | Lên3.2m, tốc độ4 | Giữ collider/obstacle hoạt động đúng |
| Fog/ánh sáng/âm lượng mưa | [CampusWeather.Update](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/CampusWeather.cs:12) | Fog0.012, ambience0.28 | Không tự đổi logic CanSee hoặc movement |
| Mật độ/hình dạng rain | Scene child Rain / [generator](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Editor/CampusBuilder.cs:121) | Generator650 hạt/s, lifetime1.8s, max1800 | Sửa ParticleSystem đã lưu trong scene để có hiệu lực |
| Text UI, độ rộng/card/màu | [UXML](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uxml), [USS](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uss), HustleUI | Card650px, font trong USS | Text động không nằm hết trong UXML |

## 4. Thực hành đổi player và UI

### Đổi tốc độ mà không bị ghi đè

Đây là các dòng source hiện tại:

<!-- source-snippet:player-speed -->
[Trích source: HustlePlayer.cs, dòng 57–58](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustlePlayer.cs:57)

```csharp
core.CoreMovement.moveSpeed = keyboard.leftCtrlKey.isPressed ? 1.6f : 3.6f;
core.CoreMovement.sprintSpeed = keyboard.leftCtrlKey.isPressed ? 1.6f : 6;
```

Muốn walk4.2 thì sửa số3.6 trong Runtime này, hoặc thiết kế thêm field config và thay nơi đọc; **chưa có field walkSpeed trong HustleConfig hiện tại**. Không chỉ đổi field moveSpeed trong prefab rồi kết luận game đã đổi. Sau chỉnh, thử cả Ctrl, sprint, menu mở, bị stun và capture respawn.

### Đổi E sang F

Tìm toàn bộ `keyboard.eKey` trong HustlePlayer, gồm nhấn bắt đầu và đang giữ. Đổi một chỗ sẽ làm pickup và channel chôm dùng hai phím không thống nhất. Sửa `[E]`/`[HOLD E]` của prompt và label hướng dẫn trong UXML. Nếu chuyển sang action rebindable, cần bổ sung action/handler cho tương tác; hiện chưa có đường đó trong MVP.

### Đổi màu/kích thước HUD

<!-- source-snippet:ui-style -->
[Trích source: Hustle.uss, dòng 1–7](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/UI/Hustle.uss:1)

```css
:root { --ink: #ebeee5; --muted: #aab9ad; --panel: rgba(15, 31, 28, 0.96); --lime: #d3ef7d; }
.screen { flex-grow: 1; color: var(--ink); -unity-font-style: normal; font-size: 18px; }
.hidden { display: none; }
.overlay { position: absolute; left: 0; right: 0; top: 0; bottom: 0; align-items: center; justify-content: center; background-color: rgba(8, 19, 17, 0.75); }
.card { width: 650px; max-width: 92%; padding: 30px; background-color: var(--panel); border-top-width: 4px; border-top-color: var(--lime); border-radius: 8px; }
.eyebrow { color: var(--lime); font-size: 14px; letter-spacing: 2px; margin-bottom: 8px; }
.title { font-size: 46px; -unity-font-style: bold; margin-bottom: 8px; }
```

Đổi biến USS `--lime` ảnh hưởng nhiều thành phần cùng dùng nó. Chỉ muốn timer lớn hơn thì sửa `.timer`, không đổi font-size toàn `.screen`. Sửa panel structure trong UXML thì giữ các `name` C# đang query hoặc đổi đồng thời C#. Khi Việt hóa, kiểm tra font hiện dùng có glyph cần thiết và layout ở cả cửa sổ nhỏ; chưa có bộ font/fallback tiếng Việt được xác nhận trong lượt docs này.

## 5. Thực hành sửa map và thêm một item

### Di chuyển vật phẩm đã có

1. Mở CampusLevel1, dừng Play. Chọn object station gốc chứa CampusInteractable, không chỉ chọn mesh con.
2. Move station; giữ nguyên ID nếu đó vẫn là cùng món. Kiểm tra visual con/collider theo cùng root.
3. Save Scene. Nếu đổi đường đi/tường/storage, bake lại NavMeshSurface và lưu dữ liệu bake bằng Editor.
4. Chạy lại pickup/LOS, guard và đường đi tới đồ; build lại trước khi kiểm tra client exe.

Scene hiện có mới là nơi sửa. Tọa độ trong CampusBuilder chỉ cho biết layout khởi tạo và có thể cập nhật để công thức tạo mới phản ánh thiết kế sau này.

### Thêm một helmet cùng category

Không cần thêm enum. Tạo một station mới có collider/visual, `interaction=Item`, `itemKind=Helmet`, ID chưa dùng, cấu hình `needsLocker` nếu cần, rồi Save Scene trước khi vào host. `OnNetworkSpawn` quét station Item và đưa vào Model.

Đây là object scene, nên không cần thêm từng station vào NetworkPrefabsList; state của nó đi qua HustleMatch. Nếu chuyển sang spawn prefab động bằng Netcode thì phải thiết kế đăng ký prefab/spawn và đồng bộ registry; code hiện quét station lúc network-spawn, chưa có runtime add/remove station API.

### Thêm loại objective mới, ví dụ Gloves — đề xuất chưa áp dụng

Các điểm cần phối hợp:

| Bước | Nơi sửa | Vì sao? |
|---|---|---|
| 1 | `ItemKind` trong MatchModel.cs | Thêm category; giữ số của ba enum cũ vì inventory serialize kind bằng int |
| 2 | Station scene với `itemKind` mới, ID mới | Runtime chỉ có category mà không có món thì người chơi không thể hoàn thành |
| 3 | `HustleMatch.OnNetworkSpawn` | Hiện Enum.GetValues tự tạo objective cho mọi category với cùng100 điểm, Required1 |
| 4 | `HustleUI.Update` | Hiện cũng liệt kê mọi enum, `.Any` để tick; cần sửa nếu yêu cầu/số điểm riêng |
| 5 | Art, label, clue/gate liên quan | Primitive/model không tự đổi thành găng tay có thiết kế hoàn chỉnh |
| 6 | Tests + host/client build | Kiểm tra category mới, capacity, scoring và tính tương thích dữ liệu |

Ví dụ dưới là **phương án khai báo mới**, không phải source đang chạy:

```csharp
public enum ItemKind { Helmet = 0, Raincoat = 1, Mirror = 2, Gloves = 3 }
```

Nếu thêm một category mà vẫn chỉ có6 item cũ, Runtime sẽ sinh objective không thể hoàn thành. Nếu muốn điểm gloves200, không thể đạt chỉ bằng `objectivePoints=200` vì field đó sẽ đổi tất cả category. Cần nguồn rule riêng và UI đọc cùng rules đã đồng bộ.

## 6. Thực hành thay puzzle, guard và thời tiết

### Puzzle

Hiện mã là ba chữ số1..9, khớp trực tiếp theo Row/Slot/Hook. Đổi sang bốn chữ số cần sửa ít nhất: LockerPuzzle/Matches/facts, nguồn random khi tạo Model, `UnlockRpc` kiểm tra `Length`, UXML `max-length=3`, text “Three digits” và tests. Chỉ đổi `max-length` không đổi luật server.

Muốn bắt buộc đọc đủ clue trước khi unlock thì phải thêm điều kiện kiểm tra `journals[actor]`/fact ID ở host; hiện câu trả lời đúng đủ để mở. Muốn LLM trả thoại thì canonical facts và validation host vẫn cần tồn tại; hiện không có LLM client/backend để chỉ bật bằng một field.

### Guard

Đổi view range/FOV bằng config; đổi waypoint ở Transform và mảng `patrolPoints` trên guard; đổi tốc độ, suspicion và biên restricted trong code. Đổi mesh cam chỉ đổi hình. Nếu muốn vùng cấm theo trigger/polygon, đó là tính năng mới cần component và logic thay phần x/z hardcode.

Kiểm tra sau thay đổi: có thấy trực diện, có bị tường chặn, mất tầm nhìn có đi lastSeen thay vì bám vị trí mới, capture có trả đồ và bảo vệ spawn không. Không dùng việc agent có path làm bằng chứng FSM đã công bằng.

### Thời tiết

Muốn luôn mưa ở trận mới: config `rainChance=1`; muốn luôn nắng:0. Muốn mưa làm giảm guard range phải sửa logic CanSee hoặc thông số hiệu lực trên host; hiện CampusWeather chỉ dựng presentation. Thay audio mưa thật cần sửa chỗ đang sinh clip để nhận asset AudioClip; chỉ kéo clip vào AudioSource sẽ bị code gán clip sinh sẵn khi rain bắt đầu.

## 7. Đọc code theo triệu chứng khi debug

| Triệu chứng | Đọc/kiểm tra theo thứ tự |
|---|---|
| Bấm E không nhặt | HustlePlayer owner/canMove → raycast có đúng collider/station? → Available/id/revision → InteractRpc throttle → Model.CanAct → InReach/LOS → capacity/NeedsLocker |
| Nhắm được đồ nhưng host từ chối | Ray chọn3.1m khác host range2.7m; vị trí owner/host có lệch? Có collider rắn nằm giữa Eye và target? |
| Đồ biến mất nhưng túi không tăng | WorldSlot đã đổi; xem SendPrivate/RpcTarget/id → PrivateRpc → LocalState → HustleUI; UI không được tự thêm item |
| Chôm hủy liên tục | Đứng sau + actor hướng tới victim? cả hai hết bảo vệ? giữE và victim còn được nhắm? heartbeat0.1/timeout0.5? LOS? revision/chủ món còn đúng? |
| Đủ objectives rồi mà chưa end | Đây là luật hiện tại; chỉ deadline kết thúc. Xem Model.Advance, không thêm điều kiện end trong HUD |
| Nhặt hai helmet chỉ được100 | Score theo category; xem Required1 và Sum(rule.Points), không theo số lần nhặt |
| Client rời kéo theo thu hồi cả đồ đã bị chôm | Kiểm tra inventory theo holder hiện tại trong RemovePlayer; không dùng lịch sử ai nhặt ban đầu |
| Guard không chạy | IsServer/IsSpawned? phasePlaying? agent.isOnNavMesh? scene có Surface/data đúng agent type? đường đi bị tường/door carving chặn? |
| Guard nhìn xuyên đồ | Collider thật có tồn tại/bật không? HasLine bỏ trigger; mesh hiển thị không tự tạo collider; transform ignore có đúng root không? |
| Guard “không thấy” trong fog | Fog chỉ là visual; kiểm tra CanSee range/FOV/LOS, không suy từ mức sương trên màn hình |
| UI không phản hồi hoặc NullReference | UIDocument có đúng UXML/panel settings? `name` query có còn khớp? OnEnable đã gắn callback? |
| Sửa prefab speed không có tác dụng | HustlePlayer.Update ghi đè mỗi frame; xem bảng hardcode |
| Host mở nhưng client không vào | Cùng scene/build/package/prefab? IP/cổng/transport? đang Waiting và chưa đủ4? client đã load/register? |
| Online code không tạo/join được | Status/Services project setup; local localhost pass không chứng minh Services truy cập được |
| Bản exe lỗi nhưng Editor chạy | Xem log đã lọc lỗi và VALIDATION; scene MVP phải dùng NetworkManager chuẩn, transport/reference đầy đủ; đừng thay lại template GameNetworkManager |
| Reward cộng sai/lặp/mất | Results row theo LocalClientId → profile GUID → path ledger → matchId/playerId dedup → Credit exception; UI hiện không retry khi Credit lỗi |
| Leave rồi không mở trận mới | Leave shutdown → dọn director/sound pool/manager → reload; kiểm tra singleton cũ còn sống và tên scene |

Đặt breakpoint trên host ở `InteractRpc`, `ValidSteal`, `Model.TryPickup`, `Publish`, `SendPrivate`; trên client đặt ở `PrivateRpc`, `FindTarget`, `HustleUI.Update`. Chạy Solo thì host và owner cùng tiến trình nên có thể trông như “client cũng có Model”; cần remote client riêng để kiểm tra ranh giới đó.

## 8. Đọc và chạy kiểm thử nào khi thay đổi?

| Thay đổi | Kiểm tra phù hợp |
|---|---|
| Score, inventory, deadline, leave/capture rules | EditMode `HelmetHustle.Tests` và thêm/sửa test phản ánh luật đã chốt |
| RPC/theft/private delivery/connection lifecycle | Editor host + Windows client; [Run-LocalNetworkSmoke.ps1](C:/Users/tungq/HelmetHustle/Docs/MVP/Run-LocalNetworkSmoke.ps1) là kịch bản đã dùng |
| UI/style/camera | Play Mode, ảnh ở nhiều resolution, kiểm tra input/cursor/modal; tests Domain không xác nhận layout |
| Map/NavMesh/guard | Bake/reachability + Play Mode FOV/LOS/chase/search/capture, tường/locker và nhiều người |
| Thời tiết/audio | Kiểm tra sunny/rainy, hiệu ứng/audio và client cùng nhận Weather |
| Windows output | Compile xong rồi menu Build Windows MVP; chạy cả thư mục output mới |

Trong Unity có thể mở **Window → General → Test Runner**, chọn EditMode và chạy assembly `HelmetHustle.Tests` (12 luật +2 ledger). Tên/kết quả đã lưu trong [editmode-tests.json](C:/Users/tungq/HelmetHustle/Docs/MVP/editmode-tests.json). Đọc [network-smoke.json](C:/Users/tungq/HelmetHustle/Docs/MVP/network-smoke.json) để biết chính xác9 check mạng đã đo.

Script network cần sceneCampusLevel1 mở, Editor đã nhận Pipeline, và bản Windows QA có runtime inspector. Project hiện tắt inspector cho build sau; nếu build mới không có inspector, script sẽ không điều khiển được client — điều đó không tự chứng minh gameplay hỏng. Script dùng teleport/test timing để cô lập quy tắc; human playtest và test internet/bốn thiết bị vẫn là việc khác.

## 9. Bài tập đọc code từ nhỏ tới lớn

1. Theo dấu helmet10: source station → InteractRpc → TryPickup → WorldSlot/PrivateState → HUD.
2. Tự tính ví dụ A giữ hai helmet và mirror; B chôm một helmet. A còn200 vì vẫn còn helmet; B có100. Đối chiếu hàm Score.
3. Theo dấu t=deadline: CanAct gọi Advance trước; vì sao RPC bị từ chối và snapshot giữ nguyên sau leave?
4. Đọc ValidSteal rồi vẽ hướng hai người trên mặt phẳng x/z; đổi chỗ đứng xem điều kiện dot nào sai.
5. Đọc guard: fact duy nhất nó có là nhìn thấy và bằng chứng/zone; chỉ ra nơi cập nhật lastSeen.
6. Đọc Create và mở scene để tìm object được tạo; phân biệt dữ liệu đã serialize và dòng chỉ dùng lúc generator chạy.

Hoàn thành được sáu đường đi này là đã nắm các điểm nối quan trọng của MVP; khi sửa tính năng mới, xác định nó thay **luật**, **adapter host**, **input/UI** hay **asset** trước khi chọn file.
