# Bãi xe Bách Khoa — scene theo GDD v3.3

Scene hiện hành: `Assets/HelmetHustle/Scenes/CampusLevel1.unity` trong `C:\Users\tungq\HelmetHustle`, Unity `6000.6.6f1`.

## Kích thước và bố cục

- Mặt sân chơi là **55×80 m** (`Parking asphalt`, scale 55×0.5×80); bốn biên collider nằm đúng tại x=±27.5 m và z=±40 m. Mảng nền khuôn viên xung quanh chỉ là phông cảnh trang trí.
- Bốn cụm xe, mỗi cụm 24 chiếc; tổng cộng **96 xe** dưới bốn mái che.
- Bố trí **96 cốp**, **86 gương**, **35 áo mưa thường**, một Shop và một điểm Deposit — tổng cộng **219 điểm tương tác**.
- Ba bảo vệ và NavMesh được lưu cùng scene. Điểm Shop/Deposit ở đầu sân; phòng bảo vệ ở phía đối diện.

Ảnh xuất từ scene Unity:

- `overview.png` — tổng thể.
- `courtyard.png` — sân trong.
- `motorcycles.png` — khu xe.
- `services.png` — quầy dịch vụ.

## Tài nguyên và công cụ

- Script dựng: `AgentScripts/BkParkingArt.cs`.
- Mesh, vật liệu, font và NavMesh: `Assets/HelmetHustle/Art/BKParking/`.
- Scene trước lượt dựng môi trường art: `Assets/HelmetHustle/Art/BKParking/CampusLevel1-PreArt.unity`.
- Báo cáo dựng/scene: `Docs/Art/BK-Parking/build.json` và `final-scene.json`.

Chạy `BkParkingArt.Build` sẽ thay nhánh `BK Parking - authored environment`, tái tạo mesh và NavMesh, đồng thời lưu scene. `FinalizeArt` lưu scene và kiểm tra tham chiếu; `Render` chỉ xuất ảnh xem trước. Không chạy `Validate` hoặc `PlaySmoke` cũ: chúng được viết cho GDD và scene trước đó.

## Kiểm tra hiện tại

- Unity biên dịch thành công các script gameplay mới.
- Dựng scene thành công: 96 xe và 219 điểm tương tác.
- Kiểm tra scene đã lưu: 3 bảo vệ, không có script thiếu và không có mesh tạm chưa lưu.
- Inspector hình học xác nhận mặt sân 55×80 m cùng bốn biên 55/80 m.
- Đã xuất lại ảnh tổng thể từ scene đã dựng.

Chưa chạy Play Mode, trận nhiều người, build Windows hay đo hiệu năng cho GDD v3.3. Xem `Docs/MVP/GDD33-IMPLEMENTATION.md` để biết phần luật gameplay và trạng thái xác minh.
