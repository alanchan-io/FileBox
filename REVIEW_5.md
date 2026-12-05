# FileBox 第五輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）
- 結論：**PASS**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 121 tests、121 passed、0 failed、0 skipped，與 `CODEX_REPORT.md` 一致。
- 新增測試不是 no-op：
  - 2 個真正 `ShelfWindow`／WPF event-level activation tests。
  - 12 個 100%／150%／200%／多螢幕座標／混合 DPI 的 placement matrix cases。
  - production `FileBox.exe --add` 的 125% PMv2 HWND test 仍通過。
  - production `FileBox.exe --manifest` 的 UIA 清單 test 仍通過。

## 第四輪 m1／m5／n1 驗證

### m1：WPF-level activation tests

- 新增 `WpfUiTestHost`：在 STA thread 維護真正的 `System.Windows.Application` 與 theme resources（`tests/FileBox.Tests/WpfUiTestHost.cs:7-149`）。
- `ShelfWindow_PointerDownBeforeActivation_CapturesForegroundBForSend`（`tests/FileBox.Tests/UiSmokeTests.cs:209-351`）：
  1. 先以真正 `DestinationResolver.CaptureForegroundBeforeShelf()` capture A。
  2. 不改 pointer、不重新進入 shelf；把 fake `IExplorerSelectionService.ForegroundContext` 設為 B。
  3. 對真正 `ShelfWindow` 發出 `PreviewMouseDown`，再實際呼叫 `Window.Activate()`。
  4. 經真實 `ShelfViewModel.SendCommand`／`DestinationResolver` 送出。
  5. 斷言 `LastDestination == B`、不等於 A、picker 次數為 0、`activationClearCount == 0`。
- `ShelfWindow_ActivationWithoutPointerCapture_ClearsStaleDestination`（`UiSmokeTests.cs:353-471`）：
  - 先 capture stale A，不經 pointer-down 直接 activation。
  - 斷言 `UserActivated` 使 stale capture 被清除；foreground 不可讀時使用 picker，不能回到 A。
- 這不是只測 `DestinationResolver`：測試建立真正 `ShelfWindow`、使用真正 WPF routed event、真正 `Activate()`，並走真實 ViewModel／resolver。
- 回歸敏感度（以測試設計判斷，不修改程式碼）：
  - 若移除 `PreviewMouseDown` handler 或 `UserInteractionStarted`，第一個 test 的 `interactionStartedCount` 會是 0，失敗。
  - 若 activation 無條件清除本次 pointer capture，第一個 test 的 `activationClearCount` 會是 1 或 destination 不再是 B，失敗。
  - 若沒有 `UserActivated` 清除 stale capture，第二個 test 會把 stale A 當成 destination，失敗。
  - 若 resolver 回到舊 A，第一個 test 的 `LastDestination` 會是 A，失敗。
- 沒有恢復背景 selection polling；`FeatureARegressionTests` 與 assembly 檢查確認 `TriggerService`／`ExplorerPeekDecisionEngine`／`AutoShow` 不存在。

### m5：100%／150%／200%／多螢幕／混合 DPI matrix

- `ShelfPlacementCalculatorTests.DpiAndMultiMonitorPlacementCases`（`ShelfPlacementCalculatorTests.cs:25-53`）有 6 個 monitor 設定 × expanded／collapsed 2 種 = 12 cases：
  - 100% primary：`0,0,1920,1080`、DPI 96。
  - 150% primary：`0,0,2560,1440`、DPI 144。
  - 200% high-density：`0,0,3840,2160`、DPI 192。
  - left monitor negative X：`-1920,0,0,1040`、DPI 120。
  - upper monitor negative X／Y：`-1600,-1200,320,-200`、DPI 144。
  - right monitor positive／mixed desktop：`1920,-200,4480,1240`、DPI 192。
- `Calculate_DpiAndMultiMonitorMatrix_KeepsPhysicalRectInsideWorkArea`（`:85-136`）對每個 case 驗證：
  - `placement.Dpi`；
  - expanded／collapsed 的 physical rect 完整落在 work area；
  - 右緣符合 margin；
  - 垂直置中；
  - DIP 寬高 > 0。
- `Calculate_ClampsOversizedWindowToSmallWorkArea`（`:167-180`）另外驗證 320×240 小工作區的 clamping。
- 這 12 cases 是 **calculator-level**，沒有啟動 production exe、沒有 `GetMonitorInfo`／HWND；`CODEX_REPORT.md` 也明確標示為 calculator／near-production，沒有冒充 production 實測。
- production 125% test 仍以真正 `FileBox.exe --add`、PMv2、`GetWindowRect`／`GetMonitorInfo` 驗證 expanded `1407,362–1910,837`、collapsed `1855,535–1910,665`，兩者都在 1920×1200 工作區內。
- production `--manifest` test 仍以真正 `FileBox.exe --manifest` 啟動，UIA 讀到 `DESIGN.md`、`README.md`、`2 個項目`、`已加入 2 個項目`。
- 100%／150%／200% actual HWND、實體多螢幕、真實 Explorer SendTo GUI 仍如實標示未驗證；目前 probe 只有一個 125% monitor。

### n1：production test 的 shelf 辨識

- `WaitForShelfWindow()` 現在只用 process ID + `AutomationId=FileBoxShelfWindow` 判定 shelf（`ProductionDpiPlacementTests.cs:270-274`）。
- 已移除中文 title equality fallback；`title` 只出現在 diagnostics（`:264-269`）。
- diagnostics 會列出 process、HWND、class、automationId、title；找不到時可直接定位原因。
- **通過。**

## 功能 A 與回歸

- **`--add`**：production test 啟動真正 exe，UIA 找到 shelf；通過。
- **`--manifest`**：production test 啟動真正 exe，UIA 讀到 2 items／status；通過。
- **單一實例**：Named Pipe `NotifyPrimaryAsync`／`NotifyPrimaryAddAsync` 測試通過。
- **SendTo 安裝／移除**：target／arguments／working directory、stale target 修復、remove 範圍、partial cleanup 測試通過。
- **無自動彈出**：`FeatureARegressionTests` 確認 `AutoShow`／`TriggerService`／`ExplorerPeekDecisionEngine` 移除，舊 JSON 被忽略，沒有背景 selection polling。
- **拖入／拖出**：drag data 的 FileDrop／preferred effect、empty path rejection、drag leave/reorder policy 測試通過。
- **複製／移動**：真實 `IFileOperation` 的檔案與 directory tree copy/move（含中文、空白、emoji）測試通過。
- **熱鍵／托盤／設定**：service／UI smoke 測試仍通過；完整 GUI 未重跑。
- **既有 production 125%／manifest**：121 tests 中仍通過，未退化。

## 發現

**無 Blocker、Major、Minor 或 Nit code findings。**

- m1 的 activation／pointer capture 有真正的 `ShelfWindow`／WPF event-level 回歸測試，且測試設計能抓到本次修正的回歸。
- m5 的 12 個 matrix cases 覆蓋要求的 100%／150%／200%、正負座標、不同工作區與不同 DPI；它們明確是 calculator-level，沒有冒充 production。clamping 另有獨立 test。
- n1 只用 AutomationId 判定，title 只作 diagnostics。
- 功能 A 與既有 125%／manifest production 測試仍通過。

## 已驗證通過項目

- build 0 warnings、0 errors；test 121/121 pass。
- m1：`ShelfWindow_PointerDownBeforeActivation_CapturesForegroundBForSend` 與 `ShelfWindow_ActivationWithoutPointerCapture_ClearsStaleDestination` 通過；真正 WPF window／routed event／activation。
- m5：12 個 placement matrix cases、clamping test、production 125% HWND、production manifest test 通過。
- n1：AutomationId-only shelf 辨識、完整 diagnostics。
- 功能 A：`--add`、`--manifest`、單一實例、SendTo 安裝／移除、無自動彈出。
- 回歸：copy/move、drag data／drop policy、settings／UI smoke、journal／recovery。

## 未驗證／無法驗證

- **100%／150%／200% production HWND**：目前機器只有一個 125% monitor，未變更系統縮放；matrix 是 calculator-level。
- **實體多螢幕 production HWND**：matrix 使用注入 work area／負座標，未在實體多螢幕上啟動 exe。
- **真實 Explorer「右鍵 → 傳送到 → FileBox」**：未在使用者真實 `%APPDATA%\Microsoft\Windows\SendTo` 建立捷徑；只有 WScript／temp SendTo／pipe 分層測試。
- **真實 `%APPDATA%` SendTo 安裝／移除**：未修改使用者環境。
- **無自動 peek 的 production GUI 觀察**：由程式碼與 regression tests 確認沒有 TriggerService／AutoShow／背景 polling；沒有實際 Explorer 選取觀察。
- **完整拖入／拖出、熱鍵、托盤、設定 GUI**：service／UI smoke 測試通過，未重跑完整 GUI。
- **CPU／記憶體／啟動時間 NFR、正常退出清理**：未以 production 儀器量測。

## 建議下一步

1. 不需再修改產品程式碼；m1／m5／n1 的第四輪 findings 已解決。
2. 若環境允許，補 100%／150%／200%／實體多螢幕 production HWND 與真實 Explorer SendTo GUI 驗證；這是環境證據缺口，不是目前 code defect。
3. 可進入建議階段；目前沒有 Blocker／Major／Minor。
