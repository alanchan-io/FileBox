# Changelog

所有版本按 `VERSIONING.md` 的 `MAJOR.MINOR.PATCH` 規則遞增；舊版本與舊 Release 不會被刪除或覆寫。

## v0.1.0 — 2026-12-05

第一個可發佈版本：MVP + 功能 A（SendTo 右鍵加入）。

### 新功能

- 浮動暫存架：無邊框、置頂、不搶焦點、不顯示在工作列；從檔案總管或桌面拖入檔案／資料夾，只暫存路徑。
- 拖出到檔案總管：支援 `FileDrop` 與 `Preferred DropEffect`，複製／移動由 Windows 處理；拖出後不自動清除架子。
- 複製／移動：使用 `IFileOperation`，支援逐項結果、進度、取消、目的地衝突處理；移動成功才移除架子項目，失敗保留。
- 「送到目前資料夾」：讀取前景檔案總管的資料夾；沒有則開資料夾選擇器；也可以手動「變更」目的地。
- 功能 A：Explorer 右鍵「傳送到 → FileBox」加入暫存架；`--add` 命令列入口；`--manifest` 診斷入口。
- 單一實例：第二次啟動不開第二個常駐，透過 Named Pipe 將檔案加入現有架子。
- 托盤與全域熱鍵 `Ctrl+Alt+Space`：顯示／隱藏架子、設定、清空、退出。
- 設定：預設模式、複製後保留、開機啟動；JSON 設定原子寫入與損壞復原。
- 安全：transfer journal、備份／還原、orphan artifact recovery、不靜默覆寫、不提前刪除來源。
- Per-Monitor V2 DPI、多螢幕定位、長路徑與 Unicode／emoji 檔名。
- 繁體中文 UI；技術術語保留 English。

### 修正（DSH 五輪審查）

- 修正 DPI 工作區換算與 expanded／collapsed 定位；production 125% HWND 實測在 1920×1200 工作區內。
- 修正 destination capture 邊界：pointer 固定在架上、前景切換時不再沿用舊目的地；activation 會清除 stale capture。
- 修正 recovery journal：列舉失敗時保留 journal；orphan backup 可由掃描到的 artifact 還原。
- 修正 `--add` 未知 `--` 參數、`--` 終止符與已存在 `--weird.txt` 路徑判定。
- 修正 SendTo 捷徑 stale target 修復、remove 範圍與 partial cleanup。
- 修正 cancellation／restore 回報、transfer mode snapshot、missing source、conflict handling 等回歸問題。

### 已知限制

- 100%／150%／200% production HWND、實體多螢幕 production 量測尚未執行；目前以 calculator matrix 與 production 125% 實測覆蓋。
- 真實 Explorer「右鍵 → 傳送到 → FileBox」GUI 尚未在本機完成；SendTo 捷徑以 WScript／temp SendTo 分層測試驗證。
- 真實 `%APPDATA%\Microsoft\Windows\SendTo` 安裝／移除未在使用者環境實測。
- 虛擬檔案拖出（Outlook 附件、壓縮檔內部）不在支援範圍。
- 未提供自動更新、安裝程式或 Windows 11 原生右鍵 Shell extension。
- 完整拖入／拖出、熱鍵、托盤、設定的 GUI 回歸與 CPU／記憶體／啟動時間 NFR 尚未以 production 儀器量測。
