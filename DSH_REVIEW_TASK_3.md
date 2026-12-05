# DSH 第三輪審查任務：第二輪修正複審

## 角色

你是獨立的審查代理（DSH）。這是第三輪審查：Codex 已修正你第二輪的 B1／M1–M3／m1–m6／n1–n2。請用最高推理深度獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀文件

1. `REVIEW_2.md`：你第二輪的審查報告。
2. `CODEX_REPORT.md`：Codex 的第二輪修正自述；只當線索。
3. `FEATURE_A_SENDTO.md`：功能 A 規格。
4. `DESIGN.md`、`REVIEW_CHECKLIST.md`：原始設計與審查標準。

## 本輪重點

### 1. B1：DPI 定位（最重要）

Codex 声称：

- production `FileBox.exe` 在 PMv2、125% 下：
  - expanded `(1407,393)-(1910,806)`
  - collapsed `(1855,535)-(1910,665)`
- 兩者都在實際 `1920×1200` work area 內。
- 你上次量到的 `1536×960` 是 DPI-unaware virtual work area，不是實際螢幕。

你的任務：

- 確認這台機器實際的 monitor 幾何：
  - `GetMonitorInfo` 的 `rcMonitor`／`rcWork`（實體像素）；
  - `GetDpiForWindow`／`GetDpiForMonitor`；
  - 目前 process 的 DPI awareness（PMv2？）；
  - 實際螢幕是 1920×1200 還是 1536×960。
- 用 **production `FileBox.exe`**、PMv2 方式，量測 expanded／collapsed 的 HWND 矩形。
- 同時檢查：
  - 視窗是否完整落在實際螢幕工作區；
  - WPF DIP 位置是否合理；
  - `SystemParameters.WorkArea` 是否被正確轉換；
  - fallback 是否還會在 100%／150%／多螢幕出界。
- 若 Codex 的說法成立，B1 可視為已修；若實際螢幕是 1536×960 而視窗超出，仍是 Blocker。請用實測數據判斷，不要只看程式碼或 calculator 測試。

### 2. M1：目的地重 capture

- 檢查 `CaptureForegroundBeforeShelf`／`ClearActivationCapture` 是否在每次互動、每次顯示、送出前重新捕捉。
- 驗證流程：架子在 A 開啟 → 保持展開 → 切到 B → 送出，應送到 B 或開資料夾選擇器，不得用 A。
- 確認沒有恢復自動 peek 輪詢；這是按需 capture。
- 檢查新增測試是否真的重現 A→B。

### 3. M2：SendTo 捷徑內容驗證

- `IsInstalled()` 是否讀回 TargetPath／Arguments，與目前 `Environment.ProcessPath` 和 `--add` 比對。
- 舊 target 是否可修復；install menu 是否可用。
- WScript 失敗是否清理半成品 `.lnk`。
- 檢查 stale shortcut 測試。

### 4. M3：復原視窗 X

- `ShowDialog()` 的 null／false／true 是否區分「保留」「還原」「直接關閉」。
- 按 X／Esc 是否保留 journal，不再 `AcknowledgeKeep`。
- 按「保留目前狀態」是否才刪 journal。
- 檢查 RecoveryWindow close 測試。

### 5. 其他

- m1：production-level DPI 測試。
- m2：M1 A→B 回歸測試。
- m3：stale shortcut 測試。
- m4：`--add` 的 `--` 路徑。
- m5：WScript cleanup。
- m6：Completed／Failed／Canceled 無 artifact journal 清理。
- n1：`RestoreRequested` 未使用。
- n2：重複 `failedOutputPath`。

### 6. 回歸

- 功能 A 仍正常：`--add`、`--manifest`、單一實例、SendTo 安裝／移除、無自動彈出。
- 拖入／拖出、複製／移動、熱鍵、托盤、設定沒有回歸。
- build 0 warnings／0 errors；test 數量與結果。
- 新增測試不是 no-op。

## 輸出

建立 `REVIEW_3.md`（不要覆蓋 `REVIEW.md`／`REVIEW_2.md`），格式沿用 `REVIEW_CHECKLIST.md`：

- 結論：`PASS` / `PASS WITH MINOR` / `CHANGES REQUIRED`。
- build/test。
- 發現列表：`[Blocker]`、`[Major]`、`[Minor]`、`[Nit]`。
- 每個 finding 有檔案／行號、重現、預期、實際、影響、建議修法。
- 已驗證通過項目。
- 未驗證／無法驗證項目與原因。
- 建議下一步。

## 禁止

- 不要修改任何程式碼。
- 不要建立 commit／push。
- 不要修改 `REVIEW.md`／`REVIEW_2.md`。
- 唯一允許寫入的檔案是 `REVIEW_3.md`。
- 不要只重複 Codex 報告；每個結論要有程式碼或執行證據。

## 回報

完成後回報協調者：

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- B1 的實測 monitor 幾何與 HWND 數據。
- `REVIEW_3.md` 路徑。
- 未驗證項目。
