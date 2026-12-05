# Agent 上下文政策：40% 壓縮

## 1. 目標

每個 agent 的上下文到達約 **40%** 時，就壓縮或換新 worker，避免上下文過長導致：
- 推理品質下降
- 回應變慢
- 遺忘較早的指示
- 成本上升

## 2. 已設定的 agent

### Claude Code

- 已在 `~/.claude/settings.json` 的 `env` 加入：
  ```json
  "CLAUDE_AUTOCOMPACT_PCT_OVERRIDE": "40"
  ```
- 這是 Claude Code 支援的百分比覆寫；新啟動的 Claude session 會讀取。
- 目前已開啟的 session 可能要重啟才生效。
- JSON 已驗證可解析。

### Codex

- 已在以下兩個 config 加入：
  ```toml
  model_post_turn_compact_threshold_percent = 40
  ```
  - `C:\Users\alanc\.codex\config.toml`
  - `C:\Users\alanc\AppData\Roaming\orca\codex-runtime-home\home\config.toml`
- 已用 `codex --strict-config doctor --json` 驗證兩個 config 的 `config.load` 都是 `ok`。
- 新啟動的 Codex worker 會讀取；已在執行的 worker 可能要重啟。

### DSH（DeepSeek Harness）

- DSH CLI 目前沒有公開的百分比壓縮設定；`dsh --dump-config-schema` 沒有 `compact` 相關 key。
- 做法：每個審查任務用一個自包含的 chat／worker；任務完成就結束，不長期累積上下文。
- 如果同一個 DSH chat 要連續審查多輪，當上下文接近 40% 時，Coordinator 會要求它先寫 `HANDOFF.md`，再開新 chat 接手。

### Copilot

- Copilot CLI 目前只提供 `--context default|long_context`，沒有百分比門檻。
- 做法：每次打包／發佈用一個新的 Copilot worker；打包任務通常短，不需要長期上下文。

### Orca

- Orca 會讀取並顯示 agent 的 context usage（`autoCompactThreshold`、`autoCompactAtTokens`），但沒有找到一個「所有 agent 通用、可設 40%」的公開 CLI 設定。
- 目前以各 agent 自己的設定 + 新 worker 策略處理。
- 若要做「Orca 自動監測 40% 並觸發壓縮」，需要自訂 Orca plugin／hook；列為未來建議，交 DSH 評估。

## 3. 操作協議（所有 agent）

### 3.1 任務要自包含

每個 worker 的任務文件都要有：
- 目標
- 必讀文件
- 限制
- 完成定義
- 回報格式

不要依賴上一個 worker 的對話記憶。

### 3.2 40% 時寫 HANDOFF

當 agent 感覺上下文接近 40%，或 Coordinator 觀察到接近 40%：

1. 寫 `HANDOFF.md`，內容：
   - 目前目標
   - 已完成
   - 未完成
   - 關鍵檔案與行號
   - 已跑過的測試與結果
   - 下一步
   - 風險與注意事項
2. 停止目前 worker（或讓它回報）。
3. Coordinator 用 `HANDOFF.md` 開一個新的 worker／chat。
4. 新 worker 從 `HANDOFF.md` 接手，不依賴舊對話。

### 3.3 不要把關鍵狀態只放在上下文

- 重要決策寫進 repo 的 MD 檔。
- 測試結果寫進 `CODEX_REPORT.md`。
- 審查結果寫進 `REVIEW_<n>.md`。
- 版本與發佈資訊寫進 `CHANGELOG.md`、release notes。
- 這樣即使上下文被壓縮或換 worker，也不會失去狀態。

### 3.4 什麼時候一定要換 worker

- 同一個 agent 已連續處理多個大任務。
- 上下文超過 40%。
- 任務進入新階段（實作 → 審查 → 打包），且新階段不需要舊對話。
- 出現重複、遺忘或推理變慢的跡象。

## 4. 驗證與調整

- Claude：新 session 可用 `/context` 或狀態列觀察使用量；必要時用 `/compact` 手動壓縮。
- Codex：新 worker 會套用 `model_post_turn_compact_threshold_percent = 40`；如行為不符，檢查 config 是否被覆寫。
- DSH／Copilot：以 worker 生命週期控制，任務完成就換新。
- 如果某個 agent 的 40% 設定造成太早壓縮、任務中斷或品質下降，應調高門檻（例如 50%）並記錄原因；不要默默改成 40% 以外的值。

## 5. 未來選項

若要「所有 agent 由 Orca 統一在 40% 自動壓縮」：

- 需要 Orca plugin／hook 監測 context usage，並在 40% 時呼叫對應 agent 的 compact 命令。
- 這牽涉 Orca API、agent 差異、權限與穩定性，成本較高。
- 列為 `SUGGESTIONS.md` 的候選項，交 DSH 評估可行性與價值。
