# DSH 第六輪審查任務：v0.2.0 S1 修改版 + S3

## 角色

你是獨立的審查代理（DSH）。Codex 已完成 v0.2.0 的 S1 修改版與 S3。請獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

- `REVIEW_5.md`：上一輪 PASS。
- `CODEX_TASK_V0_2_0.md`：本輪需求。
- `SUGGESTIONS.md`、`SUGGESTION_REVIEW.md`：S1 修改版與 S3 的來源與限制。
- `CODEX_REPORT.md`：Codex 自述。
- `CHANGELOG.md`、`README.md`。

## 必須驗證

### S1：目的地生命週期

- `Auto`／`ManualOnce`／`Locked` 三態是否真的存在且可區分。
- 手動選擇預設是否為 `ManualOnce`，不是永久鎖定。
- 手動選 B → 送出成功 → 下一次是否回到 `Auto`（跟隨目前資料夾）。
- 勾「保持鎖定」→ 送出成功 → 下一次是否仍是 B；「回到自動」是否清除。
- 全部失敗／取消／手動目的地不存在時，是否保留手動狀態供重試；不得靜默 fallback 到其他資料夾。
- UI 文字是否正確顯示：
  - `送到：自動偵測目前資料夾`
  - `送到：本次：<路徑>`
  - `送到：已鎖定：<路徑>`
- 「變更」選單是否有「跟隨目前資料夾」、「選擇資料夾…」、「保持鎖定」。
- 是否沒有做最近目的地清單。
- 是否沒有恢復自動 peek／背景 selection polling。

### S3：開啟目的地

- 是否記住**最近一次實際成功傳送**的目的地，而不是目前 `_destinationFolder`。
- 按鈕是否只在至少一個成功項目且資料夾仍存在／可存取時可用。
- 按下是否以 `explorer.exe` 開啟；是否不自動開啟、不搶焦點。
- 目的地不存在／UNC 不可用時是否不崩潰、顯示原因或停用。
- 測試是否用注入 launcher，不是真的在 automated test 開 Explorer。
- 是否不影響逐項結果與失敗項目保留。

### 回歸

- build 0 warnings／0 errors；test 數量與結果（Codex 聲稱 131/131）。
- 既有 121 tests、production `--add`／`--manifest`／125% DPI 測試不得退化。
- v0.1.0 功能 A、拖入／拖出、複製／移動、熱鍵、托盤、設定不得退化。
- 版本 metadata 是否為 0.2.0；`CHANGELOG.md` v0.2.0 是否正確。
- 新增測試不是 no-op；是否能抓到「ManualOnce 永久鎖定」與「開錯目的地」回歸。
- 沒有做 S2／S4／S5／S7／S8。

## 輸出

建立 `REVIEW_6.md`（不要覆蓋舊報告）：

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
- 不要修改 `REVIEW.md`／`REVIEW_2.md`／`REVIEW_3.md`／`REVIEW_4.md`／`REVIEW_5.md`。
- 唯一允許寫入的是 `REVIEW_6.md`。
- 不要只重複 Codex 報告。

## 回報

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_6.md` 路徑。
- 未驗證項目。

如果結論是 `PASS` 或只剩不影響功能的未驗證 GUI／網路項目，Coordinator 會進入 v0.2.0 打包。
