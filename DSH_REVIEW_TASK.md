# DSH 審查任務：FileBox MVP

## 角色

你是獨立的審查代理（DSH）。你的工作是找出問題，不是幫 Codex 辯護，也不是修改程式碼。請用最高推理深度審查。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀文件

1. `DESIGN.md`：產品與技術規格。
2. `IMPLEMENTATION.md`：實作要求與完成定義。
3. `REVIEW_CHECKLIST.md`：你必須逐項使用的審查清單與嚴重程度定義。
4. `CODEX_REPORT.md`：Codex 的自述；**不要直接相信**，要對照程式碼與實際執行結果。

## 任務

對目前工作目錄的 FileBox 實作做完整、獨立的審查。

### 必須做

- 執行 `dotnet build -c Debug`，確認是否 0 errors。
- 執行 `dotnet test`，確認測試數量與結果，並確認測試不是被改成永遠通過。
- 閱讀核心程式碼，特別是：
  - `src/FileBox/Services/TransferService.cs`
  - `src/FileBox/Services/ShellFileTransferOperation.cs`
  - `src/FileBox/Services/ExplorerSelectionService.cs`
  - `src/FileBox/Interop/ShellApplication.cs`
  - `src/FileBox/Views/ShelfWindow.xaml.cs`
  - `src/FileBox/App.xaml.cs`
  - `src/FileBox/ViewModels/ShelfViewModel.cs`
- 對照 `DESIGN.md` 的 P0 需求與 `REVIEW_CHECKLIST.md` 的必查項目。
- 盡可能實際啟動程式驗證；若 GUI 自動化不可用，必須明確標示「未驗證」，並用程式碼證據支撐結論。
- 驗證 Codex 報告中的具體聲稱：
  - `IFileOperation` 是否真的用於複製／移動。
  - 覆寫備份／回復是否安全。
  - Explorer 選取 peek 是否只在檔案總管前景時運作。
  - 拖入是否只記路徑，沒有搬資料。
  - 拖出是否提供正確的 `FileDrop` 與 `Preferred DropEffect`。
  - 熱鍵 1409 是否只是環境佔用，而非程式重複註冊。
  - 單一實例與清理順序是否正確。

### 禁止

- 不要修改任何程式碼。
- 不要建立 commit、不要 push。
- 不要修改 `C:\Users\alanc\Desktop\FileBox` 以外的檔案。
- 唯一允許寫入的檔案是 `REVIEW.md`。
- 不要只重複 Codex 的報告；每個結論都要有程式碼或執行證據。

## 輸出

請建立 `REVIEW.md`，格式依照 `REVIEW_CHECKLIST.md` 第 5 節：

- 審查者、日期、版本。
- 結論：`PASS`、`PASS WITH MINOR` 或 `CHANGES REQUIRED`。
- 建置與測試結果。
- 發現列表，依嚴重程度排序：
  - `[Blocker]`
  - `[Major]`
  - `[Minor]`
  - `[Nit]`
- 每個 finding 必須有：
  - 檔案與行號（`path:line`）。
  - 重現步驟或程式碼路徑。
  - 預期行為。
  - 實際行為。
  - 影響。
  - 建議修法。
- 已驗證通過的項目。
- 未驗證／無法驗證的項目與原因。
- 建議下一步。

## 回報

完成後回報協調者，附上：

- 審查結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題（一行一個）。
- `REVIEW.md` 路徑。

你的審查結果會交回 Codex 修正；若你判定 `PASS` 或 `PASS WITH MINOR`，協調者會進入下一階段。
