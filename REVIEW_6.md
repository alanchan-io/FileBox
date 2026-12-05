# FileBox 第六輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）；版本 metadata 為 `0.2.0`
- 結論：**PASS**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 131 tests、131 passed、0 failed、0 skipped。
- 新增測試不是 no-op：
  - 6 個 S1 destination lifecycle／invalid destination 測試。
  - 3 個 S3 open-destination 測試。
  - 1 個 assembly／file metadata 版本測試。
- 既有 121 tests 全部保留；production `--add`、`--manifest`、125% PMv2、功能 A、copy/move、drag data、UI smoke 仍通過。
- 版本 metadata：`Version=0.2.0`、`FileVersion=0.2.0.0`、`AssemblyVersion=0.2.0.0`；`ProductVersionTests` 通過。
- `CHANGELOG.md` 有 v0.2.0 段落；README 已描述三態目的地與開啟目的地。

## S1：Auto／ManualOnce／Locked

### 三態與生命週期

- `DestinationSelectionState` 確實存在 `Auto`、`ManualOnce`、`Locked`（`src/FileBox/Models/DestinationSelectionState.cs:3-8`）。
- 初始狀態為 `Auto`；`ShelfViewModel._destinationState` 是 enum default。
- `ChooseDestination()` 手動選擇後設定 `ManualOnce`，不是 Locked（`ShelfViewModel.cs:484-501`）。
- `ManualOnce` 成功後回 `Auto`：`ApplyTransferResults` 在 `SuccessCount > 0` 且 `WasCanceled == false` 時呼叫 `SetDestinationSelection(Auto, null)`（`:815-824`）。
- `Locked` 成功後保持 Locked；只有 `FollowCurrentDestinationCommand` 或取消勾選才回非鎖定（`:504-515`、`:182-215`）。
- `ManualOnce` 全部失敗、全部取消、部分成功後取消、目的地不存在時均保留；對應測試：
  - `ManualOnce_AllItemsFail_RemainsAvailableForRetry`
  - `ManualOnce_CanceledTransfer_RemainsAvailableForRetry`
  - `ManualOnce_CanceledAfterPartialSuccess_RemainsForRetry`
  - `ManualOnce_MissingDestination_DoesNotFallbackOrTransfer`
- `ManualOnce` 成功後下一次送出使用目前資料夾；測試 `ManualOnce_Success_ReturnsToAutoAndNextSendUsesCurrentFolder` 通過。
- `Locked` 連續送出 B、跟隨目前後送到 C；測試 `Locked_SurvivesSuccess_UntilFollowCurrentFolderIsSelected` 通過。
- 手動目的地不存在時，transfer 與 resolver fallback 皆為 0 次，顯示「不存在／無法存取，請重新選擇」；沒有靜默 fallback。

### UI 文字與選單

- `DestinationText`：
  - Auto：`送到：自動偵測目前資料夾`
  - ManualOnce：`送到：本次：<路徑>`
  - Locked：`送到：已鎖定：<路徑>`
  - 實作於 `ShelfViewModel.cs:164-175`；手動／鎖定路徑測試通過。
- 「變更」ContextMenu 有三項：
  - `跟隨目前資料夾`
  - `選擇資料夾…`
  - `保持鎖定`（checkable，含 tooltip）
  - XAML 在 `ShelfWindow.xaml:378-400`；`OnDestinationMenuClick` 設定 DataContext／PlacementTarget 並開啟（`ShelfWindow.xaml.cs:523-535`）。
- `保持鎖定` 在 Auto 時 disabled（`CanLockDestination` 只在非 Auto 為 true）；ManualOnce 可勾選成 Locked，Locked 取消勾選回 ManualOnce。
- 沒有實作最近目的地清單；XAML 沒有該項目，程式也沒有 recent list。
- 沒有恢復自動 peek／背景 selection polling；`FeatureARegressionTests` 仍確認沒有 `TriggerService`／`AutoShow`／`ExplorerPeekDecisionEngine`。

## S3：開啟最近一次實際成功目的地

- 傳送開始時清除前一批成功目的地（`ShelfViewModel.cs:601-605`）。
- 本次結果至少一個成功時，以本次實際使用的 `destination` 保存（`ApplyTransferResults` `:815-817`），不是之後的 `_destinationFolder`。
- 測試 `OpenDestination_UsesActualSuccessfulDestinationNotCurrentSelection`：成功送到 B 後改選 C，開啟仍呼叫 B；通過。
- 全部失敗時 `CanOpenDestination` 與 command 均 disabled，直接呼叫內部流程也不會啟動 launcher；測試通過。
- 成功後刪除目的地，`RefreshMissingStatesAsync` 會停用；測試 `OpenDestination_DeletedAfterSuccess_IsDisabledWithoutLaunch` 通過。
- `OpenDestinationAsync` 在開啟前再次以背景 `Directory.Exists` 檢查；不存在時顯示原因、不崩潰。
- `ExplorerLauncher` 使用 `explorer.exe` + `ArgumentList` 路徑（`Services/ExplorerLauncher.cs:7-19`）；`ShelfViewModel` 可注入 `IExplorerLauncher`，automated tests 使用 `RecordingExplorerLauncher`，不會真的開啟 Explorer。
- 沒有在傳送完成時自動開啟；只有使用者按「開啟目的地」才呼叫 launcher。
- 不影響逐項結果與失敗項目保留；`LastResults` 與 store 的操作未改動失敗保留邏輯。

## 回歸

- 既有 121 tests 保留，總計 131/131 pass。
- production `FileBox.exe --add` 125% PMv2 expanded／collapsed 測試仍通過。
- production `FileBox.exe --manifest` UIA 清單測試仍通過。
- 功能 A：`--add`、`--manifest`、單一實例、SendTo 安裝／移除、無自動彈出測試仍通過。
- 拖入／拖出、copy/move、熱鍵、托盤、設定：既有 service／UI smoke 測試仍通過；完整 GUI 未重跑。
- 沒有實作 S2（第二熱鍵）、S4（復原移動）、S5（剪貼簿）、S7（移除設定）、S8（虛擬檔案）：
  - `HotkeyService` 仍只有一個熱鍵；沒有 Clipboard 加入入口；沒有 undo；`KeepAfterCopy` 仍存在；沒有 virtual file 路徑處理。
- 沒有新增最近目的地清單；符合本次 S1 修改版的範圍。

## 發現

**無 Blocker、Major、Minor 或 Nit code findings。**

- S1 三態、成功轉換、失敗／取消保留、無效路徑、UI 文字與選單均符合本次要求。
- S3 使用實際成功目的地、注入 launcher、只在使用者按下時開啟、目的地不存在時停用／顯示原因。
- 131 tests 全通過，既有 production 與功能 A 回歸未退化。

## 已驗證通過項目

- build 0 warnings／0 errors；test 131/131。
- S1：Auto／ManualOnce／Locked、ManualOnce 成功回 Auto、Locked 持續、全部失敗／取消／部分成功後取消／目的地不存在保留、UI 文字、選單三項、無 recent list。
- S3：實際成功目的地、全部失敗 disabled、目的地刪除 disabled、注入 launcher、不自動開啟、失敗不 crash。
- 版本 metadata 0.2.0；CHANGELOG v0.2.0；README 使用說明。
- production 125% `--add`、production `--manifest`、功能 A、copy/move、drag data、SendTo、單一實例回歸。

## 未驗證／無法驗證

- **S1 真實 UI 選單的滑鼠操作與視覺外觀**：測試是 ViewModel／XAML smoke 層級，沒有實際開啟 ContextMenu 逐項點擊；程式與 binding 已檢查。
- **S3 真正 `explorer.exe` 的實際開啟結果**：automated tests 使用注入的 `RecordingExplorerLauncher`，沒有真的啟動本機 Explorer；`ExplorerLauncher` 以 `explorer.exe` 實作，屬 GUI 驗證缺口。
- **100%／150%／200% 與實體多螢幕 production HWND**：目前只有 125% production 與 calculator matrix。
- **真實 Explorer 右鍵「傳送到 → FileBox」GUI**：仍只有 WScript／temp SendTo／pipe 分層測試。
- **完整拖入／拖出、熱鍵、托盤、設定的 GUI 回歸**：service／UI smoke 測試通過，未重跑完整 GUI。
- **CPU／記憶體／啟動時間 NFR、正常退出清理**：未以 production 儀器量測。

## 建議下一步

1. v0.2.0 沒有阻擋性的 code finding；可進入打包階段。
2. 打包前若有人力，建議人工點一次 S1 的「變更」選單與 S3「開啟目的地」，確認實際 Explorer 開啟與 UI 文字；這是 GUI 證據，不是目前 code defect。
3. 保留 100%／150%／200%／多螢幕與真實 SendTo GUI 的未驗證標示，不要把它們寫成已驗證。
