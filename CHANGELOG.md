# Changelog

所有版本按 `VERSIONING.md` 的 `MAJOR.MINOR.PATCH` 規則遞增；舊版本與舊 Release 不會被刪除或覆寫。

## v0.2.1 — 2026-12-05

Collapsed 暫存架外觀修正。

### 修正

- 修正 collapsed `44×104` 視窗內 `FileBox`、`拖入` 與計數 badge 被裁切的問題。
- Collapsed pill 改用自己的小 margin，內容列改為 Auto；expanded panel 與 drag overlay 保留原本 12 DIP inset。
- 新增 WPF layout regression，驗證 rotated text、badge 與 panel 的實際／自然尺寸。

### 已知限制

- 本修正維持 collapsed 外框 `44×104` DIP，placement 幾何不需變更。
- 100%／150% production HWND 仍以 calculator matrix 覆蓋；目前 production 實測環境為 125%。

## v0.2.0 — 2026-12-05

目的地狀態與傳送結果確認更新。

### 新功能

- 傳送結果區新增「開啟目的地」；只在最近一次傳送至少有一個成功項目且資料夾仍可存取時啟用。
- 「開啟目的地」使用最近一次實際成功傳送的路徑，不受之後目的地狀態或手動選擇影響。

### 修正

- 手動選擇目的地改為 `ManualOnce`：本次成功後自動回到跟隨目前資料夾，不再永久鎖定。
- 明確區分「自動偵測目前資料夾」、「本次」與「已鎖定」三種目的地狀態。
- 「變更」選單提供「跟隨目前資料夾」、「選擇資料夾…」與明確的「保持鎖定」。
- 全部失敗、取消或手動目的地不存在時保留目前手動狀態供重試；不存在時顯示原因，不靜默改用其他資料夾。
- 修正乾淨首次啟動時 shelf 尚未顯示、SendTo 首次提示 owner 為 null 造成的啟動崩潰。

### 已知限制

- 目的地鎖定只保留於本次 FileBox 執行期間，不寫入設定檔。
- 不做最近目的地清單、背景 Explorer selection polling 或自動彈出。
- 真實 Explorer GUI 的「開啟目的地」外觀仍需人工複驗；launcher 透過注入替身測試，不會在 automated test 開啟本機 Explorer。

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
