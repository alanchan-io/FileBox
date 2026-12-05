# DSH 第十輪審查任務：v0.2.1 collapsed layout 修正

## 角色

你是獨立的審查代理（DSH）。Codex 已修正 collapsed 暫存架文字被裁切，並 bump 到 v0.2.1。請獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

- `REVIEW_9.md`：上一輪 PASS。
- `CODEX_FIX_TASK_8.md`：本輪要求。
- `CODEX_REPORT.md`：Codex 自述。
- `CHANGELOG.md`、`README.md`。

## 背景

使用者提供截圖：collapsed pill 內 `FileBox`、`拖入` 被裁切，只剩 badge `1` 完整。根因是 root `Grid Margin="12"` 讓 `44x104` collapsed window 只剩約 `20x80`，加上 `CollapsedPanel Width=32` 與 `*` rows 壓縮旋轉文字。Codex 已把 margin 限制在 expanded／drop overlay，collapsed panel 改為 `32x96`、三個 Auto rows。

目前已關閉使用者現有的 FileBox v0.2.0 process，production tests 應可跑完整 suite。

## 必須驗證

### Layout

- `CollapsedPanel` 是否為 `32x96` DIP（或等價可容納內容的尺寸）。
- collapsed 內容是否使用 Auto rows（或等價），`FileBox`／`拖入` 實際高度是否等於未受限制的 desired height，沒有被裁切。
- collapsed window 是否仍為 `44x104` DIP；125% 下是否約 `55x130`。
- expanded panel 的 margin／layout／shadow 是否沒有退化；expanded 內容寬度是否仍正確。
- drop overlay／expanded 的 margin 是否正確；collapsed 不應再被 root margin 壓縮。
- 是否有 WPF 實尺寸測試能抓到舊的 `80 DIP` panel 裁切；測試不是 no-op。
- 以自己的 WPF 量測或 production smoke 確認 `FileBox`、`拖入`、badge 都完整可見；不要只相信 Codex 的數字。

### 回歸

- build 0 warnings／0 errors。
- test 數量與結果：Codex 聲稱非-production 140/140；完整 suite 142 tests，需在沒有既有 FileBox process 時 142/142。
- production `--add`／`--manifest`／125% DPI 不得退化。
- v0.2.0 的 S1／S3、功能 A、copy/move、drag data、SendTo、單一實例不得退化。
- 版本 metadata 為 0.2.1；`CHANGELOG.md` 有 v0.2.1 修正段落；README 如實。
- 沒有擴大功能、沒有恢復自動 peek／背景 polling。

### 視覺

- 若可做 screenshot／UIA，確認 collapsed pill 的文字沒有裁切；若不能，至少用 WPF measure 與 production HWND 尺寸證明。
- 不要用「已修正」文字代替實際量測。

## 輸出

建立 `REVIEW_10.md`（不要覆蓋舊報告）：

- 結論：`PASS` / `PASS WITH MINOR` / `CHANGES REQUIRED`。
- build/test。
- findings：Blocker／Major／Minor／Nit。
- 每個 finding 的檔案／行號、重現、預期、實際、影響、建議。
- 已驗證通過項目。
- 未驗證項目與原因。
- 建議下一步。

## 禁止

- 不要修改程式碼。
- 不要建立 commit／push。
- 不要修改 `REVIEW.md`～`REVIEW_9.md`。
- 唯一允許寫入的是 `REVIEW_10.md`。
- 不要只重複 Codex 報告。

## 回報

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_10.md` 路徑。
- 未驗證項目。

如果結論是 `PASS`，Coordinator 會打包 v0.2.1。
