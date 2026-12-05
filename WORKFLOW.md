# FileBox 開發與發佈流程

本文件定義多 agent 協作流程。所有代理都必須遵守。

## 1. 角色

| 角色 | 負責 |
|---|---|
| Coordinator（Claude） | 分派任務、整理審查結果、寫規格／建議、控制版本與流程 |
| Codex | 實作功能、修正 DSH 發現的問題、跑 build/test |
| DSH | 獨立程式碼審查、產品建議審查；只讀，不改程式 |
| Copilot | 打包 EXE、封存舊版、建立 GitHub Release |

## 2. 主循環

1. Coordinator 把需求寫成自包含的任務文件，交給 Codex。
2. Codex 實作，執行 `dotnet build -c Debug`、`dotnet test`，更新 `CODEX_REPORT.md`，回報。
3. Coordinator 把成果交給 DSH 做獨立審查。
4. DSH 寫 `REVIEW_<n>.md`：
   - `PASS`：沒有 Blocker／Major。
   - `PASS WITH MINOR`：只有 Minor／Nit。
   - `CHANGES REQUIRED`：有 Blocker／Major。
5. 若有 Blocker／Major：
   - Coordinator 把 findings 寫成修正任務交回 Codex。
   - Codex 修正、build/test、回報。
   - 再交 DSH 審查。
   - 重複直到沒有 Blocker／Major。
6. 沒有 Blocker／Major 後，進入「建議階段」。

## 3. 建議階段（每次審查乾淨後）

Coordinator 產生 `SUGGESTIONS.md`，內容可以包括：

- 新增功能
- 刪除功能
- 修改現有功能
- UX／效能／安全／維護性改進

每項建議要寫：

- 問題或機會
- 建議做法
- 預期價值
- 粗略成本（人日）
- 風險與替代方案
- 是否與目前產品方向一致

然後把 `SUGGESTIONS.md` 交給 DSH 做「建議審查」：

- 是否技術可行？
- 是否值得做？
- 會不會造成大問題？
- 使用者會不會不喜歡？
- 成本與優先級是否合理？
- 建議：`DO`／`DEFER`／`DROP`／`MODIFY`

DSH 寫 `SUGGESTION_REVIEW.md`，回報 Coordinator。使用者決定要做哪些，才交 Codex 實作。

## 4. 版本與發佈

每次 DSH 審查乾淨，且使用者同意，就可以打包。

- 版本規則見 `VERSIONING.md`。
- 打包與 GitHub 發佈見 `RELEASE_PROCESS.md`。
- 打包由 Copilot 執行，任務規格見 `COPILOT_RELEASE_TASK.md`。
- **舊 EXE 不得刪除**：每個版本都要放進 `artifacts/releases/vX.Y.Z/`，不得覆蓋或清理舊版本。

## 5. 上下文政策

每個 agent 的上下文到約 **40%** 就要壓縮或換新 worker：

- Claude：已設 `CLAUDE_AUTOCOMPACT_PCT_OVERRIDE=40`。
- Codex：已設 `model_post_turn_compact_threshold_percent=40`。
- DSH／Copilot：CLI 沒有公開的百分比門檻；用「每個任務一個新 worker／chat + HANDOFF 摘要」控制。
- 詳細見 `AGENT_CONTEXT_POLICY.md`。

## 6. 主要文件

| 文件 | 用途 |
|---|---|
| `DESIGN.md` | 原始產品／技術設計 |
| `FEATURE_A_SENDTO.md` | 功能 A（SendTo）規格 |
| `REVIEW.md`、`REVIEW_2.md`… | DSH 各輪審查 |
| `CODEX_REPORT.md` | Codex 實作與驗證報告 |
| `SUGGESTIONS.md` | Coordinator 的下一階段建議 |
| `SUGGESTION_REVIEW.md` | DSH 對建議的審查 |
| `VERSIONING.md` | 版本規則 |
| `RELEASE_PROCESS.md` | 打包、封存、GitHub 發佈 |
| `AGENT_CONTEXT_POLICY.md` | 40% 上下文政策 |
| `CHANGELOG.md` | 每個版本的使用者可見變更 |
