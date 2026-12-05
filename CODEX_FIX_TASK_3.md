# Codex 修正任務 3：處理 DSH 第三輪 Minor／Nit

## 背景

DSH 第三輪審查結論：**PASS WITH MINOR**。

- Blocker：0
- Major：0
- Minor：5
- Nit：2

B1 已確認是上一輪 DPI 量測誤判；production 125% 的展開／收合都在 1920×1200 工作區內，**不要重寫 DPI 邏輯**，保留 `ProductionDpiPlacementTests`。

完整報告：`C:\Users\alanc\Desktop\FileBox\REVIEW_3.md`。請先完整閱讀。

## 任務

修正以下項目，完成後 build/test，更新 `CODEX_REPORT.md`，回報。

不要修改 `REVIEW.md`／`REVIEW_2.md`／`REVIEW_3.md`。不要建立 commit。不要擴大功能 A 範圍。

### m1：pointer 固定在架子上、鍵盤切到 Explorer B 時，目的地仍可能用舊 A

- 檔案：`src/FileBox/App.xaml.cs:216-219`、`src/FileBox/Views/ShelfWindow.xaml.cs:460-481`、`src/FileBox/Services/DestinationResolver.cs:52-69`。
- 要求：
  - 若這次「送出」沒有本次 interaction 的 capture，且無法讀到真正目前前景 Explorer，使用資料夾選擇器；不要沿用可能過期的 `_capturedForegroundFolder`。
  - 或在架子 activated 時，若 capture 可能過期，重新取得前景。
  - 補 UI-level／service-level 測試：capture A → 不改滑鼠位置 → foreground 變 B → 送出，應為 B 或 picker，不得為 A。
  - 不要恢復背景 selection polling。

### m2：復原掃描遇到目錄列舉失敗時，可能刪除不應刪的 terminal journal

- 檔案：`src/FileBox/Services/TransferRecoveryService.cs:193-233`、`:57-85`。
- 要求：
  - `DiscoverCandidate` 回傳「列舉是否完整」。
  - 列舉失敗（ACL／IO）時，`Scan` 保留 journal，不要呼叫 `CanSafelyDiscardStaleJournal`。
  - 補測試：Completed／Failed journal + destination 列舉失敗 → journal 保留。
  - 不要在列舉失敗時假裝沒有 artifact。

### m3：`Restore()` 只使用 journal.BackupPath，沒有使用 candidate.BackupArtifacts

- 檔案：`src/FileBox/Services/TransferRecoveryService.cs:87-100`、`src/FileBox/Models/TransferJournal.cs:37-45`。
- 要求：
  - `Restore` 在 `journal.BackupPath` 為 null／不存在時，使用掃描出的 `candidate.BackupArtifacts`。
  - 或讓 `CanRestore` 與實際可還原的備份一致；不要顯示可按但一定失敗的按鈕。
  - 補 orphan backup 測試。

### m4：`--add --unknown` 被當成路徑

- 檔案：`src/FileBox/Services/CommandLineParser.cs:31-53`、`:115-119`。
- 要求：
  - 保留「存在的 `--weird.txt` 可作為路徑」的行為（第二輪要求）。
  - 若 `--add` 後的 token 以 `--` 開頭且不存在為檔案／資料夾，回報清楚的「未知參數或無效路徑」錯誤。
  - 支援 `--` 終止符。
  - 補測試：存在的 `--weird.txt`、不存在的 `--unknown`、`--` 終止符。

### m5：補 production-level 驗證（能力範圍內）

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs`、`ShelfPlacementCalculatorTests.cs`、`SendToShortcutServiceTests.cs`。
- 要求：
  - 在可行的範圍內補 100%／150%／多螢幕的 production 或接近 production 的 HWND 測試；若無法切換系統縮放，明確記錄測試限制，不要造假。
  - 補 `--manifest` 以 production `FileBox.exe` 啟動的測試；若命令列長度允許，實際建立 manifest、啟動、確認項目加入。
  - 真實 Explorer「右鍵 → 傳送到 → FileBox」若 GUI automation 不可用，保留分層測試並在 `CODEX_REPORT.md` 標示未驗證；不要偽造 GUI 測試。
  - 不要為了讓測試通過而修改產品行為。

### n1：ShelfWindow 定位 log 印錯工作區

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:261-265`。
- 要求：log 印出實際使用的 monitor work area；若用 fallback，標示 fallback 與原因。不要在成功時仍印 `fallbackWorkArea`。

### n2：ProductionDpiPlacementTests 硬編碼中文視窗標題

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:162-167`。
- 要求：改用 process + window class／automation name 尋找 shelf；保留標題 fallback，但標題變更時不要只得到「找不到」而沒有診斷。

## 驗證要求

1. `dotnet build -c Debug` 成功，0 warnings／0 errors。
2. `dotnet test` 全部通過；新增測試要能抓到 m1／m2／m3／m4，不是 no-op。
3. B1 的 production DPI 測試仍通過；不要退化。
4. 更新 `CODEX_REPORT.md`：
   - 新增「DSH 第三輪修正」章節，逐項對應 m1–m5／n1–n2。
   - 列已修、未修原因、未驗證的 GUI 項目。
5. 回報：
   - 狀態。
   - build/test 結果。
   - 每個 Minor／Nit 的修正摘要與檔案。
   - 仍未修正／未驗證的項目。
   - 給 DSH 第四輪複審的重點。

## 限制

- 不要修改工作目錄以外的檔案。
- 不要建立 commit／push。
- 不要修改 `REVIEW.md`／`REVIEW_2.md`／`REVIEW_3.md`。
- 不要恢復自動 peek／背景選取輪詢。
- 不要做 Shell extension；功能 A 仍只做 SendTo。
- 不要靜默覆寫或提前刪除來源。
