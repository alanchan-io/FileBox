# FileBox 第七輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）；版本 metadata 仍為 `0.2.0`
- 結論：**PASS WITH MINOR**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 135 tests、135 passed、0 failed、0 skipped。
- 既有 131 tests 全部保留；production `--add`、`--manifest`、125% PMv2、S1／S3、功能 A、copy/move、drag data、SendTo、單一實例回歸仍通過。
- 版本 metadata 仍為 0.2.0；`CHANGELOG.md` 與 `README.md` 仍描述 v0.2.0。

## B1：null owner MessageBox

### 修正路徑

- `UserDialogService` 在 `owner is null` 時走無 owner backend overload；非 null 才走 owner overload（`src/FileBox/Services/UserDialogService.cs:11-33`）。
- `WpfUserDialogBackend` 是唯一直接呼叫 WPF `MessageBox.Show` 的 adapter；兩個 overload 分別是：
  - 無 owner：`MessageBox.Show(message, caption, button, image, defaultResult)`（`WpfUserDialogBackend.cs:7-20`）。
  - owner：`MessageBox.Show(owner, ...)`（`:22-37`）。
- `SendToFirstRunPromptService` 接受 `Window? owner`，透過 `IUserDialogService` 顯示，不再自己把 null 傳給 WPF owner overload（`SendToFirstRunPromptService.cs:21-45`）。
- App 只在 shelf 可見時傳 `_shelfWindow`，否則傳 null（`App.xaml.cs:534-543`）；沒有為了避開例外而強制顯示 shelf。
- App 的安裝失敗訊息使用無 owner `MessageBox.Show`（`App.xaml.cs:545-553`）；沒有 `MessageBox.Show(null owner)`。
- 搜尋 production 的 `MessageBox.Show`／`WindowInteropHelper`：沒有再找到將 null 傳入 owner overload 的首次啟動路徑；其餘 no-owner 呼叫（fatal、tray install／remove、startup failure）都是合法 overload。
- 首次 prompt 仍不自動顯示 shelf；沒有恢復自動 peek 或背景 polling。

### 回歸測試

- `UserDialogService_UsesCorrectOverloadForNullAndVisibleOwner`（`UiSmokeTests.cs:226-274`）：
  - null owner 走無 owner backend，不拋 `ArgumentNullException`。
  - 真正建立可見 `Window` 後走 owner overload，owner 正確。
- `SendToFirstRunPromptServiceTests`：
  - `PromptIfNeeded_UnpromptedAndMissing_ShowsNoOwnerPromptOnlyOnce`：`SendToPromptShown=false`、`IsInstalled=false` 時提示一次；第二次不再提示；owner 保持 null。
  - `PromptIfNeeded_AlreadyInstalled_SkipsPromptAndPersistsShown`：已安裝不再提示。
  - `PromptIfNeeded_UserAccepts_InstallsShortcut`：Yes 會安裝並更新狀態。
- 測試沒有真的開啟 modal MessageBox；使用 fake backend／service，符合不會卡住 CI 的要求。
- 測試不是 no-op：null owner 走無 owner、owner 可見走 owner、prompt 狀態只提示一次、Yes 安裝，都有明確 assertion。

## 發現

### [Minor] B1 測試沒有直接覆蓋 App 的 owner 選擇與 production adapter

- 檔案：`tests/FileBox.Tests/SendToFirstRunPromptServiceTests.cs:9-96`、`tests/FileBox.Tests/UiSmokeTests.cs:226-274`、`src/FileBox/App.xaml.cs:534-543`、`src/FileBox/Services/WpfUserDialogBackend.cs:7-37`。
- 重現（測試設計審查）：
  1. 如果把 `App.PromptForSendToOnce()` 改回直接呼叫 `MessageBox.Show(owner, ...)` 且 owner 為 null，現有 135 tests 不會失敗；它們沒有呼叫 `App.PromptForSendToOnce()`。
  2. 如果把 `WpfUserDialogBackend` 的無 owner overload 改成轉呼叫 owner overload，現有 tests 也不會失敗；`UserDialogService` test 的 backend 是 fake。
- 預期：至少有一個測試能鎖住「App 在 shelf 隱藏時傳 null → UserDialogService 選無 owner」與「production adapter 的 null 分支不會把 null 傳給 WPF owner overload」。
- 實際：目前測試證明 `UserDialogService` 的 adapter 選擇、`SendToFirstRunPromptService` 的 prompt 狀態與 owner null 路徑；但沒有覆蓋 App 呼叫端或真正的 `WpfUserDialogBackend`。這是 **test coverage gap**，不是目前 code 的 functional failure；production 路徑以程式碼檢查是正確的。
- 影響：最原始的 release blocker 是 App 的 null owner；若日後有人把 App 呼叫端改回直接 MessageBox，現有 tests 無法阻止同類回歸。
- 建議：新增一個不開 modal 的 App-level 或 adapter-level test：
  - 注入 `IUserDialogService`／backend，讓 `App` 首次 prompt 走 shelf 隱藏與 shelf 可見兩個分支，assert 無 owner／owner 被選。
  - 或在 `WpfUserDialogBackend` 前加一層可注入的 MessageBox abstraction，直接 assert overload 選擇。
  - 若無法安全隔離 production profile，至少加一個 static／reflection test 檢查沒有 `MessageBox.Show(null` 形式的呼叫，並保留現有 fake tests。

## 已驗證通過項目

- build 0 warnings／0 errors；test 135/135。
- B1 的 null owner 分支：`UserDialogService` 正確選無 owner overload；`SendToFirstRunPromptService` 接受 nullable owner；App 只在 shelf 可見時傳 owner；沒有強制顯示 shelf。
- 安裝失敗訊息使用無 owner overload；沒有同類 null owner 傳遞。
- 四個新測試確實存在且不是 no-op；null owner、可見 owner、首次提示、已安裝跳過、Yes 安裝皆有 assertion。
- S1 三態、S3 開啟目的地、production 125% `--add`、production `--manifest`、功能 A、copy/move、drag data、SendTo、單一實例仍通過。
- 沒有實作 S2／S4／S5／S7／S8；沒有恢復自動 peek／背景 polling。
- 版本 metadata、CHANGELOG、README 仍為 0.2.0。

## 未驗證／無法驗證

- **乾淨 profile 的 production 首次啟動 smoke**：`Environment.GetFolderPath(ApplicationData)` 不受 child process 的 `APPDATA` 覆寫影響；直接啟動 production 無參數可能改寫真實 `%APPDATA%` settings／SendToPromptShown。沒有用替身冒充完成 clean-profile smoke；此限制已如實標示。
- **真正的 WPF `MessageBox.Show` modal 外觀與 owner 行為**：automated tests 使用 fake backend，沒有真的開啟 modal；避免 CI 卡住。
- **S1 真實 UI 選單操作、S3 真正 `explorer.exe` 開啟結果**：仍屬 GUI／profile 驗證缺口。
- **100%／150%／200% 與實體多螢幕 production HWND、真實 Explorer SendTo GUI、完整拖放／熱鍵／托盤／設定 GUI、CPU／記憶體／啟動時間 NFR**：未驗證。

## 建議下一步

1. 目前沒有 functional Blocker／Major；B1 的 production 路徑已修正。
2. 若要進一步鞏固 release blocker，補一個 App 呼叫端或 production adapter 的 non-modal test；這是本輪唯一 Minor。
3. 在可安全隔離的 Windows profile 上做一次 production 無參數首次啟動 smoke；若做不到，保留「未驗證」標示，不要宣稱已驗證。
4. 完成後可重新打包 v0.2.0；Minor test gap 不影響目前已驗證的 null owner 修正。
