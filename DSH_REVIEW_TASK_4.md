# DSH 第四輪審查任務：第三輪 Minor／Nit 修正複審

## 角色

你是獨立的審查代理（DSH）。Codex 已修正你第三輪的 m1–m5／n1–n2。請獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

- `REVIEW_3.md`：你第三輪的報告。
- `CODEX_REPORT.md`：Codex 第三輪修正自述。
- `FEATURE_A_SENDTO.md`、`DESIGN.md`、`REVIEW_CHECKLIST.md`。

## 必須驗證

### m1：pointer 固定在架上、鍵盤切到 Explorer B

- 確認 `ShelfWindow` activation／interaction capture 不會沿用未對應本次 pointer interaction 的舊 A。
- 若取不到真正目前前景，是否使用資料夾選擇器。
- 檢查新增測試是否重現「不改滑鼠位置、foreground 變 B」。
- 不要恢復背景 selection polling。

### m2：復原掃描列舉失敗

- `DiscoverCandidate` 是否回報列舉完整性。
- 列舉失敗時是否保留 journal，不呼叫 `CanSafelyDiscardStaleJournal`。
- 補測試是否真的模擬列舉失敗。

### m3：orphan backup restore

- `Restore()` 是否在 `journal.BackupPath` 缺失時使用 `candidate.BackupArtifacts`。
- 或 `CanRestore` 是否與實際可還原狀態一致。
- orphan backup 測試是否有效。

### m4：`--add --unknown`

- 存在的 `--weird.txt` 仍可作為路徑。
- 不存在的 `--unknown` 是否給清楚錯誤。
- `--` 終止符是否正常。
- 測試是否覆蓋三者。

### m5：production 驗證

- production `FileBox.exe --manifest` 是否真的啟動並加入項目。
- 100%／150%／多螢幕是否仍只有 calculator／near-production；若是，是否如實標示未驗證。
- 真實 Explorer SendTo GUI 是否仍無法驗證；若是，是否如實標示。
- 不要把「無法驗證」誤判為 code defect；但若 Codex 聲稱已驗證，要有證據。

### n1／n2

- n1：定位 log 是否印實際 monitor work area，fallback 有標示。
- n2：production DPI 測試是否不再只靠硬編碼中文標題，或至少有清楚診斷。

### 回歸

- 功能 A：`--add`、`--manifest`、單一實例、SendTo 安裝／移除、無自動彈出。
- 拖入／拖出、複製／移動、熱鍵、托盤、設定。
- build 0 warnings／0 errors；test 數量與結果。
- 新增測試不是 no-op。

## 輸出

建立 `REVIEW_4.md`（不要覆蓋舊報告）：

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
- 不要修改 `REVIEW.md`／`REVIEW_2.md`／`REVIEW_3.md`。
- 唯一允許寫入的是 `REVIEW_4.md`。
- 不要只重複 Codex 報告。

## 回報

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_4.md` 路徑。
- 未驗證項目。

如果結論是 `PASS` 或 `PASS WITH MINOR`，Coordinator 會進入建議階段。
