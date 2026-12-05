# Copilot 打包與發佈任務

## 角色

你是負責打包與 GitHub 發佈的代理（Copilot）。你不改產品程式碼；你只負責建置、封存、發佈與驗證。

## 前置條件

- DSH 最新審查沒有 Blocker／Major。
- 使用者已同意這次發佈。
- 版本已按 `VERSIONING.md` bump，`CHANGELOG.md` 已更新。
- 已閱讀：
  - `VERSIONING.md`
  - `RELEASE_PROCESS.md`
  - `CHANGELOG.md`
  - 最新 `REVIEW_<n>.md`
  - `CODEX_REPORT.md`

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 任務

1. 確認版本與 tag，例如 `0.1.0` / `v0.1.0`。
2. 執行：
   ```powershell
   dotnet restore
   dotnet build -c Release
   dotnet test -c Release
   dotnet publish src/FileBox/FileBox.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "artifacts/publish/vX.Y.Z"
   ```
3. 確認 `artifacts/publish/vX.Y.Z/FileBox.exe` 存在且可啟動。
4. 建立版本封存資料夾：
   ```
   artifacts/releases/vX.Y.Z/
     FileBox-vX.Y.Z-win-x64.exe
     FileBox-vX.Y.Z-win-x64.exe.sha256
     release-notes.md
   ```
5. 如果 `artifacts/releases/vX.Y.Z/` 已存在：**停止**，不要覆寫。
6. 產生 SHA256。
7. 建立 release notes（從 `CHANGELOG.md` 與 `CODEX_REPORT.md`）。
8. 建立 GitHub Release：
   - 若 repo 尚未存在，先取得使用者確認 repo 名與 public/private；預設 `FileBox`、private。
   - `git tag vX.Y.Z`
   - `git push origin main`
   - `git push origin vX.Y.Z`
   - `gh release create vX.Y.Z <exe> <sha256> --title "FileBox vX.Y.Z" --notes-file <release-notes.md>`
9. 驗證：
   - `gh release view vX.Y.Z --json tagName,name,assets,url`
   - 確認 EXE 與 SHA256 都在。
   - 確認舊版本的 Release 與本機封存仍然存在。

## 舊 EXE 保留規則（硬性）

- **不得刪除、覆蓋、清理任何舊版本 EXE。**
- 不得執行 `Remove-Item artifacts/releases`、`rm -rf artifacts/releases` 或等價操作。
- 不得用 `--clobber` 覆寫已存在的 GitHub Release。
- 不得刪除舊 tag 或舊 Release。
- 如果版本資料夾已存在，停止並回報；不要自行換版本或覆寫。

## 限制

- 不要修改 `src/` 的產品邏輯。
- 只可更新版本 metadata、`CHANGELOG.md`、release notes。
- 不要 force-push。
- 不要把 secrets、憑證、個資放進 repo 或 Release。
- 若 build/test 失敗：停止，回報錯誤；不要自行 hotfix，交回 Codex。

## 回報格式

- 狀態：完成／部分完成／受阻。
- 版本與 tag。
- build/test 結果。
- EXE 路徑、大小、SHA256。
- GitHub Release URL。
- 舊版本是否完整保留（列出 `artifacts/releases/` 內的版本）。
- 任何偏差或限制。
