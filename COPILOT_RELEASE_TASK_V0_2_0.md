# Copilot 打包與發佈任務：FileBox v0.2.0

## 角色

你是負責打包與 GitHub 發佈的代理（Copilot）。你不改產品程式碼；只負責建置、測試、封存、發佈與驗證。

## 已由使用者確認的決策

- 版本：`0.2.0`；tag：`v0.2.0`。
- Repo 已存在：`alanchan20121201-prog/FileBox`（Public）。
- 這次只新增 v0.2.0，不刪除、不覆寫 v0.1.0 的 Release、tag、EXE。
- 發佈內容：S1 目的地狀態修改版 + S3 開啟目的地。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

1. `VERSIONING.md`
2. `RELEASE_PROCESS.md`
3. `CHANGELOG.md`
4. `REVIEW_9.md`（DSH 最新審查，必須 PASS 或只剩不影響功能的未驗證項目）
5. `CODEX_REPORT.md`
6. `COPILOT_RELEASE_TASK.md`

## 前置檢查

1. `gh auth status` 顯示 `alanchan20121201-prog`。
2. repo `alanchan20121201-prog/FileBox` 存在且 Public。
3. `artifacts/releases/v0.2.0/` **不存在**；若存在，立即停止，不要覆寫。
4. tag `v0.2.0` 不存在；Release `v0.2.0` 不存在；若存在，立即停止。
5. `src/FileBox/FileBox.csproj` 為 `<Version>0.2.0</Version>`、`<FileVersion>0.2.0.0</FileVersion>`、`<AssemblyVersion>0.2.0.0</AssemblyVersion>`；`CHANGELOG.md` 有 v0.2.0 段落。
6. `REVIEW_9.md` 結論為 `PASS`；若有 `CHANGES REQUIRED` 或 Blocker／Major，停止。
7. 執行 build／test 前確認沒有既有 `FileBox` process；production tests 會偵測既有 instance 並清楚失敗。不要為了 test 殺掉使用者正在執行的 FileBox；請先回報或等待使用者關閉。

## 任務

### 1. Build 與 test

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
```

- 必須 0 warnings／0 errors；測試全通過。若失敗：停止，回報完整錯誤，不要 hotfix。

### 2. Publish

```powershell
dotnet publish src/FileBox/FileBox.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o "artifacts/publish/v0.2.0"
```

- 確認 `artifacts/publish/v0.2.0/FileBox.exe` 存在。
- 先做 `--add` smoke：以 `--add <temp file>` 啟動，UIA 找到 `AutomationId=FileBoxShelfWindow`，程序保持運行，然後正常停止。
- 再做無參數首次啟動 smoke（針對剛修好的 B1）：
  1. 備份 `%APPDATA%\FileBox\settings.json` 到臨時目錄（若存在）。
  2. 啟動 published EXE，不帶參數。
  3. 等待視窗；若有 SendTo 首次提示，使用 UIA 選擇「否」或按 Esc，不要安裝 SendTo。
  4. 確認程序沒有出現「FileBox 無法啟動」fatal dialog、仍保持運行；然後停止程序。
  5. 還原備份的 settings.json；若原本不存在，移除測試產生的 settings.json。
  - 若無法安全隔離／還原 `%APPDATA%`，跳過並在報告標示「未驗證」，不要造假。
- 若 launch 失敗，停止並回報完整 log。

### 3. 封存（不得刪除舊版本）

```powershell
$archive = "artifacts/releases/v0.2.0"
if (Test-Path $archive) { throw "版本 v0.2.0 已存在，停止，不得覆寫。" }
New-Item -ItemType Directory -Path $archive | Out-Null
Copy-Item "artifacts/publish/v0.2.0/FileBox.exe" "$archive/FileBox-v0.2.0-win-x64.exe"
Get-FileHash "$archive/FileBox-v0.2.0-win-x64.exe" -Algorithm SHA256 |
  ForEach-Object { "$($_.Hash)  FileBox-v0.2.0-win-x64.exe" } |
  Set-Content "$archive/FileBox-v0.2.0-win-x64.exe.sha256"
```

- 不要刪除、覆寫、清理 `artifacts/releases/` 內任何舊版本。
- 不要執行 `Remove-Item artifacts/releases`、`rm -rf artifacts/releases` 或等價操作。

### 4. Release notes

建立 `artifacts/releases/v0.2.0/release-notes.md`，內容取自 `CHANGELOG.md` v0.2.0 段落，至少包含：

- 新功能（S3 開啟目的地）
- 修正（S1 目的地狀態）
- 已知限制
- SHA256 驗證方式

### 5. Git commit、push、tag

```powershell
git add .
git commit -m "Release v0.2.0"
git push origin main
git tag v0.2.0
git push origin v0.2.0
```

- 不要 force-push。
- 不要刪除或移動 `v0.1.0` tag。
- 若 tag 已存在：停止，不要覆寫。
- 若 `git commit` 因身份未設定失敗：停止並回報。

### 6. GitHub Release

```powershell
gh release create v0.2.0 `
  "artifacts/releases/v0.2.0/FileBox-v0.2.0-win-x64.exe" `
  "artifacts/releases/v0.2.0/FileBox-v0.2.0-win-x64.exe.sha256" `
  --title "FileBox v0.2.0" `
  --notes-file "artifacts/releases/v0.2.0/release-notes.md"
```

- 不要使用 `--clobber`。
- 若 Release 已存在：停止，不要覆寫。

### 7. 驗證

```powershell
gh release view v0.2.0 --json tagName,name,assets,url
gh release view v0.1.0 --json tagName,name,assets,url
```

確認：

- v0.2.0 tag 正確，assets 包含 EXE 與 `.sha256`。
- v0.1.0 Release 與 assets 仍然存在。
- `artifacts/releases/` 同時有 v0.1.0 與 v0.2.0，舊版檔案未被刪除。
- 下載 v0.2.0 asset 到臨時目錄，重新計算 SHA256，與本機檔一致。
- 下載的 EXE 可啟動（UIA 找到 `FileBoxShelfWindow`）。

## 硬性限制

- 不得修改 `src/` 的產品邏輯。
- 只可更新版本 metadata、`CHANGELOG.md`、release notes；本任務已準備好，請勿大改。
- 不得刪除、覆寫任何舊版本 EXE、tag 或 Release。
- 不得 force-push。
- 不得把 secrets、憑證、個資放進 repo 或 Release。
- 不得把未經 DSH 審查乾淨的版本發佈。

## 回報格式

- 狀態：完成／部分完成／受阻。
- 版本與 tag、commit。
- build／test 結果（測試數）。
- EXE 路徑、大小、SHA256。
- GitHub Release URL。
- `artifacts/releases/` 內的版本清單。
- v0.1.0 是否完整保留。
- 下載驗證結果。
- 任何偏差或限制。
