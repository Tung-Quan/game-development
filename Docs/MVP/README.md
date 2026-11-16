# Helmet Hustle — GDD v3.3

> **Lưu ý (15/11/2026):** mã v1.1 đã bị xóa khỏi dự án: `MatchModel.cs`, `MatchModelTests.cs`, `LockerDoor.cs` và `CampusBuilder.cs`. Các đoạn bên dưới nhắc tới những file này chỉ còn giá trị tham khảo lịch sử. Luật hiện tại nằm trong `Gdd33RoundModel.cs`; lệnh build Windows nằm trong `Editor/WindowsBuild.cs`.

Tài liệu này mô tả bản game hiện tại theo GDD đính kèm `Game Programming _ Assignment.pdf`. Các ghi chú MVP v1.1 bên dưới là lịch sử của phiên bản cũ, không còn là luật hiện hành.

## Mở game

Project: `C:\Users\tungq\HelmetHustle` · Unity `6000.6.6f1`.

1. Mở scene `Assets/HelmetHustle/Scenes/CampusLevel1.unity` và bấm Play.
2. Chọn Solo Practice để chơi thử một mình; hoặc host phòng local/online, mời 1–3 người chơi rồi host bấm Start Round.
3. Chọn Runner, Technician hoặc Carrier trong phần briefing trước trận.

Vòng chơi kéo dài 200 giây. Nhặt đồ, mua dụng cụ ở Shop, rồi xếp hàng tại Deposit để chốt giá trị. Người đầu tiên thắng 3 vòng thắng cả trận. Solo Practice tự bắt đầu và dùng cùng luật vòng chơi.

## Điều khiển

| Phím | Hành động |
|---|---|
| WASD / chuột | Di chuyển / nhìn |
| Shift | Chạy nước rút; stamina hồi khi ngừng chạy |
| Giữ E | Mở cốp, lấy áo mưa/gương hoặc móc túi từ phía sau |
| E tại Shop | Mở quầy mua Lockpick và Wrench |
| E tại Deposit | Tham gia hàng giao đồ; người trong hàng được bảo vệ |
| Tab | Xem lại danh sách món cần giao |
| Esc | Mở menu tạm dừng cục bộ; đồng hồ vẫn chạy |

## Map và luật chính

- Sân chơi có kích thước 55×80m, chia thành 4 cụm, mỗi cụm 24 xe.
- Có 96 cốp: mỗi vòng xáo 48 mũ, 29 áo mưa cao cấp và 19 cốp rỗng. Mỗi cốp cần Lockpick.
- Có 86 gương theo phân bố 29 xe không gương, 48 xe một gương và 19 xe hai gương; cần Wrench.
- Có 35 áo mưa thường ở ngoài cốp. Gương và đồ trong cốp chỉ lộ sau khi tương tác; giá trị và bậc đồ được xem sau khi lấy.
- Có 3 bảo vệ. Họ điều tra hành động đáng ngờ/tiếng động trước; chỉ đuổi khi người chơi tiếp tục giữ E trong vùng nguy hiểm.
- Mưa làm một số khu vực trơn. Hệ thống xáo thời tiết theo vòng và đồng bộ qua trận.

## Mã nguồn

- `Assets/HelmetHustle/Domain/Gdd33RoundModel.cs`: luật round, loot, nhiệm vụ, túi, shop, hàng Deposit, chấm điểm và thắng trận.
- `Assets/HelmetHustle/Runtime/HustleMatch.cs`: kiểm tra hành động trên host và đồng bộ trạng thái Netcode.
- `Assets/HelmetHustle/Runtime/HustlePlayer.cs`: di chuyển, stamina, tương tác và móc túi.
- `Assets/HelmetHustle/Runtime/CampusGuard.cs`: tuần tra, điều tra, truy đuổi và bắt giữ.
- `Assets/HelmetHustle/Runtime/HustleUI.cs` cùng `Assets/HelmetHustle/UI/`: menu, briefing, HUD, Shop, danh sách nhiệm vụ và kết quả.
- `Assets/HelmetHustle/Settings/MvpRoundConfig.asset`: thời lượng và thông số cân bằng.
- `AgentScripts/BkParkingArt.cs`: dựng lại môi trường, 96 xe, điểm tương tác và NavMesh trong Unity Editor.

`CampusBuilder` là generator tạo scene lần đầu. Không chạy nó để ghi đè scene đã dựng. `BkParkingArt.Build` thay toàn bộ nhánh art được quản lý bởi script; scene trước art và bản rollback riêng được giữ trong thư mục backup.

## Trạng thái kiểm tra

Các script runtime đã được Unity biên dịch thành công. Scene đã được dựng lại và kiểm tra bằng inspector: sân 55×80m, 96 xe, 219 điểm tương tác và 3 guard. Chưa chạy Play Mode hay kiểm thử 2–4 client cho bản GDD v3.3; khả năng kết nối online và cân bằng trận cần được kiểm chứng trong playtest.

Tài liệu `PROJECT-SUMMARY.md`, `TRACEABILITY.md` và `VALIDATION.md` giữ lại bằng chứng cho MVP GDD v1.1 ngày 19/10/2026. Không dùng kết quả cũ đó để khẳng định bản v3.3 đã được playtest.
