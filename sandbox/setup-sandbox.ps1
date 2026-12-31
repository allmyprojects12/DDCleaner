<#
  setup-sandbox.ps1 — يجهّز كل شيء ويشغّل Windows Sandbox لأداة DDCleaner
  الاستخدام (من طرفية VS في جذر المشروع):
      .\sandbox\setup-sandbox.ps1
#>

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
Write-Host "المشروع: $root" -ForegroundColor DarkGray

# ───────────────────────────── 1) نشر الـexe ─────────────────────────────
Write-Host "[1/4] نشر الأداة كملف تنفيذي مستقل (يعمل بلا .NET)..." -ForegroundColor Cyan
dotnet publish src\DeepCleaner.Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish\cli
if ($LASTEXITCODE -ne 0) { throw "فشل النشر — أصلح الأخطاء المعروضة أعلاه ثم أعد تشغيل السكربت." }
if (-not (Test-Path "publish\cli\deepcleaner.exe")) { throw "لم يُنتج الملف publish\cli\deepcleaner.exe" }

# ───────────────────────── 2) ملفات القواعد للاختبار ─────────────────────────
Write-Host "[2/4] إنشاء مجلدات وملفات الاختبار..." -ForegroundColor Cyan
New-Item -ItemType Directory -Force "$PSScriptRoot\rules-test\dd"  | Out-Null
New-Item -ItemType Directory -Force "$PSScriptRoot\rules-test\prot" | Out-Null

$jsonDdTest = @'
[
  {
    "id": "sandbox.dd-test",
    "name": "مجلد تجربة داخل Sandbox (C:\dd-test)",
    "safety": "safe",
    "reason": "ملفات وهمية للاختبار فقط — ليس لها قيمة",
    "targets": [ { "path": "C:\\dd-test" } ],
    "exclude": [],
    "inUsePolicy": "skip"
  }
]
'@
Set-Content -Path "$PSScriptRoot\rules-test\dd\dd-test.json" -Value $jsonDdTest -Encoding UTF8

$jsonProtected = @'
[
  {
    "id": "sandbox.protected-attempt",
    "name": "محاولة اختراق حماية: C:\Windows (يجب أن تُرفض)",
    "safety": "safe",
    "reason": "قاعدة اختبار عمدًا تطلب مسح مجلد نظام — الطبقة الآمنة يجب أن ترفضها",
    "targets": [ { "path": "C:\\Windows", "ageDays": 0 } ],
    "exclude": [],
    "inUsePolicy": "skip"
  }
]
'@
Set-Content -Path "$PSScriptRoot\rules-test\prot\protected-check.json" -Value $jsonProtected -Encoding UTF8

# ────────── 3) ملف Sandbox (.wsb) بمسارات جهازك الحقيقية ──────────
Write-Host "[3/4] إنشاء ملف التشغيل dd-test.wsb بمسار المشروع الصحيح..." -ForegroundColor Cyan
$wsb = @"
<Configuration>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$root\publish\cli</HostFolder>
      <SandboxFolder>C:\dd</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$root\sandbox</HostFolder>
      <SandboxFolder>C:\ddr</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <Networking>Disable</Networking>
  <LogonCommand>
    <Command>powershell.exe -NoExit -Command "cd C:\dd; Write-Host 'DDCleaner Sandbox READY' -ForegroundColor Green"</Command>
  </LogonCommand>
</Configuration>
"@
Set-Content -Path "$PSScriptRoot\dd-test.wsb" -Value $wsb -Encoding UTF8

# ───────────────────── 4) تشغيل الـSandbox ─────────────────────
Write-Host "[4/4] تشغيل Windows Sandbox..." -ForegroundColor Cyan
Start-Process "$PSScriptRoot\dd-test.wsb"

Write-Host ""
Write-Host "✅ جاهز. انسخ هذه الأوامر داخل نافذة Sandbox:" -ForegroundColor Green
Write-Host @"
--------------------------------------------------------------
New-Item -ItemType Directory -Force C:\dd-test | Out-Null
1..20 | ForEach-Object { "dummy file `$_" | Out-File "C:\dd-test\f`$_.tmp" }
Get-ChildItem C:\dd-test | Measure-Object

C:\dd\deepcleaner.exe scan  --rules C:\ddr\rules-test\dd
C:\dd\deepcleaner.exe clean --rules C:\ddr\rules-test\dd
C:\dd\deepcleaner.exe clean --rules C:\ddr\rules-test\dd --yes
Get-ChildItem C:\dd-test
Get-ChildItem `$env:LOCALAPPDATA\DeepCleaner\Quarantine\files | Measure-Object

C:\dd\deepcleaner.exe restore
Get-ChildItem C:\dd-test | Measure-Object

C:\dd\deepcleaner.exe scan  --rules C:\ddr\rules-test\prot
--------------------------------------------------------------
"@ -ForegroundColor Yellow
