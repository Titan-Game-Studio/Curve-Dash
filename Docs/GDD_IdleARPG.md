# Curve-Dash → Idle ARPG + Roguelike — Tài liệu thiết kế cốt lõi

> Trạng thái: **đã chốt** 6 phần thiết kế (2026-12-02). Số liệu cụ thể là mục tiêu ban đầu, sẽ chỉnh sau khi chơi thử.
> Nguyên tắc: **lấy cảm hứng cơ chế từ PoE**, còn **nội dung tự thiết kế**. Không chép tên skill, unique, boss, bố cục cây passive hay số liệu của PoE.
> Chữ hiển thị trong game viết bằng **tiếng Anh**.

---

## 0. Tầm nhìn

Game idle ARPG trên điện thoại. Nhân vật **tự di chuyển và tự chiến đấu** qua các wave quái trên bản đồ trông như thế giới mở. Người chơi không cần phản xạ: **cái hay nằm ở build** (trang bị, gem, cây kỹ năng, cách cấu hình auto-cast), đúng tinh thần PoE. Lớp **roguelike** làm mỗi run một khác.

### Vòng chơi cốt lõi

```
Chọn Act + bậc độ khó (+0–3 modifier map)
  → Wave quái → diệt hết → wave tiếp
  → quái rơi vàng + hộp mù → chọn 1 trong 3 → mạnh hơn
  → lên level → cộng điểm vào cây kỹ năng
  → wave 5/10/15: mini boss + checkpoint; wave 20: boss chương → chọn buff roguelike
  → thua: lùi về checkpoint, tự farm wave cũ (vòng idle)
  → kết thúc run: mất buff, nhận tiền meta → cây meta
```

---

## 1. Tiến trình Hybrid: giữ gì, reset gì

| | Giữ vĩnh viễn | Theo từng run (reset) |
|---|---|---|
| Nhân vật | Level, cây kỹ năng chính, gem đã mở khoá | Buff roguelike (chọn sau mini boss/boss) |
| Đồ | Kho đồ, trang bị, nguyên liệu craft | — |
| Tài nguyên | Vàng, điểm reset, tiền meta | Modifier của map |
| Tiến trình | Act và bậc độ khó cao nhất đã mở, cây meta | Wave hiện tại |

- **Chết không mất run:** lùi về checkpoint gần nhất, vẫn giữ buff.
- **Kết thúc run** (thắng boss chương hoặc tự rút): mất buff, nhận **tiền meta** theo wave xa nhất và bậc độ khó.
- **Cây meta:** thêm lựa chọn thứ 4 trong hộp, khởi đầu run với 1 buff, tăng thưởng offline, mở slot skill 5–6, chỉ số Phản xạ, thêm bộ build lưu sẵn…
- Lý do: cây kỹ năng chính được giữ thì reset tốn vàng mới có ý nghĩa. Cảm giác roguelike đến từ buff và modifier map.

---

## 2. Di chuyển, camera, bản đồ

- Nhân vật **tự đi tới mục tiêu** chọn theo trọng số (khoảng cách, máu thấp, ưu tiên elite/boss) để tránh chạy qua chạy lại.
- **Tầm của skill chính quyết định khoảng cách giao chiến:** cận chiến lao vào, tầm xa đứng ở rìa tầm đánh và lùi ra khi bị áp sát hoặc máu thấp.
- **Camera:** Cinemachine follow, góc isometric như hiện tại (hợp với asset Kubikos).
- **Bản đồ:** sinh theo **chunk** (ví dụ 16×16 ô) quanh nhân vật. Tạo trước chunk phía trước, dọn chunk ở xa. Mỗi Act một biome, dùng seed.
- **Bỏ hẳn cơ chế chạy bóng:** đổi hướng khi chạm, sinh đường kiểu BlockSystem, rơi khỏi đường là thua.

---

## 3. Auto-cast

### Slot
- **1 slot đánh thường:** luôn có, dùng khi không có skill nào sẵn sàng.
- **Slot skill chính:** 2 lúc đầu → slot 3 ở boss Act 1 → slot 4 ở Act 2 → slot 5–6 qua cây meta. Mỗi slot gồm 1 skill gem và các support gem gắn kèm.
- **1 slot phản ứng:** dash, guard hoặc flask, chỉ kích hoạt theo điều kiện.
- **Nút Ultimate bấm tay** (tuỳ chọn), tự cast khi chơi idle hoặc offline.

### Tài nguyên
- **Mana là chính.** Skill lớn có thêm **cooldown ngắn** để AI không tiêu hết mana trong một nhịp.

### Cách AI quyết định
Mỗi tick, AI duyệt slot **từ trên xuống**. Slot đầu tiên vừa sẵn sàng vừa thoả điều kiện sẽ được cast.

| Điều kiện | Ví dụ |
|---|---|
| Luôn luôn | Skill spam chính |
| Có elite/boss trong tầm | Để dành skill bùng nổ |
| ≥ N quái trong bán kính R | AoE |
| Máu/khiên < X% | Guard, hồi máu, dash thoát |
| Mana > X% | Giữ mana cho skill chính |
| Buff chưa bật hoặc sắp hết | Aura, buff có thời hạn |
| Mục tiêu đang dính hiệu ứng | Combo gây hiệu ứng rồi kích nổ |

- **Chọn mục tiêu riêng cho từng skill:** gần nhất, cụm đông nhất (AoE nhắm tâm cụm), máu cao nhất, máu thấp nhất, ưu tiên boss.
- **Cấu hình:** lúc đầu **chỉ có preset theo tag**. **Trình chỉnh đầy đủ** (đổi thứ tự, sửa ngưỡng) mở từ **Act 2**.
- **Chiều sâu build:** support gem kiểu trigger ("khi chí mạng, cast skill được link", "khi bị đánh…", "cứ N giây cast một lần") và buff roguelike thay đổi auto-cast.

---

## 4. Hộp mù và loot

### Nguồn rơi
| Nguồn | Rơi ra |
|---|---|
| Quái thường | Vàng, thỉnh thoảng có mảnh nguyên liệu craft |
| Elite | 1 hộp |
| Thưởng xong wave | 1 hộp (độ hiếm tăng theo wave) |
| Mini boss | Hộp từ **Hiếm** trở lên |
| Boss chương | **Hộp Boss** (có thể ra Unique) kèm chọn buff roguelike |
| (Hiếm) | Flask rơi thẳng ra, như vàng |

### Hộp
- **Loại** (hình/icon): Vũ khí, Giáp (gồm cả nhẫn, dây chuyền, thắt lưng), Ngọc, Skill Gem, Hỗn hợp.
- **Độ hiếm** (màu): Thường (xám), Ma thuật (xanh), Hiếm (vàng), Huyền thoại (cam). Độ hiếm hộp quyết định phân phối độ hiếm của 3 món bên trong.
- **Item level** bằng Act cộng bậc độ khó, giới hạn tier affix tối đa (dùng lại affix generator đang có).

### Mở hộp
- 3 lựa chọn, có **so sánh với đồ đang mặc** (chênh lệch DPS/EHP). **Chọn 1**, hai món còn lại **tự phân rã** thành nguyên liệu craft. Có nút "Phân rã cả 3".
- **Reroll:** tốn vàng, giá tăng dần trong cùng một hộp. Mỗi ngày có vài lượt miễn phí qua quảng cáo rewarded. Cây meta có thể mở **lựa chọn thứ 4**.
- **Hàng đợi, không dừng combat.** Riêng hộp Boss bật popup, vì lúc đó combat đã xong.
- **Tự hút hộp** khi đi qua.
- **Offline:** hộp tích tới khoảng **30 hộp**, quá thì tự phân rã.
- **Pity** cho Hiếm và Unique.
- **Loot thông minh:** trong 3 lựa chọn, **ít nhất 1 món hợp tag với build**.

### Từng loại item
- **Vũ khí, giáp:** base, implicit, prefix/suffix, bỏ vào túi đồ dạng lưới GDS.
- **Skill gem:** level và quality. Nhận XP khi được dùng. **Gem trùng gộp vào để cộng XP hoặc quality.**
- **Ngọc:** gắn vào ô socket trên cây kỹ năng. Hộp Ngọc chỉ xuất hiện khi đã mở ô socket đầu tiên.
- **Unique:** tự thiết kế, đổi cách chơi. Chỉ rơi từ hộp Boss và hộp Huyền thoại.
- **Áp lực túi đồ:** bộ lọc tự phân rã và kho (stash) giữ vĩnh viễn.

---

## 5. Cây kỹ năng

- **Một cây chung, 3 điểm xuất phát:** Chiến binh (cận chiến, máu, giáp), Xạ thủ (tầm xa, tốc độ, né đòn), Pháp sư (phép, mana, khiên năng lượng). Có **vùng lai** ở giữa.
- **Mỗi tài khoản 1 nhân vật** lúc đầu. Đổi hướng bằng reset toàn bộ và chọn lại điểm xuất phát. Mở thêm slot nhân vật sau.
- **Khoảng 200 node, level tối đa 100, khoảng 110 điểm** (1 điểm mỗi level, khoảng 10 điểm từ boss chương). Lấp được khoảng 55% cây.

| Loại node | Vai trò |
|---|---|
| Nhỏ | Chỉ số nhỏ, đường nối |
| Nổi bật | Mục tiêu của mỗi cụm 3–5 node nhỏ |
| Keystone | Đổi luật chơi, **đổi luật auto-cast**, có đánh đổi |
| Ô socket Ngọc | Khoảng 6–8 ô |

- **Ví dụ keystone (tự thiết kế):** cast nhanh gấp đôi nhưng chỉ dùng 2 slot. Không hồi mana tự nhiên nhưng hồi mana khi hạ quái. Không di chuyển khi cast nhưng giảm 40% sát thương nhận vào.
- **Reset:** từng node tốn vàng (giá tăng theo level). Reset toàn bộ tốn điểm reset từ boss. **Hoàn tác miễn phí trước khi xác nhận. Miễn phí hoàn toàn dưới level 20.**
- **Giao diện điện thoại:** kéo, zoom, tìm kiếm làm sáng node. Chạm vào node nổi bật thì tự tìm đường ngắn nhất và hiện số điểm cần. Xem trước chênh lệch DPS/EHP. Lưu 2–3 bộ build.

---

## 6. Wave và boss

### Cấu trúc Act
- **20 wave mỗi Act** (một biome Kubikos). Mini boss ở **wave 5/10/15** kèm **checkpoint**. **Boss chương ở wave 20.**
- **Ra mắt với 5 Act.**
- Giữa các wave nghỉ 3–5 giây: hút loot, đôi khi có sự kiện nhỏ (rương, đền buff, thương nhân lạc đường).

### Wave director
- Mỗi wave có **ngân sách điểm** theo Act, số wave và bậc độ khó. Giá điểm: quái thường 1, quái to 3, elite 8.
- Spawn theo **3–4 đợt** ngoài rìa camera. Giới hạn **khoảng 40–60 quái cùng lúc**.
- Mỗi Act có 4–6 loại quái và một bộ modifier cho elite (Nhanh, Hồi máu, Bọc khiên, Nổ khi chết…).

### Quái sót
- Ngoài tầm camera **quá 8 giây** (hoặc quá xa) thì **dịch chuyển về vòng spawn gần người chơi**, giữ nguyên máu.
- Còn **3 con trở xuống** thì hiện mũi tên chỉ hướng và dòng "Còn X quái".

### Boss
- Mini boss: 1–2 cơ chế (vòng AoE có cảnh báo đỏ, triệu hồi lính).
- Boss chương: **2–3 phase theo % máu**, **enrage** làm bài kiểm tra DPS.
- **AI tự né vùng cảnh báo**, độ chính xác theo chỉ số **Phản xạ** (nâng qua cây meta hoặc keystone).
- **Hạ lần đầu được:** điểm kỹ năng thưởng, mở slot skill (slot 3 ở Act 1, slot 4 ở Act 2), chọn buff roguelike, hộp Boss.
- **Đánh boss thất bại:** lùi về checkpoint, tự farm wave trước, gợi ý nâng cấp ("DPS thấp hơn mức đề xuất X%").

### Modifier map và endgame
- Trước mỗi run chọn **0–3 modifier**, càng khó thưởng càng nhiều (ví dụ "Quái nhanh hơn 30%: +20% số hộp").
- Hạ boss Act 5 thì mở **Bậc 2**. Bậc độ khó **tăng không giới hạn** (quái mạnh hơn, item level cao hơn, thêm tier affix và modifier).
- Về sau: **chế độ wave vô tận** có bảng xếp hạng (UGS).

### Offline
- Tính theo **tốc độ clear đo thực tế** ở các wave ổn định gần nhất (số hộp, vàng, XP mỗi giờ). **Tối đa 12 giờ.**

---

## 7. Kinh tế

### Tiền (chỉ 4 loại)
| Tiền | Có được từ | Dùng để |
|---|---|---|
| Vàng | Quái, xong wave, hộp, offline, sự kiện | Reset node, reroll hộp, craft, mở rộng kho, thương nhân |
| Nguyên liệu craft (3 bậc) | Phân rã đồ, quái rơi lẻ | Roll và nâng affix |
| Điểm reset | Boss chương | Reset toàn bộ cây |
| Tiền meta | Kết thúc run | Cây meta |

- **Mọi khoản tiêu tăng theo tiến trình** (level, item level, bậc độ khó) để vàng không trở nên vô dụng cuối game.

### Power budget (mục tiêu, chỉnh sau khi chơi thử)
- Nguồn sức mạnh ở giữa game: trang bị khoảng 40%, cây kỹ năng khoảng 30%, gem khoảng 20%, cây meta khoảng 10%. Buff roguelike cộng thêm 30–50% vào cuối run.
- Nhịp khi "vừa sức": **wave 30–45 giây**, **boss 60–90 giây (enrage 120 giây)**. **Mỗi boss chương là một bức tường mềm** (farm thêm vài giờ, chính là vòng idle).
- Cần file mô phỏng (spreadsheet hoặc script) so máu và sát thương quái theo bậc với sức mạnh người chơi.

### Kiếm tiền
- **Quảng cáo rewarded:** x2 offline, reroll hộp miễn phí, hồi sinh khi đánh boss. Giới hạn lượt mỗi ngày.
- **IAP không bán sức mạnh:** bỏ quảng cáo, thêm tab kho, thêm slot nhân vật, trang phục, battle pass chỉ có trang trí và tiện ích.
- **Không có tiền cao cấp** lúc ra mắt.
- **Theo dõi:** UGS Analytics (vàng vào/ra mỗi giờ, thời gian clear, tỉ lệ thua boss, chỗ người chơi bỏ game). Chỉnh số qua Remote Config.

---

## 8. Kiến trúc kỹ thuật

- **Giữ:** Leopotam ECS + Zenject, túi đồ GDS (dạng lưới kiểu PoE), hệ thống affix và item, craft bằng currency (Roll), flask, buff/cooldown HUD, asset Kubikos, LevelPlay, UGS.
- **Bỏ hoặc viết lại:** `PlayerMovementSystem` (đổi hướng khi chạm), `BlockSystem` (sinh đường), cơ chế rơi khỏi đường là thua, logic tap-to-turn trong `GameSystem`.
- **Một bộ tính chỉ số duy nhất** (học kiến trúc từ PoB): modifier gắn tag, quy trình `Base → Increased (cộng dồn) → More (nhân riêng)`. Item, gem, Ngọc, cây kỹ năng và buff đều cộng vào cùng một chỗ. Dùng cho so sánh đồ, xem trước cây, gợi ý boss và mô phỏng cân bằng.
- **Data-driven:** skill, quái, wave, hộp, node cây đều là ScriptableObject hoặc JSON. Thêm nội dung không phải sửa code.
- **Cây kỹ năng** là dữ liệu đồ thị (node có vị trí, loại, modifier, cùng các cạnh), cần công cụ editor để vẽ (Graph Toolkit hoặc tự viết).
- **Tài liệu tham khảo PoB:** `D:\UNITY_PROJECTS\Curve-Dash-Reference\ThirdPerson\PathOfBuilding` (đã chuyển ra ngoài `Assets/`). Chỉ học cấu trúc, không đưa nội dung PoE vào game.

---

## 9. Lộ trình

| Phase | Nội dung | Xong khi |
|---|---|---|
| **0. Dọn dẹp** | Commit GDS/Kubikos ✅, chuyển PoB ra ngoài ✅, tài liệu này ✅ | — |
| **1. REA PoB** | Rút ra mô hình mod/stat/damage, cấu trúc item và gem, cây dạng đồ thị → đặc tả C# của riêng game | Có đặc tả bộ tính chỉ số và cấu trúc dữ liệu |
| **2. Vertical slice** | Nhân vật tự đi và đánh, camera, map theo chunk, 1 Act 10 wave, 1 mini boss, 1 boss, 2 slot auto-cast | Chơi thử được 10 phút liền mạch |
| **3. Loot** | Hộp mù chọn 1 trong 3 nối với GDS, phân rã, reroll, hàng đợi | Vòng loot hoàn chỉnh |
| **4. Cây kỹ năng** | Dữ liệu cây, editor, giao diện điện thoại, reset | Cây khoảng 50 node chơi được |
| **5. Roguelike và meta** | Buff run, modifier map, cây meta, tiền meta | Một run đầy đủ |
| **6. Idle và kinh tế** | Offline, cân bằng, quảng cáo, IAP, analytics | Sẵn sàng soft launch |

---

## 10. Việc còn mở

- Số liệu cụ thể (máu, sát thương, giá vàng, tỉ lệ rơi): chỉnh bằng file mô phỏng và chơi thử.
- Danh sách quái và boss cho 5 Act, bộ skill gem lúc ra mắt, danh sách keystone và Unique: thiết kế nội dung ở Phase 2–5.
- Model và animation cho 3 hướng nhân vật: kiểm tra asset hiện có (GanzSe modular, Synty).
