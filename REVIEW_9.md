# FileBox 第九輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）；版本 metadata 為 `0.2.0`
- 結論：**PASS**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 140 tests、140 passed、0 failed、0 skipped。
- 既有 138 tests 全部保留；production `--add`、`--manifest`、125% PMv2、S1／S3、功能 A、copy/move、drag data、SendTo、單一實例回歸仍通過。
- 版本 metadata、CHANGELOG、README 仍為 0.2.0。
- 沒有擴大功能範圍，沒有恢復自動 peek／背景 polling。

## M1：owner 過濾移入 service

- `SendToFirstRunPromptService.PromptIfNeeded(Window? shelf)` 接受 nullable shelf，並在 service 內執行：
  - `shelf?.IsVisible == true ? shelf : null`（`src/FileBox/Services/SendToFirstRunPromptService.cs:21-23`）。
- `App.PromptForSendToOnce()` 直接傳 `_shelfWindow`（`src/FileBox/App.xaml.cs:542-543`），不再自己做 owner ternary。
- 沒有 `SelectSendToPromptOwner` 或其他 dead helper；production 只有 service 的過濾路徑，沒有可直接繞過的 owner 參數。
- 新測試：
  - null shelf：`PromptIfNeeded_UnpromptedAndMissing_ShowsNoOwnerPromptOnlyOnce` 以 null 驗證無 owner。
  - hidden shelf：`SendToFirstRunPromptService_HiddenShelf_UsesNullOwner` 建立未顯示 Window，斷言 dialog owner 為 null。
  - visible shelf：`SendToFirstRunPromptService_VisibleOwner_PassesSameOwnerToDialog` 建立可見 Window，斷言 dialog owner 是同一個 instance。
- 若 service 過濾被移除，hidden 測試會把 hidden shelf 當 owner，assertion 失敗；若 visible 被誤過濾，visible 測試失敗。
- 沒有為了避開 null owner 而顯示 shelf；首次 prompt 仍不自動彈出。
- **通過。**

## M2：production test isolation

- `ProductionDpiPlacementTests` 兩個 production tests 在啟動 exe 前都呼叫 `ProductionTestGuard.EnsureNoExistingFileBoxInstance()`（`ProductionDpiPlacementTests.cs:23`、`:144`）。
- Guard 使用 `Process.GetProcessesByName("FileBox")`；只偵測、不終止任何 FileBox process（`ProductionTestGuard.cs:7-26`）。
- 有既有 instance 時，錯誤訊息是：
  `FileBox is already running (PID 31292); close it before running production tests.`
  （PID 去重、排序；本輪用受控 PID 實測）。
- 本輪用受控 FileBox process 實測：
  - production filter 兩個 tests 立即失敗並顯示上述 PID 訊息；
  - 受控 process 沒有被 test 殺掉，仍保持執行；
  - 外層 cleanup 才終止受控 process。
- 清除 controlled process 後，production `--add`／`--manifest`／125% DPI 2/2 pass；完整 suite 140/140 pass。
- 沒有 test-only instance identity，production single-instance 行為未改變。
- **通過。**

## M3：production adapter

- `WpfUserDialogBackend` 仍使用 internal `IMessageBoxApi`；production 預設 `new WpfMessageBoxApi()`（`WpfUserDialogBackend.cs:9-17`）。
- `WpfMessageBoxApi` 是唯一直接呼叫 WPF `MessageBox.Show` 的 production 類別；無 owner／owner overload 各自映射（`:70-102`）。
- `WpfUserDialogBackend_RoutesEachOverloadToMatchingMessageBoxApi` 以 fake API 驗證：
  - 無 owner → 無 owner API。
  - owner → owner API，owner 正確。
- 測試不開 modal；production 仍使用真正的 WPF `MessageBox`，沒有為測試改變使用者行為。
- **通過。**

## Review EXE smoke

- `artifacts/publish/v0.2.0-review/FileBox.exe` 存在，FileVersion `0.2.0.0`、ProductVersion `0.2.0+0387c60dde951fbb93b906871b054009aed0818a`、Size `77,750,733` bytes、SHA256 `43BFD2BD1AB0531F2527C66B3A1483DA6D87C2D44BA6F7C1F86CFDA43CF12577`，與 `CODEX_REPORT.md` 一致；不是正式 release artifact。
- 本輪獨立以 review EXE `--add DESIGN.md README.md` 啟動：
  - process 保持執行；
  - UIA 找到 `AutomationId=FileBoxShelfWindow`、name `FileBox 暫存架`；
  - 驗證後終止該 smoke process。
- Codex 另記錄無參數 current-profile smoke：程序保持執行並顯示首次 SendTo prompt，沒有 `ArgumentNullException`／「FileBox 無法啟動」；該次沒有回答 prompt，因此沒有透過 smoke 安裝 SendTo 或更新 `SendToPromptShown`。
- 隔離乾淨 profile 的 production smoke 仍未執行，原因是無法安全隔離真實 `%APPDATA%`；如實保留此限制。

## 發現

**無 Blocker、Major、Minor 或 Nit code findings。**

- M1 的 owner 過濾確實在 service 內，App 直接傳 `_shelfWindow`；null／hidden／visible 都有測試，hidden shelf 當 owner 的回歸會被抓到。
- M2 的 existing-instance precondition 有實際受控 PID 證據：清楚訊息、不殺 process；無衝突時 production tests 2/2。
- M3 的 production adapter 仍路由到真正的 WPF `MessageBox`；fake API 只驗證 overload routing，不改變 product。
- 140/140 tests pass；既有 tests 與 v0.2.0 功能未退化。

## 已驗證通過項目

- build 0 warnings／0 errors；test 140/140。
- M1：service owner filter、App direct `_shelfWindow`、null／hidden／visible tests、無 dead helper、無自動顯示 shelf。
- M2：existing-instance guard、PID 診斷、不殺既有 process、無衝突 production tests 2/2、完整 140/140。
- M3：adapter routing、production `WpfMessageBoxApi`、null owner 不再傳給 WPF owner overload。
- Review EXE：版本／大小／SHA256 與報告一致；獨立 `--add` smoke 找到 shelf；無參數 current-profile smoke 有 Codex 記錄。
- S1／S3、功能 A、copy/move、drag data、SendTo、單一實例、版本 0.2.0 未退化。
- 沒有實作 S2／S4／S5／S7／S8；沒有恢復自動 peek／背景 polling。

## 未驗證／無法驗證

- **乾淨 profile 的 production 首次啟動 smoke**：仍無法安全隔離真實 `%APPDATA%`；沒有冒充完成。
- **真正 WPF `MessageBox.Show` modal／owner 視覺行為**：automated tests 使用 fake API；沒有真的開啟 modal，避免 CI 卡住。
- **S1 真實 UI 選單操作、S3 真正 `explorer.exe` 開啟結果**：GUI／profile 驗證缺口。
- **100%／150%／200% 與實體多螢幕 production HWND、真實 Explorer SendTo GUI、完整拖放／熱鍵／托盤／設定 GUI、CPU／記憶體／啟動時間 NFR**：未驗證。
- **無參數 smoke 的實際 prompt 互動**：只確認 current-profile process 保持執行／Codex 記錄；沒有回答 prompt 或隔離 profile。

## 建議下一步

1. v0.2.0 沒有阻擋性的 code finding；可進入重新打包。
2. 若可安全隔離 Windows profile，補一次 clean-profile 無參數首次啟動 smoke；若不行，保留目前未驗證標示。
3. 保留 100%／150%／200%／多螢幕、真實 SendTo GUI、S1／S3 GUI 的未驗證標示，不要寫成已 production 驗證。
4. 本輪不需要再修改程式碼。
