# FileBox 打包與 GitHub 發佈流程

## 1. 前置條件

- DSH 最新審查沒有 Blocker／Major。
- 使用者已同意這次發佈。
- 版本已按 `VERSIONING.md` bump，`CHANGELOG.md` 已更新。
- `gh` 已登入（目前帳號：`alanchan20121201-prog`）。
- Copilot CLI 已安裝。
- GitHub repo 已存在，或使用者已確認要建立。

## 2. 重要規則：舊 EXE 不得刪除

**每一次打包都要保留舊版本，不得刪除、覆蓋或清理。**

- 每個版本放在自己的資料夾：
  ```
  artifacts/releases/vX.Y.Z/
    FileBox-vX.Y.Z-win-x64.exe
    FileBox-vX.Y.Z-win-x64.exe.sha256
    release-notes.md
  ```
- 如果 `artifacts/releases/vX.Y.Z/` 已存在，**停止**並回報；不要覆寫。
- 不要執行 `Remove-Item artifacts/releases`、`rm -rf artifacts/releases` 或任何等價清理。
- `dotnet publish` 的輸出目錄（`artifacts/publish/...`）不是封存區，可以被覆蓋；真正要保留的是 `artifacts/releases/`。
- GitHub Release 也只新增，不刪除舊 Release、不覆寫舊 tag。
- `.gitignore` 可忽略 `artifacts/releases/` 的 EXE，避免 repo 膨脹；但本機封存資料夾必須保留。

## 3. 打包步驟

### 3.1 確認版本

```powershell
# 假設版本為 0.1.0
$version = "0.1.0"
$tag = "v$version"
```

### 3.2 Build 與 publish

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release

dotnet publish src/FileBox/FileBox.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o "artifacts/publish/$tag"
```

確認：

- `artifacts/publish/vX.Y.Z/FileBox.exe` 存在。
- 檔案可以啟動。
- 沒有缺 DLL；若 single-file 失敗，保留 publish 資料夾並回報。

### 3.3 放進版本封存區

```powershell
$archive = "artifacts/releases/$tag"
if (Test-Path $archive) { throw "版本 $tag 已存在，停止，不得覆寫。" }
New-Item -ItemType Directory -Path $archive | Out-Null

Copy-Item "artifacts/publish/$tag/FileBox.exe" `
  "$archive/FileBox-$tag-win-x64.exe"

Get-FileHash "$archive/FileBox-$tag-win-x64.exe" -Algorithm SHA256 |
  ForEach-Object { "$($_.Hash)  FileBox-$tag-win-x64.exe" } |
  Set-Content "$archive/FileBox-$tag-win-x64.exe.sha256"
```

- 不要刪除其他版本資料夾。
- 不要把 `FileBox.exe` 直接放在 `artifacts/releases/` 根目錄；一定要有版本資料夾。

### 3.4 Release notes

建立 `artifacts/releases/vX.Y.Z/release-notes.md`：

```markdown
# FileBox vX.Y.Z

## 新功能
- ...

## 修正
- ...

## 已知限制
- ...
```

內容取自 `CHANGELOG.md` 與 `CODEX_REPORT.md`。

### 3.5 GitHub Release

如果 repo 尚未建立，先由使用者確認：

- Repo 名稱（建議 `FileBox`）
- Public 或 private（預設 private）
- 使用哪個 GitHub 帳號（目前 `alanchan20121201-prog`）

建立與發佈：

```powershell
# 首次
gh repo create alanchan20121201-prog/FileBox --private --source . --remote origin --push

# 每次發佈
git add .
git commit -m "Release v$version"
git tag $tag
git push origin main
git push origin $tag

gh release create $tag `
  "artifacts/releases/$tag/FileBox-$tag-win-x64.exe" `
  "artifacts/releases/$tag/FileBox-$tag-win-x64.exe.sha256" `
  --title "FileBox $tag" `
  --notes-file "artifacts/releases/$tag/release-notes.md"
```

- 不要使用 `--clobber` 覆寫已存在的 Release。
- 如果 tag 或 Release 已存在，停止並回報。
- 不要刪除舊 Release。
- 不要 force-push。

### 3.6 驗證

```powershell
gh release view $tag --json tagName,name,assets,url
```

確認：

- tag 正確。
- 上傳了 EXE 與 SHA256。
- 下載連結可用。
- 舊版本的 Release 仍然存在。

## 4. Copilot 打包代理的工作

Copilot 只負責打包與發佈，不改產品程式碼。

任務：

1. 讀 `VERSIONING.md`、`RELEASE_PROCESS.md`、`CHANGELOG.md`。
2. 確認版本與 tag。
3. 執行 build/test/publish。
4. 把 EXE 放進 `artifacts/releases/vX.Y.Z/`。
5. 產生 SHA256 與 release notes。
6. 建立 GitHub Release。
7. 驗證資產。
8. 回報：
   - 版本與 tag
   - build/test 結果
   - EXE 路徑、大小、SHA256
   - GitHub Release URL
   - 舊版本是否完整保留
9. 若 build 失敗、版本已存在、tag 已存在或沒有 GitHub 權限：停止並回報，不要自行改程式碼或刪舊檔。

## 5. 給 Copilot 的硬性限制

- 不得刪除 `artifacts/releases/` 內任何舊版本。
- 不得覆寫已存在的版本資料夾或 GitHub Release。
- 不得修改 `src/` 的產品邏輯；只可更新版本 metadata、`CHANGELOG.md`、release notes。
- 不得 force-push、不得刪除 tag。
- 不得把未經 DSH 審查乾淨的版本發佈。
- 不得把 secrets、憑證或個人資料放進 repo 或 Release。
