<#
 File: scripts/validate-v2.ps1
 Description: V2 foundation validation without any database connection
 Parent Dependencies: PowerShell, .NET SDK, optional installed frontend packages
#>
param([switch]$OfflineRunner, [switch]$SkipFrontend, [switch]$NoRestore)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $layers = @('backend/src/Nabz.Domain/V2','backend/src/Nabz.Application/V2','backend/src/Nabz.Infrastructure/V2')
    $violations = Get-ChildItem -LiteralPath $layers -Recurse -Filter '*.cs' | Select-String '\b(DbContext|DbSet|IQueryable|Microsoft\.EntityFrameworkCore|Microsoft\.Data\.SqlClient)\b' | Where-Object { $_.Line -notmatch '^\s*//' }
    if ($violations) { throw "V2 persistence boundary violation: $violations" }
    $boot = Get-ChildItem backend/src/Nabz.V2.Api -Filter '*.cs' | Select-String '(MigrateAsync|Migrate\(|EnsureCreated|EnsureDeleted|SeedAsync)'
    if ($boot) { throw "Forbidden startup schema/data mutation: $boot" }
    if ($NoRestore) { dotnet build backend/Nabz.slnx --no-restore }
    else { dotnet build backend/Nabz.slnx }
    if ($LASTEXITCODE) { throw 'Backend build failed' }
    if ($OfflineRunner) { dotnet run --no-build --project backend/tests/Nabz.V2.Tests/Nabz.V2.Tests.csproj }
    else { dotnet test --no-build backend/tests/Nabz.V2.Tests/Nabz.V2.Tests.csproj }
    if ($LASTEXITCODE) { throw 'V2 tests failed' }
    $generated = (dotnet run --no-build --project backend/src/Nabz.V2.Schema/Nabz.V2.Schema.csproj) -join "`n"
    if ($LASTEXITCODE) { throw 'Offline schema generation failed' }
    $checkedIn = (Get-Content -Encoding utf8 backend/schema/v2-initial.sql) -join "`n"
    if ($generated.Trim() -ne $checkedIn.Trim()) {
        # DDL خروجی مدل است و هیچ داده یا اتصال واقعی ندارد؛ فقط در CI برای بررسی اختلاف چاپ شود.
        if ($env:GITHUB_ACTIONS -eq 'true') {
            Write-Output 'BEGIN V2 GENERATED DDL'
            Write-Output $generated
            Write-Output 'END V2 GENERATED DDL'
        }
        throw 'Generated initial schema differs from checked-in snapshot'
    }
    if (-not $SkipFrontend) {
        Push-Location frontend/my
        try {
            npm.cmd run typecheck:v2
            if ($LASTEXITCODE) { throw 'V2 typecheck failed' }
            npm.cmd run build:v2
            if ($LASTEXITCODE) { throw 'V2 UI build failed' }
        } finally { Pop-Location }
    }
} finally { Pop-Location }
