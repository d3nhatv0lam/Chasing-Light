# Chasing Light

[![Unity CI](https://github.com/d3nhatv0lam/Chasing-Light/actions/workflows/ci.yml/badge.svg)](https://github.com/d3nhatv0lam/Chasing-Light/actions/workflows/ci.yml)
![Unity 6000.6.2f1](https://img.shields.io/badge/Unity-6000.6.2f1-000000?logo=unity)
![URP 2D](https://img.shields.io/badge/Render%20Pipeline-URP%202D-blueviolet)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

**Chasing Light** là đồ án Game Unity niên luận ngành Kỹ thuật phần mềm — tựa game giải đố 2D theo lượt (*turn-based grid puzzle*) được phát triển bằng **Unity 6**, nơi người chơi điều khiển nhân vật chính (**Player**) phối hợp cùng cái bóng (**Shadow**) vượt qua các cơ chế màn chơi để chạm tới đích (**Goal**).

> **Backend API:** [d3nhatv0lam/Chasing-Light-BE](https://github.com/d3nhatv0lam/Chasing-Light-BE)

---

## Mục lục

- [Tính năng chính](#-tính-năng-chính)
- [Công nghệ sử dụng](#-công-nghệ-sử-dụng)
- [Yêu cầu hệ thống](#-yêu-cầu-hệ-thống)
- [Hướng dẫn cài đặt](#-hướng-dẫn-cài-đặt)
- [Cấu hình Backend & Chạy game](#-cấu-hình-backend--chạy-game)
- [Hướng dẫn sử dụng](#-hướng-dẫn-sử-dụng)
- [Kiểm thử (Tests)](#-kiểm-thử-tests)
- [Cấu trúc thư mục](#-cấu-trúc-thư-mục)
- [Giấy phép (License)](#-giấy-phép-license)

---

## ✨ Tính năng chính

- **Gameplay giải đố theo lượt trên lưới:** Phối hợp cùng *Shadow* (xuất hiện sau số bước trễ của từng màn) và tương tác với các cơ chế như công tắc (*Switch*), cổng/cầu (*Gate / Bridge*), cổng dịch chuyển (*Teleport*), thang (*Ladder*) và hệ thống đánh giá sao.
- **30 màn chơi chia 3 độ khó:** `Easy`, `Normal` và `Hard` (mỗi độ khó 10 màn).
- **Tài khoản & Đồng bộ đám mây:** Đăng ký, đăng nhập Email/Password, đăng nhập Google OAuth (hỗ trợ local browser callback trên PC/Editor), quên mật khẩu qua mã OTP 6 số, lưu tiến độ offline qua `SaveManager` và đồng bộ lên Backend khi đăng nhập.
- **Bảng xếp hạng & Hồ sơ:** Xem bảng xếp hạng toàn cục (*Global*) và theo từng màn (*Stage*), tùy chỉnh thông tin và cài đặt âm thanh.
- **Level Editor tích hợp sẵn:** Công cụ trực quan trong Unity Editor cho phép vẽ ô lưới, đặt cơ chế, cấu hình điều kiện đạt sao và kiểm tra tính hợp lệ của màn chơi.

---

## 🛠 Công nghệ sử dụng

| Thành phần | Phiên bản / Package |
|---|---|
| Game Engine | Unity `6000.6.2f1` (Unity 6) |
| Render Pipeline | Universal Render Pipeline (`com.unity.render-pipelines.universal` `17.6.0`) |
| Input | Unity Input System (`com.unity.inputsystem` `1.20.0`) |
| UI & Text | `com.unity.ugui` (`2.6.0`), TextMeshPro |
| 2D Tooling | `com.unity.2d.animation`, `com.unity.2d.tilemap`, `com.unity.2d.aseprite` |
| Testing | Unity Test Framework (`com.unity.test-framework` `1.8.0`) |

---

## 📋 Yêu cầu hệ thống

- [Unity Hub](https://unity.com/download)
- **Unity Editor `6000.6.2f1`** (khớp chính xác với [`ProjectSettings/ProjectVersion.txt`](ProjectSettings/ProjectVersion.txt))
- [Git LFS](https://git-lfs.com/) (nếu repository sử dụng LFS cho tài nguyên media)
- Backend [Chasing-Light-BE](https://github.com/d3nhatv0lam/Chasing-Light-BE) đang chạy (cần cho các tính năng đăng nhập, đồng bộ tiến độ và bảng xếp hạng)

---

## 🚀 Hướng dẫn cài đặt

1. **Clone repository:**

   ```bash
   git clone https://github.com/d3nhatv0lam/Chasing-Light.git
   cd Chasing-Light
   git lfs pull
   ```

2. **Mở project trong Unity Hub:**
   - Chọn **Add → Add project from disk** và trỏ tới thư mục `Chasing-Light`.
   - Chọn phiên bản Editor **`6000.6.2f1`** để mở project (lần mở đầu tiên Unity sẽ tự động import thư mục `Library/`).

---

## 🔗 Cấu hình Backend & Chạy game

1. Mở file cấu hình [`Assets/Resources/AuthConfig.asset`](Assets/Resources/AuthConfig.asset) trong cửa sổ **Inspector** của Unity:
   - **`BaseUrl`**: URL của Backend API (mặc định `http://localhost:5013`, khớp với `launchSettings.json` và `docker-compose.yml` của `Chasing-Light-BE`).
   - **`ApiKey`**: Supabase publishable/anon key (nếu môi trường của bạn yêu cầu).
   - **`GoogleClientId` & `LocalCallbackPort`**: Cấu hình nếu sử dụng luồng đăng nhập Google OAuth trên PC/Editor (mặc định port callback `8580`, cần khớp với Authorized Redirect URI `http://localhost:8580/callback/` trên Google Cloud Console).
2. Khởi chạy Backend trước khi thử nghiệm các chức năng online.
3. Mở scene [`Assets/Scenes/Boot.unity`](Assets/Scenes/Boot.unity) (hoặc [`Assets/Scenes/Login.unity`](Assets/Scenes/Login.unity)) và nhấn **Play** trong Unity Editor.

---

## 🎮 Hướng dẫn sử dụng

### Điều khiển trong màn chơi

| Phím / Thao tác | Chức năng |
|---|---|
| `W` `A` `S` `D` hoặc `↑` `↓` `←` `→` (hoặc nút trên HUD) | Di chuyển nhân vật theo lượt trên lưới |
| `R` | Chơi lại màn hiện tại (*Restart*) |
| `Esc` hoặc `P` | Tạm dừng / Tiếp tục (*Pause / Resume*) |

### Luồng Scene chính

`Boot` → `Login` → `MainMenu` → `DifficultySelect` → `StoryScene` / `Game` / `Settings`

### Công cụ dành cho Developer (Unity Editor)

- **Mở Level Editor:** Vào menu `Tools > Chasing Light > Level Editor` (phím tắt `Ctrl+Shift+L` trên Windows / `Cmd+Shift+L` trên macOS) hoặc `Window > Chasing Light > Level Editor`.
- **Cập nhật Stage Catalog sau khi thêm/sửa màn:** Vào menu `Chasing Light > Rebuild Stage Catalog` (cũng tự động chạy khi import `StageAsset` trong `Assets/Data/Levels/` và trước khi build).
- **Xuất `seed_stages.sql` cho Backend:** Sau khi thêm/sửa màn chơi, vào menu `Chasing Light > Export Seed Stages SQL` để quét toàn bộ `StageAsset` (`AssetDatabase.FindAssets("t:StageAsset")`), kiểm tra hợp lệ GUID / trùng màn và lưu thành file `seed_stages.sql` sang repo `Chasing-Light-BE` (sau đó chạy lại trên Supabase SQL Editor).

---

## 🧪 Kiểm thử (Tests)

Các bài kiểm thử nằm trong `Assets/Scripts/Editor/Tests/` (`LadderMovementTests`, `LeaderboardSerializationTests`, `SaveManagerTests`, `StageSeedSqlExporterTests`, `StageSimulationTests`):

1. Trong Unity Editor, mở `Window > General > Test Runner`.
2. Chọn tab **EditMode**.
3. Nhấn **Run All** để chạy toàn bộ Edit Mode Tests (hoặc theo dõi kết quả tự động trên GitHub Actions tại [`.github/workflows/ci.yml`](.github/workflows/ci.yml)).

---

## 📁 Cấu trúc thư mục

```text
Chasing-Light/
├── Assets/
│   ├── Animations/             # Animator controllers & clips (Player, Shadow, Goal, UI)
│   ├── Audio/                  # BGM, SFX & MasterMixer
│   ├── Data/
│   │   ├── Levels/             # 30 StageAsset chia theo Easy/, Normal/, Hard/
│   │   └── Tiles/              # Tile assets cho grid
│   ├── Prefabs/                # Prefabs cho nhân vật, cơ chế và UI
│   ├── Resources/
│   │   └── AuthConfig.asset    # Cấu hình endpoint kết nối Backend & OAuth
│   ├── Scenes/                 # Boot, Login, MainMenu, DifficultySelect, Game, StoryScene, Settings
│   └── Scripts/
│       ├── Audio/              # AudioManager, SoundData, StageAudioListener
│       ├── Core/               # Logic lõi: Actions, Entities, Grid, Mechanisms, Interfaces
│       ├── Editor/             # LevelEditorWindow, StageCatalogBuilder, StageSeedSqlExporter, Edit Mode Tests
│       ├── Gameplay/           # StageController, StageContext & các Views
│       ├── Network/            # BaseApiClient, RecordApiClient, LeaderboardApiClient, DTOs
│       ├── Services/Save/      # SaveManager & GameSaveData (lưu tiến độ local)
│       └── UI/                 # Controllers cho Boot, Auth, MainMenu, DifficultySelect, Leaderboard, Settings, Story
├── Packages/manifest.json      # Danh sách Unity packages
├── ProjectSettings/            # ProjectVersion.txt (6000.6.2f1) & cấu hình Unity
├── .github/workflows/ci.yml    # GitHub Actions: chạy Edit Mode Tests qua GameCI
└── LICENSE
```

---

## 📄 Giấy phép (License)

Dự án được phát hành theo giấy phép **MIT License** — xem chi tiết tại [`LICENSE`](LICENSE).

> Các tài nguyên bên thứ ba (assets, thư viện, âm thanh, nhạc nền, font chữ và các nội dung khác) thuộc bản quyền và giấy phép riêng của từng tác giả, không nằm trong phạm vi giấy phép MIT của mã nguồn dự án.
