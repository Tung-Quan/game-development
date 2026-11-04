# 01 — Luật chơi và đường đi của dữ liệu

[Về mục lục](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/README.vi.md) · [Hệ thống Unity](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/02-SYSTEMS.vi.md) · [Chỗ cần chỉnh](C:/Users/tungq/HelmetHustle/Docs/MVP/Code-Guide/03-TUNING-AND-DEBUG.vi.md)

## 1. Model khác component mạng ở đâu?

[MatchModel](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:79) biết một món đang do ai giữ và một người được hành động chưa; nó không biết người đó đứng đâu trong scene. [HustleMatch](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:11) biết vị trí/camera/Netcode, kiểm tra khoảng cách rồi mới gọi Model.

| Nguồn dữ liệu | Nơi giữ | Ví dụ |
|---|---|---|
| Luật và state gốc | `HustleMatch.Model`, chỉ tạo ở host | `Items[10].Holder`, `Puzzle`, `Players`, `Results` |
| State chung cần hiển thị | NetworkVariable/NetworkList | Phase, deadline, weather, locker, item còn tại trạm không |
| State cá nhân | Dictionary trên host → RPC gửi riêng | Inventory đầy đủ, journal, điểm tạm tính |
| Giao diện tạm thời | `HustleUI`, `HustlePlayer` trên máy người chơi | Panel đang mở, prompt trước camera, thanh tiến độ |

Các `ItemState` có `Id`, `Kind`, `NeedsLocker`, `Holder`, `Revision`. `Holder == null` nghĩa là item ở trạm gốc. Item không chứa tọa độ; tọa độ nằm trên `CampusInteractable` trong scene. Đây là lý do “trả đồ về chỗ cũ” hiện chỉ cần reset holder rồi bật lại visual tại trạm, không spawn vật thể rơi giữa đường.

## 2. Khởi tạo luật mỗi trận

Trong `HustleMatch.OnNetworkSpawn`, host quét tất cả `CampusInteractable` rồi tạo Model:

<!-- source-snippet:match-init -->
[Trích source: HustleMatch.cs, dòng 43–48](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:43)

```csharp
var rng = new System.Random(Guid.NewGuid().GetHashCode());
Model = new MatchModel(stations.Values.Where(s => s.interaction == InteractionKind.Item)
    .Select(s => new ItemState(s.id, s.itemKind, s.needsLocker)),
    Enum.GetValues(typeof(ItemKind)).Cast<ItemKind>().Select(k => new ObjectiveRule(k, 1, config.objectivePoints)),
    new LockerPuzzle(rng.Next(1, 10), rng.Next(1, 10), rng.Next(1, 10)), config.capacity);
Weather.Value = UnityEngine.Random.value < config.rainChance ? 1 : 0;
```

Đầu vào gồm các trạm loại Item, toàn bộ giá trị trong `ItemKind`, điểm chung từ config và ba chữ số random. Mỗi loại được yêu cầu **1 món**. Đầu ra là Model ở trạng thái Waiting. Client cũng biết các trạm trong scene nhưng không tạo Model chứa đáp án/ownership đầy đủ.

Weather được chọn một lần khi match object network-spawn, trước lúc host bấm Start. Nó không random lại mỗi frame và cũng không đổi nắng/mưa theo chu kỳ trong cùng trận.

## 3. Từ nút Start tới deadline

UI → `HustleConnection.StartRound` → `HustleMatch.StartRoundRpc` → `MatchModel.Start`. RPC chỉ cho sender là server bắt đầu; nó đợi mọi connected client có đăng ký trước.

<!-- source-snippet:model-start -->
[Trích source: MatchModel.cs, dòng 117–124](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:117)

```csharp
public bool Start(double now, double seconds)
{
    if (Phase != RoundPhase.Waiting || !players.Values.Any(p => p.Connected) || seconds <= 0 ||
        double.IsNaN(seconds) || double.IsInfinity(seconds)) return false;
    Deadline = now + seconds;
    Phase = RoundPhase.Playing;
    return true;
}
```

Ví dụ minh họa: `now = 10`, `seconds = 180` thì `Deadline = 190`. UI tính `Remaining = max(0, Deadline - ServerTime)`. Mở journal không làm deadline tăng. `roundSeconds` được đọc khi gọi Start, nên chỉnh thời lượng sau khi trận đã bắt đầu không tự dời deadline.

## 4. Bấm E để nhặt một helmet

```mermaid
sequenceDiagram
    participant P as HustlePlayer (owner)
    participant H as HustleMatch (host)
    participant M as MatchModel
    participant W as Các client: world state
    participant U as UI của actor
    P->>P: Raycast chọn station, đọc id/revision
    P->>H: InteractRpc(stationId, expectedRevision)
    H->>H: Sender, throttle, phase, range, LOS
    H->>M: TryPickup(actor, id, revision, Now)
    M-->>H: true / false
    H->>W: Publish: available=false, revision mới
    H->>U: PrivateRpc: inventory, score, facts
```

### Bước 1: owner tìm trạm, gửi yêu cầu

`HustlePlayer.FindTarget` raycast theo camera, bỏ qua collider của chính mình rồi lấy collider rắn đầu tiên. Vật cản sẽ chặn chọn đồ phía sau. Khi bấm E, player gửi `target.id` và `target.Revision`; nó không tự set holder hay cộng điểm.

### Bước 2: host kiểm tra bối cảnh Unity

<!-- source-snippet:match-interact-item -->
[Trích source: HustleMatch.cs, dòng 115–124](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:115)

```csharp
[Rpc(SendTo.Server)] public void InteractRpc(int stationId, int expectedRevision, RpcParams rpc = default)
{
    var actor = rpc.Receive.SenderClientId;
    if (!Throttle(actor) || !Model.CanAct(actor, Now) || !stations.TryGetValue(stationId, out var target) || !InReach(actor, target)) return;
    if (target.interaction == InteractionKind.Item)
    {
        if (Model.TryPickup(actor, stationId, expectedRevision, Now)) { WitnessTheft(actor); Feedback(actor, "Collected " + target.itemKind + "."); Publish(); }
        else Feedback(actor, target.needsLocker && !Model.LockerOpen ? "Unlock the raincoat locker first." : "Item changed, or your bag is full.");
        return;
    }
```

`actor` được lấy từ metadata RPC. `Throttle` mặc định chặn yêu cầu mới trong 0.12 giây. `InReach` kiểm tra khoảng cách giữa mắt player và điểm trạm cao 1m, đồng thời raycast line-of-sight. Chọn được bằng camera chưa bảo đảm host sẽ duyệt: khoảng cách/visibility ở host vẫn phải hợp lệ.

### Bước 3: Model kiểm tra luật sở hữu

<!-- source-snippet:model-pickup -->
[Trích source: MatchModel.cs, dòng 147–153](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:147)

```csharp
public bool TryPickup(ulong actor, int itemId, int revision, double now)
{
    if (!CanAct(actor, now) || !items.TryGetValue(itemId, out var item) || item.Holder.HasValue ||
        item.Revision != revision || (item.NeedsLocker && !LockerOpen) || Inventory(actor).Length >= Capacity) return false;
    item.Holder = actor; item.Revision++;
    return true;
}
```

Nếu sai một điều kiện, hàm trả false và không đổi holder/revision của item. Riêng `CanAct` có thể gọi `Advance` để chốt phase/kết quả nếu đã hết giờ. Nếu pickup được duyệt, holder đổi sang actor và revision tăng.

### Bước 4: chia dữ liệu công khai và riêng

<!-- source-snippet:match-private -->
[Trích source: HustleMatch.cs, dòng 234–241](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:234)

```csharp
void SendPrivate(ulong id)
{
    if (!NetworkManager.ConnectedClients.ContainsKey(id)) return;
    var state = new PrivateState { matchId = Model.MatchId, score = Model.Score(id),
        items = Model.Inventory(id).Select(i => new InventoryEntry { id = i.Id, kind = (int)i.Kind, revision = i.Revision }).ToArray(),
        facts = journals.TryGetValue(id, out var facts) ? facts.ToArray() : Array.Empty<string>() };
    PrivateRpc(JsonUtility.ToJson(state), RpcTarget.Single(id, RpcTargetUse.Temp));
}
```

`Publish` gửi `WorldSlot {id, revision, available}` cho mọi client; không gửi holder trong WorldSlot. Nó cũng cập nhật một `BagTag` công khai trên player để đối thủ biết loại món sẽ chôm. Inventory đầy đủ, facts và score đi qua `RpcTarget.Single(id, ...)`. `PrivateRpc` chỉ nhận sender là server rồi ghi `LocalState`.

Đây là cách phát dữ liệu trong luồng bình thường. Host luôn có Model và biết toàn bộ ownership; local profile không phải một cơ chế xác thực online.

## 5. Vì sao hai người cùng nhặt không tạo hai bản sao của một món?

Ví dụ minh họa với item 10:

| Thứ tự host xử lý | Holder trước | Revision trước | Yêu cầu | Kết quả |
|---|---|---|---|---|
| A gửi | null | 0 | A nhặt revision 0 | Được: holder A, revision 1 |
| B gửi sau | A | 1 | B nhặt revision 0 | Bị từ chối: món đã có chủ và revision cũ |
| A trả đồ | A | 1 | Drop đúng chủ | holder null, revision 2 |
| B gửi lại yêu cầu cũ | null | 2 | revision 0 | Vẫn bị từ chối |

Model được gọi tuần tự trên host; đây không phải hai thread ghi dictionary cùng lúc. Test `ConcurrentPickupHasExactlyOneWinner` kiểm tra invariant qua hai lệnh tuần tự cạnh tranh cùng món; nó không mô phỏng packet loss hay thread scheduling.

## 6. Giữ E để chôm đồ của người khác

Luồng dài hơn pickup vì cần duy trì điều kiện suốt thời gian chôm:

1. Owner nhấn E khi camera đang nhắm một player có `BagTag`: gửi `BeginStealRpc(victimId)`.
2. Host kiểm tra `ValidSteal`, lấy món đầu của inventory nạn nhân theo ID và lưu attempt gồm victim/item/revision/start/heartbeat.
3. Owner gửi `HoldStealRpc` mỗi 0.1 giây trong lúc còn giữ E và còn nhắm player.
4. Host `Update` kiểm tra lại mọi frame; heartbeat quá 0.5 giây, sai vị trí/LOS, item đổi revision/chủ hoặc hết giờ thì hủy.
5. Đủ `config.stealSeconds` mới gọi `Model.TrySteal`. Thành công thì đổi holder, tăng revision, báo hai người, cho guard chứng kiến nếu nhìn thấy và Publish.

### Điều kiện không gian thật sự

<!-- source-snippet:match-valid-steal -->
[Trích source: HustleMatch.cs, dòng 169–178](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:169)

```csharp
public bool ValidSteal(ulong actor, ulong victim)
{
    if (actor == victim || !Model.CanAct(actor, Now) || !Model.CanAct(victim, Now) || Model.Inventory(actor).Length >= config.capacity) return false;
    var a = Player(actor); var b = Player(victim);
    if (a == null || b == null || Now < a.ProtectedUntil.Value || Now < b.ProtectedUntil.Value) return false;
    var delta = a.transform.position - b.transform.position; delta.y = 0;
    return delta.sqrMagnitude <= config.stealRange * config.stealRange && delta.sqrMagnitude > .01f &&
        Vector3.Dot(b.transform.forward, delta.normalized) < -.5f && Vector3.Dot(a.transform.forward, -delta.normalized) > .5f &&
        HasLine(a.Eye, b.Eye, a.transform, b.transform);
}
```

Giải thích phần vector:

- `delta = actorPosition - victimPosition`, bỏ trục y: hướng từ nạn nhân tới kẻ chôm trên mặt đất.
- Dot với hướng nạn nhân `< -0.5`: actor nằm trong vùng phía sau nạn nhân, khoảng 60° quanh hướng ngược mặt nạn nhân.
- Dot với hướng actor `> 0.5`: actor hướng vào nạn nhân, trong khoảng 60° quanh hướng tới mục tiêu.
- Khoảng cách ngang không quá `stealRange` và lớn hơn 0.1m; LOS lại dùng hai điểm `Eye` trong không gian 3D.
- Cả hai không bị stun, actor còn chỗ trong túi, và cả hai đã hết bảo vệ spawn.

Hai ngưỡng góc này đang là hằng số trong code, không nằm trong `HustleConfig`.

### Thời gian giữ và điểm commit

<!-- source-snippet:match-steal-loop -->
[Trích source: HustleMatch.cs, dòng 66–85](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:66)

```csharp
void Update()
{
    if (!IsSpawned || !IsServer || Model == null) return;
    Model.Advance(Now);
    // RPC validation can resolve the model before Update; compare replicated state too.
    if (Phase.Value != Model.Phase) { foreach (var id in steals.Keys.ToArray()) EndSteal(id); Publish(); }
    foreach (var pair in steals.ToArray())
    {
        var attempt = pair.Value;
        if (Now - attempt.heartbeat > .5 || !ValidSteal(pair.Key, attempt.victim) ||
            !Model.Items.TryGetValue(attempt.item, out var item) || item.Holder != attempt.victim || item.Revision != attempt.revision)
        { EndSteal(pair.Key); Feedback(pair.Key, "Pickpocket cancelled."); continue; }
        if (Now - attempt.start < config.stealSeconds) continue;
        EndSteal(pair.Key);
        if (Model.TrySteal(pair.Key, attempt.victim, attempt.item, attempt.revision, Now))
        {
            WitnessTheft(pair.Key); Feedback(pair.Key, "Item stolen. Keep moving!"); Feedback(attempt.victim, "Someone stole from your bag!"); Publish();
        }
    }
}
```

Thanh tiến độ dùng `LocalStealing/LocalStealStart` do host xác nhận, không dùng đồng hồ owner để tự kết luận thành công. Khi món bị một người thứ ba chôm trước hoặc victim bị bắt, revision/ownership hoặc các attempt bị hủy sẽ ngăn lần chôm cũ hoàn tất.

`TrySteal` ở Domain **không kiểm tra góc/khoảng cách**. Đó là trách nhiệm của adapter Unity; đừng lấy một unit test Domain làm bằng chứng rằng tường hay hướng nhìn đã được kiểm tra.

## 7. Điểm objective thực sự được tính như thế nào?

<!-- source-snippet:model-score -->
[Trích source: MatchModel.cs, dòng 144–145](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:144)

```csharp
public ItemState[] Inventory(ulong player) => items.Values.Where(i => i.Holder == player).OrderBy(i => i.Id).ToArray();
public int Score(ulong player) => objectives.Where(o => Inventory(player).Count(i => i.Kind == o.Kind) >= o.Required).Sum(o => o.Points);
```

Với cấu hình Runtime hiện tại: mỗi category cần 1 món, mỗi category 100 điểm. Công thức tương đương:

`score(player) = 100 × số category có ít nhất 1 món trong inventory của player`.

| Đang giữ | Điểm tạm tính |
|---|---:|
| Helmet | 100 |
| Hai helmet | 100 |
| Helmet + mirror | 200 |
| Helmet + raincoat + mirror | 300 |
| Bộ ba nhưng mất raincoat | 200 |

Không có điểm cộng dồn mỗi lần nhặt/chôm. Progress và điểm được tính lại theo possession. Đồ trùng không tăng điểm nhưng vẫn chiếm chỗ trong túi và có thể làm người khác thiếu đồ. Trả/chôm qua lại một món không tự tạo thêm reward.

Phím G đi qua `DropRpc → MatchModel.Drop → Reset`, trả món về trạm gốc và tăng revision; không tạo đồ rơi tại chân player. Hiện `Inventory` sắp theo item ID và G chọn `LocalState.items.Last()`, nên món được trả là món có ID lớn nhất trong túi, không bảo đảm là món vừa nhặt gần nhất. Chưa có UI chọn món để trả hoặc lịch sử thứ tự pickup.

Domain hỗ trợ `ObjectiveRule.Required` và `Points` riêng từng rule; Runtime hiện vẫn tạo tất cả rule với Required=1, Points chung. UI cũng chỉ đánh dấu `.Any(...)`. Nếu muốn “2 helmet mới đủ” hoặc điểm riêng từng loại, cần sửa cả tạo rule lẫn UI, không chỉ sửa Domain.

## 8. Puzzle locker và journal

<!-- source-snippet:puzzle-facts -->
[Trích source: MatchModel.cs, dòng 63–66](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:63)

```csharp
public bool Matches(string attempt) => attempt == $"{Row}{Slot}{Hook}";
public string TicketFact => $"Parking ticket: ROW {Row}, SLOT {Slot}.";
public string AttendantFact => $"Attendant: the raincoat is on HOOK {Hook}.";
public const string OrderFact = "Locker sign: code order is ROW, SLOT, HOOK.";
```

Ví dụ minh họa: `Row=4, Slot=2, Hook=7` tạo ticket “ROW 4, SLOT 2”, attendant “HOOK 7”, sign “ROW, SLOT, HOOK”, nên code là `427`. `CountSolutions` chỉ duyệt các chữ số và kiểm tra đúng bộ ba đã có; nó không phải solver tổng quát suy luận clue bằng NLP.

`InteractRpc` chọn fact bằng `InteractionKind.Ticket/Attendant/Sign`, thêm vào `journals[actor]` nếu chưa có rồi `SendPrivate`. Câu thoại attendant được dựng trực tiếp từ `AttendantFact`; hiện không gọi model AI.

Khi người chơi nhập mã, UI → `UnlockRpc(stationId, code)` → host kiểm tra độ dài 3, throttle 0.5 giây, đúng trạm locker và InReach → `TryUnlock` kiểm tra code/phase → Publish `LockerOpen=true`. Tất cả client thấy cùng cửa mở, còn journal vẫn riêng. Có mã đúng thì mở được dù chưa thu thập đủ ba facts; code chưa bắt buộc phải đọc clue trước.

Ngoài cánh cửa vật lý, raincoat còn có `NeedsLocker`. Vì vậy chỉ đi vòng qua cánh cửa cũng chưa đủ để nhặt nếu Model chưa cho mở. Nếu muốn đổi puzzle phải giữ cả clue, validation, dữ liệu trạm và UI nhập mã nhất quán.

## 9. Khi guard bắt player

<!-- source-snippet:match-capture -->
[Trích source: HustleMatch.cs, dòng 198–207](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Runtime/HustleMatch.cs:198)

```csharp
public void Capture(ulong actor)
{
    var player = Player(actor);
    if (player == null || Now < player.ProtectedUntil.Value || !Model.Capture(actor, Now, config.captureSeconds)) return;
    EndSteal(actor);
    foreach (var key in steals.Where(p => p.Value.victim == actor).Select(p => p.Key).ToArray()) EndSteal(key);
    player.StunnedUntil.Value = Now + config.captureSeconds;
    player.ProtectedUntil.Value = Now + config.captureSeconds + config.spawnProtectionSeconds;
    player.ReturnToSpawn(); Feedback(actor, "Caught! Your items returned home. Wait for release."); Publish();
}
```

Đầu vào là actor ID từ guard trên host. Đầu ra gồm reset các item đang giữ, Model stun tới `now + captureSeconds`, NetworkVariable stun tương ứng, bảo vệ tới `now + captureSeconds + spawnProtectionSeconds`, và vị trí spawn. `ReturnToSpawn` sửa vị trí host quan sát rồi gửi RPC cho owner để đồng bộ motor của owner.

Ví dụ với mặc định: bị bắt ở t=50 → không hành động tới t=54 → được bảo vệ khỏi chôm/guard tới t=57. Pickup/đọc clue không kiểm tra `ProtectedUntil`; sau khi hết stun, player vẫn có thể nhặt đồ trong phần thời gian bảo vệ còn lại. Trạng thái trận không chuyển sang thua vì có người bị bắt.

## 10. Người rời trận: món nào được trả?

<!-- source-snippet:model-remove-player -->
[Trích source: MatchModel.cs, dòng 183–190](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:183)

```csharp
public void RemovePlayer(ulong id, double now)
{
    Advance(now); // At the deadline resolve before processing a late leave callback.
    if (!players.TryGetValue(id, out var player)) return;
    player.Connected = false;
    if (Phase == RoundPhase.Waiting || Phase == RoundPhase.Playing)
        foreach (var item in Inventory(id)) Reset(item);
}
```

`HustleMatch.PlayerLeft` gọi hàm này rồi hủy attempt liên quan, xóa journal/throttle của người rời, cập nhật PlayerCount và Publish.

Ví dụ: A lấy helmet và mirror; B chôm helmet; A rời. Inventory hiện tại của A chỉ còn mirror, nên mirror được reset; helmet trên B giữ nguyên. Locker và deadline không được reset.

`Advance(now)` chạy **trước** xử lý leave: callback tới đúng/sau deadline sẽ chốt kết quả trước. Người đã rời trước deadline không có trong kết quả. Sau khi kết quả đã chốt, item không bị reset theo nhánh leave để không làm thay đổi snapshot đã tính.

## 11. Hết giờ và chốt kết quả

<!-- source-snippet:model-advance -->
[Trích source: MatchModel.cs, dòng 126–135](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/MatchModel.cs:126)

```csharp
public void Advance(double now)
{
    if (Phase != RoundPhase.Playing || now < Deadline) return;
    // The final snapshot is immutable after this one transition.
    foreach (var player in players.Values.Where(p => p.Connected))
        results.Add(new RoundResult(player.Id, player.Name, Score(player.Id)));
    results.Sort((a, b) => b.Score.CompareTo(a.Score));
    foreach (var result in results) result.Rank = 1 + results.Count(r => r.Score > result.Score);
    Phase = RoundPhase.Results;
}
```

`Advance` chỉ chuyển Playing → Results một lần. Điểm lấy tại thời điểm chốt; ranks bằng `1 + số người có điểm cao hơn`. Ví dụ điểm `300, 200, 200, 100` cho rank `1, 2, 2, 4`.

Không có điều kiện “đã đủ objectives thì kết thúc”. `CanAct` gọi Advance nên một RPC tới đúng deadline bị từ chối sau khi chốt snapshot. `HustleMatch.Update` so `Phase.Value` với `Model.Phase` để bảo đảm trạng thái mạng vẫn được Publish kể cả Model đã chốt bên trong một RPC validation trước đó.

Trong Results, `Publish` tạo JSON từ snapshot kết quả. UI đọc bảng này để hiển thị; nó không lấy số điểm đang vẽ trên HUD để tự quyết định bảng xếp hạng.

## 12. Reward được ghi vào đâu và chống cộng hai lần thế nào?

`HustleUI.RenderResults` lấy row có `playerId == LocalClientId`, dùng profile GUID của máy hiện tại và đường dẫn `Application.persistentDataPath/rewards-{LocalPlayerId}.txt` để gọi `RewardLedger.Credit`.

<!-- source-snippet:ledger-credit -->
[Trích source: RewardLedger.cs, dòng 15–36](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Domain/RewardLedger.cs:15)

```csharp
public static bool Credit(string path, string matchId, string playerId, int points)
{
    if (!Guid.TryParseExact(matchId, "N", out _) || !Guid.TryParseExact(playerId, "N", out _) || points < 0)
        throw new ArgumentException("Invalid reward receipt.");
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
    using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
    {
        var receipts = Read(path);
        var key = matchId + "\t" + playerId;
        if (receipts.ContainsKey(key)) return false;
        receipts.Add(key, points);
        var payload = Header + "\n" + string.Join("\n", receipts.Select(r => r.Key + "\t" + r.Value.ToString(CultureInfo.InvariantCulture))) + "\n";
        var temp = path + ".pending";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var bytes = Encoding.UTF8.GetBytes(payload); stream.Write(bytes, 0, bytes.Length); stream.Flush(true);
        }
        if (File.Exists(path)) File.Replace(temp, path, path + ".backup");
        else File.Move(temp, path);
        return true;
    }
}
```

Các lớp bảo vệ trong luồng cục bộ:

| Đoạn | Tác dụng |
|---|---|
| `creditedMatch` trong UI | Không gọi lưu lặp mỗi 0.1 giây trong cùng một panel |
| Key `matchId + playerId` | Không thêm lại cùng receipt sau khi restart |
| File `.lock` mở với `FileShare.None` | Chặn hai writer mở ledger cùng lúc; writer thứ hai có thể lỗi, không có cơ chế retry tự động ở đây |
| Ghi `.pending` và `Flush(true)` | Ghi đủ payload ra file tạm trước khi thay bản chính |
| `File.Replace` / `File.Move` | Đổi file chính, đồng thời giữ backup khi thay file cũ |
| `Read` kiểm tra header/GUID/điểm | Ledger hỏng thì throw; UI báo lỗi, không xóa rồi làm lại balance |

Balance là tổng receipt đã đọc, không có một biến balance riêng cần đồng bộ. Đây vẫn là file người dùng có thể sửa và profile theo tên trên máy; chưa có chữ ký server hoặc tài khoản để bảo vệ economy online. File backup không được tự động phục hồi bởi code hiện tại. Nếu Credit lỗi, `creditedMatch` vẫn được gán cuối hàm UI; UI không tự retry lưu ở các frame sau.

## 13. Dùng test để hiểu ý nghĩa của luật

<!-- source-snippet:test-deadline -->
[Trích source: MatchModelTests.cs, dòng 58–65](C:/Users/tungq/HelmetHustle/Assets/HelmetHustle/Tests/Editor/MatchModelTests.cs:58)

```csharp
[Test] public void ExactDeadlineRejectsTransferAndFreezesSnapshot()
{
    var m = NewMatch(); m.TryPickup(0, 0, 0, 11);
    Assert.That(m.TrySteal(1, 0, 0, 1, 70), Is.False);
    Assert.That(m.Results.Single(r => r.PlayerId == 0).Score, Is.EqualTo(100));
    m.RemovePlayer(0, 71);
    Assert.That(m.Results.Single(r => r.PlayerId == 0).Score, Is.EqualTo(100));
}
```

Trong test trên, `NewMatch` start ở t=10 trong 60 giây nên deadline=70. Tại t=70, steal bị từ chối; row của người đang giữ helmet chốt 100. Callback leave tại71 không sửa lại row đó.

Các nhóm test khác để đọc theo mục tiêu: pickup cạnh tranh/revision → sở hữu; early completion → luật thời gian; transfer/duplicate → tính điểm; departure/capture → reset đồ; locker → code đúng và gate item; reward → dedup và giữ file hỏng. Test Domain dùng thời gian số do test truyền vào và không cần mở scene; chúng không bao phủ toàn bộ RPC, pathfinding hoặc UI.
