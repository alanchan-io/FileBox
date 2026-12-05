# DSH 第二輪審查任務：DSH 修正 + 功能 A（SendTo）

## 角色

你是獨立的審查代理（DSH）。這是第二輪審查：Codex 已修正你第一輪的 B1／M1–M4／Minors，並新增功能 A。請用最高推理深度，獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀文件

1. `DESIGN.md`：原始設計（注意：功能 A 已取代原本的自動彈出行為）。
2. `FEATURE_A_SENDTO.md`：功能 A 的新規格，**優先於** `DESIGN.md` 中與自動彈出衝突的部分。
3. `REVIEW.md`：你第一輪的審查報告；用來確認 B1／M1–M4／m1–m13／n1–n3 是否真的修好。
4. `REVIEW_CHECKLIST.md`：審查清單與嚴重程度定義。
5. `IMPLEMENTATION.md`：實作要求。
6. `CODEX_REPORT.md`：Codex 的自述；只當線索，不當證據。

## 重要行為變更

功能 A 已把產品行為改成：

- **移除**「選取檔案後自動彈出浮動架」。
- 使用者改為：選取檔案 → 右鍵 → **傳送到 → FileBox**。
- 浮動架此時才出現。
- 熱鍵與托盤仍可手動顯示。
- 仍然只記路徑，不複製／移動檔案。

因此：

- 不要因為「沒有自動 peek」而判 Blocker／Major；那是預期變更。
- 但要檢查是否**完全移除**自動彈出：不應再有背景選取輪詢、不應再彈出、設定不應再顯示「自動顯示」選項。
- 若舊的 `autoShow` 設定仍被讀取，應安全忽略，不應崩潰。

## 任務

### 1. 驗證第一輪修正

逐項檢查 `REVIEW.md` 的 B1、M1–M4、m1–m13、n1–n3：

- B1：125% DPI 下浮動架是否完整落在工作區；展開與收合都要量測。
- M1：DestinationResolver 是否只使用真正前景 Explorer；沒有前景時是否開資料夾選擇器。
- M2：覆寫 journal／orphan backup 掃描與啟動復原提示是否真的存在，且不會誤刪。
- M3：取消 + restore 失敗是否回報原目的地未還原與備份位置。
- M4：傳送開始時是否 capture 模式與 `KeepAfterCopy`，結果處理是否使用快照。
- Minors：m1–m13 是否真的修好；至少檢查對應程式碼與測試。
- Nits：n1–n3 是否處理。

### 2. 驗證功能 A

- `FileBox.exe --add <paths...>` 是否正確解析多個路徑、空格、中文、emoji、引號。
- `--manifest <json>` 是否存在且可處理超長清單。
- 單一實例：第二個程序帶 `--add` 時，第一個實例是否收到並加入；舊的 `show` 是否仍運作。
- SendTo 捷徑：
  - 安裝是否在 `%APPDATA%\Microsoft\Windows\SendTo` 建立正確 target／arguments。
  - 移除是否只刪除 FileBox 捷徑。
  - 是否有可注入路徑／abstraction 讓測試不依賴真實使用者環境。
- 使用者流程：
  - 選取檔案 → 右鍵 → 傳送到 → FileBox → 架子展開並顯示項目。
  - 原檔位置不變。
  - 不搶焦點。
  - 選取檔案但沒有右鍵時，不自動彈出。
- 回歸：
  - 熱鍵、托盤、拖入、拖出、複製／移動、設定、單一實例仍正常。
  - 沒有把 `--add` 路徑誤當成一般啟動參數而崩潰。

### 3. 建置與測試

- 執行 `dotnet build -c Debug`，確認 0 warnings／0 errors。
- 執行 `dotnet test`，確認測試數量與結果。
- 檢查新增測試是否真的覆蓋 B1／M1–M4／A，而不是 no-op 或只測 happy path。
- 若測試數量與 `CODEX_REPORT.md` 不一致，列為 finding。

### 4. 靜態與安全檢查

- 沒有網路、遙測、全域 hook。
- 沒有在成功前刪除來源；沒有靜默覆寫。
- 沒有把 `REVIEW.md` 或 `REVIEW_2.md` 改掉。
- 沒有修改工作目錄以外的檔案。
- SendTo 捷徑的 target 是目前的 exe，不是舊路徑。
- 日誌不應記錄完整敏感路徑。

## 輸出

請建立 `REVIEW_2.md`（不要覆蓋 `REVIEW.md`），格式沿用 `REVIEW_CHECKLIST.md`：

- 審查者、日期、版本。
- 結論：`PASS` / `PASS WITH MINOR` / `CHANGES REQUIRED`。
- 建置與測試。
- 發現列表：`[Blocker]`、`[Major]`、`[Minor]`、`[Nit]`。
- 每個 finding 有檔案／行號、重現、預期、實際、影響、建議修法。
- 已驗證通過項目。
- 未驗證／無法驗證項目與原因。
- 建議下一步。

## 禁止

- 不要修改任何程式碼。
- 不要建立 commit／push。
- 不要修改 `REVIEW.md`。
- 唯一允許寫入的檔案是 `REVIEW_2.md`。
- 不要只重複 Codex 報告；每個結論要有程式碼或執行證據。

## 回報

完成後回報協調者：

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_2.md` 路徑。
- 哪些項目因 GUI 自動化不可用而未驗證。
