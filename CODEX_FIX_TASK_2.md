# Codex 修正任務 2：處理 DSH 第二輪審查

## 背景

DSH 第二輪審查結論：**CHANGES REQUIRED**。

- Blocker：1
- Major：3
- Minor：6
- Nit：2

完整報告：`C:\Users\alanc\Desktop\FileBox\REVIEW_2.md`。請先完整閱讀，不要只依這份摘要。

## 任務

修正以下問題，完成後重新 build/test，更新 `CODEX_REPORT.md`，回報證據。

**不要**修改 `REVIEW.md` 或 `REVIEW_2.md`。**不要**建立 commit。**不要**擴大功能 A 的範圍（仍只做 SendTo，不做 Shell extension）。

## 必須修正（Blocker／Major）

### B1：125% DPI 下 production 仍然出界

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:202-242`（`GetPlacement`），特別是 `:227-238` 的 fallback；`:106-193` 的 `SetExpanded`。
- DSH 實測：125%、1536×960 螢幕，展開視窗 `(1407,362)-(1910,837)`，右側只有約 129 px 可見；收合 `(1855,535)-(1910,665)` 完全在螢幕外。
- 原因：fallback 把 `SystemParameters.WorkArea`（已是實體像素）再乘 `fallbackScale`（1.25），得到 1920×1200，位置因而出界。
- 要求：
  - 不要用「已 scaled 的 `SystemParameters.WorkArea` 再乘 DPI」。
  - 用 `MonitorFromWindow`／`GetMonitorInfo` 取得目前監視器的實體工作區，再依 `GetDpiForWindow`／`VisualTreeHelper.GetDpi` 轉成 DIP；或直接用 DIP 工作區。
  - `Show()` 前確保 HWND 存在；不要用初始 `-10000` 位置去查 monitor。
  - 處理 `DpiChanged`、監視器切換；展開與收合都要完整落在工作區。
  - **production-level 驗證**：用實際 `FileBox.exe --add` 在 125% 啟動，讀 HWND 矩形，展開與收合都要在螢幕內；不要只測 `ShelfPlacementCalculator`。
  - 補一個能重現 fallback 的測試；現有 89 tests 全綠但 production 仍失敗，不能只加 calculator happy path。

### M1：目的地凍結在第一次 capture

- 檔案：`src/FileBox/App.xaml.cs:250-266`（`ShowShelf` 只在 `!IsVisible || !IsExpanded` 時 capture）、`src/FileBox/Services/DestinationResolver.cs:18-57`（`_activationCaptureComplete`）、`:37-41`（`ClearActivationCapture` 無呼叫端）。
- 重現：架子在資料夾 A 開啟 → 保持展開 → 切到 Explorer 資料夾 B → 按送出；實際仍送到 A。
- 要求：
  - 不要讓 destination 在架子整個生命週期只 capture 一次。
  - 每次 `ShowShelf`（包括 `--add`、SendTo、熱鍵）重新 capture 前景 Explorer；或在送出的點擊事件前 capture 真正前景 Explorer。
  - 若無法取得真正前景 Explorer，開資料夾選擇器；不要用舊 capture。
  - `ClearActivationCapture()` 要接到 hide／send 後，或移除這個死 API。
  - 補「capture A → 前景變 B → Resolve 應為 B 或 picker」的回歸測試。
  - 不要恢復自動 peek 輪詢；這是按需 capture，不是背景 peek。

### M2：SendTo 只檢查 `.lnk` 存在，不檢查 target／arguments

- 檔案：`src/FileBox/Services/SendToShortcutService.cs:29-32`（`IsInstalled()` 只 `File.Exists`）、`src/FileBox/App.xaml.cs:514-518`、`src/FileBox/Services/TrayService.cs:127-137`。
- 重現：`%APPDATA%\Microsoft\Windows\SendTo\FileBox.lnk` 指向舊 exe；目前版本仍視為已安裝，install menu 停用，Explorer 會啟動舊 exe。
- 要求：
  - `IsInstalled()` 用 WScript.Shell 讀回 TargetPath／Arguments，與目前 `Environment.ProcessPath` 和 `--add` 比對。
  - 不一致時視為需要修復；install menu 可用；`Install()` 可覆寫。
  - 補 stale shortcut 測試（用 WScript 建立舊 target，再讀回驗證）。
  - 一併處理 m5：WScript 建立失敗時刪除半成品 `.lnk`；`IsInstalled` 內容驗證可避免誤判。

### M3：復原提示按 X 會刪 journal

- 檔案：`src/FileBox/App.xaml.cs:359-375`（`ShowDialog() != true` 就 `AcknowledgeKeep`）、`src/FileBox/Views/RecoveryWindow.xaml.cs`、`RecoveryWindow.xaml`。
- 重現：出現復原提示 → 按右上角 X → journal 被刪，之後不再提示，備份仍在 `.filebox-backup-*`。
- 要求：
  - 只有使用者明確按「保留目前狀態」才 `AcknowledgeKeep`。
  - X／Esc 應保留 journal，下一次啟動仍可選擇還原；必要時顯示確認。
  - `ShowDialog()` 的 null／false／true 要能區分「保留」「還原」「直接關閉」三種狀態。
  - 補 RecoveryWindow close／X 的測試。

## 應該修正（Minor／Nit）

- m1：B1 需要 production-level DPI 測試，不要只測 calculator。
- m2：M1 需要 capture A → foreground B 的回歸測試。
- m3：SendTo 需要 stale shortcut target 測試。
- m4：`--add` 會把任何 `--` 開頭的相對路徑當選項；只把精確已知選項當 option，或支援 `--` 分隔符。
- m5：WScript 失敗 cleanup（與 M2 一起修）。
- m6：`TransferRecoveryService` 只清理 `Prepared` stale journal；Completed／Failed／Canceled 且無 artifact 的 journal 會累積。安全清理並回報。
- n1：`RecoveryWindow.RestoreRequested` 只寫不讀；移除或改由 App 使用。
- n2：`TransferService` 失敗訊息可能重複列出同一個 `failedOutputPath`；統一由 `errorParts` 組一次。

## 驗證要求

1. `dotnet build -c Debug` 成功，0 warnings／0 errors。
2. `dotnet test` 全部通過；新增測試要能抓到 B1／M1／M2／M3。
3. B1：用 production `FileBox.exe` 在 125% 實際量測展開與收合的 HWND 矩形，確認都在工作區內；把數據寫入 `CODEX_REPORT.md`。
4. M1：補 capture A → foreground B 的測試，確認 Resolve 使用 B 或 picker。
5. M2：補 stale shortcut 測試；Install 可修復。
6. M3：補 X 關閉保留 journal 的測試。
7. 更新 `CODEX_REPORT.md`：新增「DSH 第二輪修正」章節，逐項對應 B1／M1–M3／m1–m6／n1–n2，列已修／未修原因。
8. 回報：
   - 狀態。
   - build/test 結果。
   - 每個 Blocker／Major 的修正摘要與檔案。
   - 仍未修正項目與原因。
   - 給 DSH 第三輪複審的重點。

## 限制

- 不要修改工作目錄以外的檔案。
- 不要建立 commit／push。
- 不要修改 `REVIEW.md`／`REVIEW_2.md`。
- 不要恢復自動 peek／背景選取輪詢。
- 不要做 Shell extension；功能 A 仍只做 SendTo。
- 不要靜默覆寫或提前刪除來源。
