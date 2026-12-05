# Codex 修正任務 4：處理 DSH 第四輪 Minor／Nit

## 背景

DSH 第四輪審查結論：**PASS WITH MINOR**。

- Blocker：0
- Major：0
- Minor：2
- Nit：1

完整報告：`C:\Users\alanc\Desktop\FileBox\REVIEW_4.md`。請先完整閱讀。

這輪只剩下測試／驗證缺口與一個 title fallback，不涉及產品行為重寫。不要為了让測試通過而修改產品行為。

## 任務

### m1：補 UI-level activation／pointer-fixed 測試

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:467-487`、`:807-831`、`src/FileBox/App.xaml.cs:216-221`。
- DSH 已確認程式路徑合理，但只有 `DestinationResolverTests`，沒有 WPF `PreviewMouseDown → Activated` 的事件順序測試。
- 要求：
  - 新增一個以真正 `ShelfWindow`（WPF window，不只是 ViewModel）執行的測試，重現：
    1. 先 capture A。
    2. pointer 不移動／不重新進入架子。
    3. 以 activation 或等價方式把前景切到 B（或注入 fake `IExplorerSelectionService` 回傳 B）。
    4. 觸發送出的目的地解析。
  - 斷言：得到 B，或因為取不到真正前景而使用 picker；**不得**得到 A。
  - 另一條：pointer-down 在 activation 前發生時，`UserInteractionStarted` 要捕捉當下前景；activation 不得清掉本次 capture。
  - 可用 `RaiseEvent`、`Window.Show()`、`HwndSource`、fake service；不要只測 `DestinationResolver`。
  - 不要恢復背景 selection polling。
  - 若某部分必須用 production `FileBox.exe` 才能驗證，另外加 production test；做不到就明確記錄限制，不要造假。

### m5：補 100%／150%／多螢幕與真實 SendTo 的驗證（能力範圍內）

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs`、`ShelfPlacementCalculatorTests.cs`、`SendToShortcutServiceTests.cs`。
- 要求：
  - 以可注入的 monitor work area／DPI 補 100%、150%、200%、多螢幕（含負座標、不同工作區、混合 DPI）的 placement matrix 測試；清楚標示這是 calculator／near-production，不是 production HWND。
  - 若環境可以切換縮放或建立虛擬 monitor，才補 production HWND 測試；若不能，於 `CODEX_REPORT.md` 如實標示「未驗證」與原因，不要用 calculator 測試冒充 production。
  - 真實 Explorer「右鍵 → 傳送到 → FileBox」：若你有可用的 GUI automation，完成一次並記錄證據；若沒有，保留 WScript／temp SendTo 分層測試並標示未驗證。不要偽造 GUI 測試。
  - `--manifest` production 已通過，保留，不要退化。

### n1：移除 production test 的中文 title fallback

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:264-280`。
- 要求：
  - 以 `AutomationId="FileBoxShelfWindow"` 為主；找不到時只輸出診斷（process、visible window class／automationId／title），不要再以 `FileBox 暫存架` 字串匹配。
  - 保留標題在診斷輸出中，但不用它判定 shelf。
  - 更新相關測試。

## 驗證要求

1. `dotnet build -c Debug` 成功，0 warnings／0 errors。
2. `dotnet test` 全部通過；新增 m1 測試要能抓到「pointer 固定、foreground 變 B」的回歸，不是 no-op。
3. 既有 107 tests 與 production `--add`／`--manifest`／125% DPI 測試不得退化。
4. 更新 `CODEX_REPORT.md`：
   - 新增「DSH 第四輪修正」章節，逐項對應 m1／m5／n1。
   - 列已修、未修原因、未驗證的 GUI／DPI 項目。
5. 回報：
   - 狀態。
   - build/test 結果（含新增測試數）。
   - 每個 finding 的修正摘要與檔案／行號。
   - 仍未修正／未驗證的項目與原因。
   - 給 DSH 第五輪複審的重點。

## 限制

- 不要修改工作目錄以外的檔案。
- 不要建立 commit／push。
- 不要修改 `REVIEW.md`／`REVIEW_2.md`／`REVIEW_3.md`／`REVIEW_4.md`。
- 不要恢復自動 peek／背景選取輪詢。
- 不要做 Shell extension；功能 A 仍只做 SendTo。
- 不要靜默覆寫或提前刪除來源。
