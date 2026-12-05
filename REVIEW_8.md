# FileBox 第八輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）；版本 metadata 為 `0.2.0`
- 結論：**PASS WITH MINOR**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- 第一次完整 `dotnet test`：137 passed、1 failed。失敗的是 production DPI test，原因是環境中已有一個 FileBox primary，新 test process 成為 secondary，找不到自己的 shelf；不是本輪 code regression。
- 清除殘留 FileBox process 後：
  - production DPI 兩個 tests：2/2 pass。
  - 完整 test suite：**138 tests、138 passed、0 failed、0 skipped**。
- 既有 135 tests 全部保留；production `--add`、`--manifest`、125% PMv2、S1／S3、功能 A、copy/move、drag data、SendTo、單一實例回歸仍通過。
- 版本 metadata、CHANGELOG、README 仍為 0.2.0；沒有擴大功能範圍，沒有恢復自動 peek／背景 polling。

## M1：App owner 選擇

- `App.SelectSendToPromptOwner(Window? shelf)` 存在，回傳 `shelf?.IsVisible == true ? shelf : null`（`src/FileBox/App.xaml.cs:564-568`）。
- `PromptForSendToOnce()` 真的使用它：`PromptIfNeeded(SelectSendToPromptOwner(_shelfWindow))`（`App.xaml.cs:542-543`）。
- `UiSmokeTests.SelectSendToPromptOwner_ReturnsOnlyVisibleWindow`（`UiSmokeTests.cs:277-308`）覆蓋：
  - `null` shelf → `null`。
  - 存在但尚未 `Show()` 的 shelf → `null`。
  - `Show()` 後 visible shelf → 同一個 instance。
- 測試不是 no-op：若 helper 無條件回傳 shelf，hidden case 會失敗；若 visible 仍回 null，visible case 會失敗。
- **但** 測試只測 helper 本身，沒有測 `PromptForSendToOnce()` 是否真的呼叫 helper。若把 line 543 改回直接傳 `_shelfWindow`，這三個 tests 仍會通過；原始 regression 可在 call site 復活而不被發現。這是下面 Minor。

## M2：SendToFirstRunPromptService 可見 owner

- `SendToFirstRunPromptService_VisibleOwner_PassesSameOwnerToDialog`（`UiSmokeTests.cs:311-350`）建立真正可見的 WPF `Window`，呼叫 `PromptIfNeeded(owner)`，斷言傳給 `IUserDialogService.Show` 的 owner 是同一個 instance。
- 既有 tests 仍存在：
  - unprompted／missing：只提示一次，owner 保持 null。
  - already installed：不提示。
  - Yes：安裝並更新狀態。
- 四個舊測試與新 visible-owner test 都是 non-modal、使用 fake／recording service，沒有卡在 MessageBox。
- **通過。**

## M3：production adapter

- `WpfUserDialogBackend` 仍使用 `IMessageBoxApi`；production 預設建構 `new WpfMessageBoxApi()`（`WpfUserDialogBackend.cs:9-17`）。
- `WpfMessageBoxApi` 是唯一直接呼叫 WPF `MessageBox.Show` 的 production 類別；無 owner 與有 owner 各自呼叫對應 overload（`:70-102`）。
- `WpfUserDialogBackend_RoutesEachOverloadToMatchingMessageBoxApi`（`UiSmokeTests.cs:353-385`）用 fake API 驗證：
  - 無 owner overload → 只呼叫無 owner API。
  - owner overload → 只呼叫 owner API，owner instance 正確。
- 測試不開 modal；production 仍是真正的 WPF `MessageBox`，沒有為了測試改變使用者行為。
- **通過。**

## 發現

### [Minor] M1：helper 有測試，但 App 的 call site 沒有被鎖住

- 檔案：`src/FileBox/App.xaml.cs:534-543`、`:564-568`、`tests/FileBox.Tests/UiSmokeTests.cs:277-308`。
- 重現（mutation／測試設計審查）：
  1. 將 `PromptForSendToOnce()` 的 `SelectSendToPromptOwner(_shelfWindow)` 改回直接傳 `_shelfWindow`。
  2. 執行 138 tests。
  3. `SelectSendToPromptOwner` 的 helper test 仍全部通過；沒有 test 走 `PromptForSendToOnce()`，因此不會發現 call site 已不再過濾 hidden／null shelf。
- 預期：至少有一個 test 能鎖住「App 首次 prompt 真的使用 SelectSendToPromptOwner」。
- 實際：helper 本身有 null／hidden／visible 測試；call site 只有程式碼檢查，沒有自動 regression test。
- 影響：目前 production code 正確；但最原始的 release blocker 是 App 的 owner 傳遞，若日後 call site 被改回直接傳 shelf，現有 test suite 不會阻止同類回歸。
- 建議：將 `PromptForSendToOnce()` 的 owner 選擇抽成可注入的 prompt coordinator，並加一個 App-level test；或加一個 source-level guard，assert `PromptForSendToOnce` 使用 `SelectSendToPromptOwner`，不要只測 helper。

### [Minor] 測試隔離：production DPI test 會被既有的 FileBox instance 干擾

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:35-55`、`:160-181`。
- 重現：
  1. 先讓一個 FileBox primary 在執行。
  2. 執行 `dotnet test`（或 production DPI test）。
  3. 新 test process 透過預設 single-instance mutex／pipe 成為 secondary，退出；test 只等自己 PID 的 shelf，最後看到「No visible top-level process windows」而失敗。
- 預期： test 應先偵測既有 FileBox instance，給出清楚的 skip／隔離訊息，或使用 test-only instance identity，不應把正常的開發環境狀態誤判為 product regression。
- 實際：本輪第一次完整 test 就是 137/138；清除殘留 FileBox process 後，production DPI 2/2、完整 138/138。第一次失敗不是 code failure，但 test 對環境很敏感。
- 影響：release smoke／CI 若有人開著 FileBox，會得到假失敗；也可能讓 production test 的診斷難以判讀。
- 建議：在 test 開始前檢查 `FileBox` process，若存在以清楚的 test skip／failure 說明；或加入 test-only single-instance identity。不要為了 test 去殺掉使用者正在執行的 FileBox。

## 已驗證通過項目

- build 0 warnings／0 errors；清除殘留 process 後 test 138/138 pass。
- M1：`SelectSendToPromptOwner` 的 null／hidden／visible 三態 helper test 通過；`PromptForSendToOnce` 目前確實使用 helper。
- M2：可見 owner 傳遞、null owner、只提示一次、已安裝跳過、Yes 安裝皆通過。
- M3：`WpfUserDialogBackend` 的無 owner／owner routing 透過 fake `IMessageBoxApi` 測試；production 預設仍使用真正的 `WpfMessageBoxApi` → WPF `MessageBox`。
- 原始 B1：null owner 不再進入 owner overload；shelf hidden 時 owner 保持 null；沒有為了避開例外而顯示 shelf。
- production `--add`、`--manifest`、125% PMv2、S1／S3、功能 A、copy/move、drag data、SendTo、單一實例、版本 metadata、CHANGELOG、README 未退化。
- 沒有實作 S2／S4／S5／S7／S8；沒有恢復自動 peek／背景 polling。

## 未驗證／無法驗證

- **乾淨 profile 的 production 首次啟動 smoke**：仍無法安全隔離真實 `%APPDATA%`，未執行；沒有冒充完成。
- **真正 WPF `MessageBox.Show` modal／owner 視覺行為**：tests 用 fake API，沒有真的開啟 modal；避免 CI 卡住。
- **S1 真實 UI 選單操作、S3 真正 `explorer.exe` 開啟結果**：GUI／profile 驗證缺口。
- **100%／150%／200% 與實體多螢幕 production HWND、真實 Explorer SendTo GUI、完整拖放／熱鍵／托盤／設定 GUI、CPU／記憶體／啟動時間 NFR**：未驗證。

## 建議下一步

1. 修正 M1 call-site test gap：讓 App 首次 prompt 的 owner 選擇有真正的 regression 保護，而不是只測 helper。
2. 修正 production DPI test 的環境隔離，避免既有 FileBox instance 造成假失敗。
3. 在可安全隔離的 Windows profile 做一次 production 無參數首次啟動 smoke；若做不到，保留「未驗證」標示。
4. 目前沒有 functional Blocker／Major；兩個 Minor 都是 test coverage／test isolation，不改變已驗證的 null owner production 行為。
