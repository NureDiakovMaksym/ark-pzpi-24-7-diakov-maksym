param(
    [string]$Base = "http://localhost:5086/api",
    [switch]$RequireLlm
)

$ErrorActionPreference = "Stop"
$script:PassedCount = 0

function Check {
    param([bool]$Condition, [string]$Name)

    if (-not $Condition) {
        throw "FAIL: $Name"
    }

    $script:PassedCount++
    Write-Host "PASS: $Name" -ForegroundColor Green
}

function Api {
    param(
        [string]$Method,
        [string]$Path,
        $Body = $null,
        $Headers = @{},
        [int]$Expected = 200
    )

    $params = @{
        Method = $Method
        Uri = "$Base$Path"
        Headers = $Headers
        UseBasicParsing = $true
        ErrorAction = "Stop"
        TimeoutSec = 90
    }

    if ($null -ne $Body) {
        $params.ContentType = "application/json"
        $params.Body = $Body | ConvertTo-Json -Depth 10
    }

    $data = $null

    try {
        $response = Invoke-WebRequest @params
        $status = [int]$response.StatusCode

        if ($response.Content) {
            $data = $response.Content | ConvertFrom-Json
        }
    }
    catch {
        if ($null -eq $_.Exception.Response) {
            throw
        }

        $status = [int]$_.Exception.Response.StatusCode
    }

    Check ($status -eq $Expected) `
        "$Method $Path -> $Expected (actual: $status)"

    return $data
}

try {
    Write-Host "`n=== HEALTH ===" -ForegroundColor Cyan

    $null = Api GET "/health"
    $null = Api GET "/health/db"

    Write-Host "`n=== AUTHENTICATION ===" -ForegroundColor Cyan

    $admin = Api POST "/auth/login" @{
        email = "admin@leakguard.local"
        password = "LeakGuardAdmin2026!"
    }

    $ah = @{
        Authorization = "Bearer $($admin.accessToken)"
    }

    Check ($admin.role -eq "Admin") "Admin role"
    Check (-not [string]::IsNullOrWhiteSpace($admin.accessToken)) "Admin JWT issued"

    $suffix = [guid]::NewGuid().ToString("N").Substring(0,8)

    $credentials = @{
        name = "Smoke Operator $suffix"
        email = "smoke-$suffix@leakguard.local"
        password = "SmokeTest2026!"
    }

    $operator = Api POST "/auth/register" $credentials @{} 201

    Check ($operator.role -eq "Operator") "Default registration role"

    $null = Api POST "/auth/register" $credentials @{} 409

    $operator = Api POST "/auth/login" @{
        email = $credentials.email
        password = $credentials.password
    }

    $oh = @{
        Authorization = "Bearer $($operator.accessToken)"
    }

    $null = Api POST "/auth/login" @{
        email = $credentials.email
        password = "WrongPassword"
    } @{} 401

    $null = Api GET "/auth/me" $null $oh
    $null = Api GET "/auth/me" $null $ah
    $null = Api GET "/containers" $null @{} 401
    $null = Api GET "/admin/users" $null $oh 403
    $null = Api GET "/admin/users" $null $ah
    $null = Api GET "/admin/stats" $null $ah

    Write-Host "`n=== USER ADMINISTRATION ===" -ForegroundColor Cyan

    $operatorId = $operator.userId

    $null = Api PUT "/admin/users/$operatorId/access" @{
        role = "Operator"
        isActive = $false
    } $ah

    $null = Api GET "/auth/me" $null $oh 401

    $null = Api PUT "/admin/users/$operatorId/access" @{
        role = "Operator"
        isActive = $true
    } $ah

    $operator = Api POST "/auth/login" @{
        email = $credentials.email
        password = $credentials.password
    }

    $oh = @{
        Authorization = "Bearer $($operator.accessToken)"
    }

    $null = Api GET "/auth/me" $null $oh

    Write-Host "`n=== SYSTEM SETTINGS ===" -ForegroundColor Cyan

    $oldSettings = Api GET "/settings" $null $ah

    $settings = Api PUT "/settings" @{
        defaultHumidityThreshold = 85
        defaultTestDurationSeconds = 180
    } $ah

    Check ($settings.defaultHumidityThreshold -eq 85) "Humidity setting updated"
    Check ($settings.defaultTestDurationSeconds -eq 180) "Duration setting updated"

    $null = Api PUT "/settings" @{
        defaultHumidityThreshold = 90
        defaultTestDurationSeconds = 60
    } $oh 403

    $null = Api PUT "/settings" @{
        defaultHumidityThreshold = 150
        defaultTestDurationSeconds = 0
    } $ah 400

    $logs = Api GET "/admin/audit" $null $ah

    Check (
        @($logs | Where-Object {
            $_.action -eq "SettingsUpdated"
        }).Count -gt 0
    ) "Settings audit event exists"

    $null = Api GET "/admin/audit" $null $oh 403

    $null = Api PUT "/settings" @{
        defaultHumidityThreshold = $oldSettings.defaultHumidityThreshold
        defaultTestDurationSeconds = $oldSettings.defaultTestDurationSeconds
    } $ah

    Write-Host "`n=== TEST INFRASTRUCTURE ===" -ForegroundColor Cyan

    $container = Api POST "/containers" @{
        serialNumber = "SMOKE-$suffix"
        name = "Smoke Test Container"
    } $ah 201

    $device = Api POST "/devices" @{
        serialNumber = "ESP32-SMOKE-$suffix"
        name = "Simulated ESP32"
        isActive = $true
    } $ah 201

    $seal = Api POST "/seal-types" @{
        name = "Smoke Seal $suffix"
        material = "Silicone"
    } $ah 201

    $testBody = @{
        containerId = $container.id
        deviceId = $device.id
        sealTypeId = $seal.id
        operatorId = $operator.userId
        plannedDurationSeconds = 2
        humidityThreshold = 80
        notes = "Lab 3 smoke test"
    }

    $test = Api POST "/tests" $testBody $oh 201

    Check ($test.status -eq "Planned") "Initial test status"

    Write-Host "`n=== TEST LIFECYCLE ===" -ForegroundColor Cyan

    $measurement = @{
        immersionTestId = $test.id
        sequenceNumber = 1
        temperature = 24.5
        humidity = 95
        waterDetected = $true
        isSimulated = $true
        recordedAt = [DateTime]::UtcNow.ToString("o")
    }

    $null = Api POST "/measurements" $measurement $oh 409

    $started = Api POST "/tests/$($test.id)/start" @{} $oh

    Check ($started.status -eq "Running") "Test started"
    Check ($started.containerStatus -eq "UnderTest") "Container under test"

    $null = Api POST "/tests/$($test.id)/start" @{} $oh 409

    $null = Api POST "/tests/$($test.id)/finish" @{
        notes = "No measurements"
    } $oh 409

    $measurement.recordedAt = [DateTime]::UtcNow.ToString("o")

    $saved = Api POST "/measurements" $measurement $oh 201

    $duplicate = Api POST "/measurements" $measurement $oh 200

    Check ($saved.id -eq $duplicate.id) "Telemetry deduplication"

    $conflicting = $measurement.Clone()
    $conflicting.humidity = 99

    $null = Api POST "/measurements" $conflicting $oh 409

    $summary = Api GET "/tests/$($test.id)/summary" $null $oh

    Check ($summary.measurementCount -eq 1) "Measurement count"
    Check ($summary.leakSignals -eq 1) "Water contact detected"
    Check ($summary.humidityViolations -eq 1) "Humidity violation detected"
    Check ($summary.hasViolation -eq $true) "Violation analysis"

    $finished = Api POST "/tests/$($test.id)/finish" @{
        notes = "Leak detected"
    } $oh

    Check ($finished.status -eq "Failed") "Failed test result"
    Check ($finished.containerStatus -eq "Quarantined") "Automatic quarantine"

    $null = Api POST "/tests/$($test.id)/finish" @{} $oh 409

    $measurement.sequenceNumber = 2
    $measurement.recordedAt = [DateTime]::UtcNow.ToString("o")

    $null = Api POST "/measurements" $measurement $oh 409

    Write-Host "`n=== REPORTS AND LLM ===" -ForegroundColor Cyan

    $report = Api GET "/tests/$($test.id)/report" $null $ah

    Check ($report.generationMode -eq "deterministic") "Deterministic report"
    Check ($report.summary.hasViolation -eq $true) "Report contains violations"
    Check (@($report.measurementIds).Count -eq 1) "Measurement references"

    $ai = Api GET "/tests/$($test.id)/report?useLlm=true" $null $ah

    Check ($ai.llmRequested -eq $true) "LLM request recognized"

    if ($ai.generationMode -eq "gemini") {
        Check (-not [string]::IsNullOrWhiteSpace($ai.aiAnalysis)) "Gemini analysis generated"

        Write-Host "`n=== GEMINI OUTPUT ===" -ForegroundColor Cyan
        Write-Host $ai.aiAnalysis
    }
    elseif ($RequireLlm) {
        throw "FAIL: Gemini generation required but fallback returned"
    }
    else {
        Check ($ai.generationMode -eq "deterministic") "LLM fallback"

        Write-Host "WARNING: Gemini unavailable" -ForegroundColor Yellow
    }

    Write-Host "`n=== RETEST ===" -ForegroundColor Cyan

    $testBody.previousTestId = $test.id
    $testBody.notes = "Retest after seal replacement"

    $retest = Api POST "/tests" $testBody $oh 201

    $null = Api POST "/tests/$($retest.id)/start" @{} $oh

    $measurement = @{
        immersionTestId = $retest.id
        sequenceNumber = 1
        temperature = 24.5
        humidity = 40
        waterDetected = $false
        isSimulated = $true
        recordedAt = [DateTime]::UtcNow.ToString("o")
    }

    $null = Api POST "/measurements" $measurement $oh 201

    Start-Sleep -Seconds 3

    $measurement.sequenceNumber = 2
    $measurement.humidity = 42
    $measurement.recordedAt = [DateTime]::UtcNow.ToString("o")

    $null = Api POST "/measurements" $measurement $oh 201

    $passed = Api POST "/tests/$($retest.id)/finish" @{
        notes = "Successful retest"
    } $oh

    Check ($passed.status -eq "Passed") "Retest passed"
    Check ($passed.containerStatus -eq "Quarantined") "Approval still required"

    $null = Api POST "/tests/$($retest.id)/approve-retest" @{} $oh 403

    $approved = Api POST "/tests/$($retest.id)/approve-retest" @{} $ah

    Check ($approved.containerStatus -eq "Available") "Quarantine removed by admin"

    $current = Api GET "/containers/$($container.id)" $null $oh

    Check ($current.status -eq "Available") "Final container status"

    Write-Host "`n=== FINAL AUDIT ===" -ForegroundColor Cyan

    $logs = Api GET "/admin/audit?limit=1000" $null $ah

    Check (
        @($logs | Where-Object {
            $_.action -match "approve-retest"
        }).Count -gt 0
    ) "Retest approval audit event"

    Write-Host "`n========================================" -ForegroundColor Green
    Write-Host "ALL $script:PassedCount CHECKS PASSED" -ForegroundColor Green
    Write-Host "LAB 3 SMOKE TEST COMPLETED" -ForegroundColor Green
    Write-Host "Failed test ID: $($test.id)"
    Write-Host "Retest ID: $($retest.id)"
    Write-Host "Container ID: $($container.id)"
    Write-Host "========================================" -ForegroundColor Green

    exit 0
}
catch {
    Write-Host "`nFAILED AFTER $script:PassedCount CHECKS" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}

