param(
    [string]$Base = "http://localhost:5085/api"
)

$ErrorActionPreference = "Stop"
$script:Passed = 0

function Check {
    param(
        [bool]$Condition,
        [string]$Name
    )

    if (-not $Condition) {
        throw "FAIL: $Name"
    }

    $script:Passed++
    Write-Host "PASS: $Name" -ForegroundColor Green
}

function Request {
    param(
        [string]$Method,
        [string]$Path,
        $Body = $null,
        [int]$Expected = 200
    )

    $params = @{
        Uri = "$Base$Path"
        Method = $Method
        UseBasicParsing = $true
        ErrorAction = "Stop"
    }

    if ($null -ne $Body) {
        $params.ContentType = "application/json"
        $params.Body = ConvertTo-Json -InputObject $Body -Depth 10
    }

    try {
        $response = Invoke-WebRequest @params
        $status = [int]$response.StatusCode
    }
    catch {
        if ($null -eq $_.Exception.Response) {
            throw
        }

        $status = [int]$_.Exception.Response.StatusCode

        Check ($status -eq $Expected) "$Method $Path -> $Expected (actual $status)"
        return
    }

    Check ($status -eq $Expected) "$Method $Path -> $Expected (actual $status)"

    if ($response.Content) {
        return ($response.Content | ConvertFrom-Json)
    }
}

try {
    Write-Host "`n=== LEAKGUARD LAB 2 SMOKE TEST ===" -ForegroundColor Cyan

    $suffix = [guid]::NewGuid().ToString("N").Substring(0,8)

    # HEALTH CHECKS

    Write-Host "`n--- HEALTH ---" -ForegroundColor Cyan

    $null = Request -Method GET -Path "/health"
    $null = Request -Method GET -Path "/health/db"

    # CONTAINERS

    Write-Host "`n--- CONTAINERS ---" -ForegroundColor Cyan

    $containerBody = @{
        serialNumber = "SMOKE-LG-$suffix"
        name = "Smoke Test Container"
        description = "Automated functional test"
    }

    $container = Request -Method POST -Path "/containers" `
        -Body $containerBody -Expected 201

    Check ($container.status -eq "Available") "Default container status"

    $null = Request -Method GET -Path "/containers"
    $null = Request -Method GET -Path "/containers/$($container.id)"

    $null = Request -Method POST -Path "/containers" `
        -Body $containerBody -Expected 409

    $containerBody.name = "Updated Smoke Container"

    $updated = Request -Method PUT `
        -Path "/containers/$($container.id)" `
        -Body $containerBody

    Check ($updated.name -eq $containerBody.name) "Container updated"

    $null = Request -Method POST -Path "/containers" `
        -Body @{serialNumber=""; name=""} -Expected 400

    $null = Request -Method GET `
        -Path "/containers/$([guid]::NewGuid())" -Expected 404

    # DEVICES

    Write-Host "`n--- DEVICES ---" -ForegroundColor Cyan

    $deviceBody = @{
        serialNumber = "SMOKE-ESP32-$suffix"
        name = "Smoke Sensor"
        isActive = $true
    }

    $device = Request -Method POST -Path "/devices" `
        -Body $deviceBody -Expected 201

    $null = Request -Method GET -Path "/devices"
    $null = Request -Method GET -Path "/devices/$($device.id)"

    $deviceBody.name = "Updated Smoke Sensor"

    $null = Request -Method PUT `
        -Path "/devices/$($device.id)" -Body $deviceBody

    $null = Request -Method POST -Path "/devices" `
        -Body $deviceBody -Expected 409

    # SEAL TYPES

    Write-Host "`n--- SEAL TYPES ---" -ForegroundColor Cyan

    $sealBody = @{
        name = "Smoke Seal $suffix"
        material = "Silicone"
        description = "Functional test seal"
    }

    $seal = Request -Method POST -Path "/seal-types" `
        -Body $sealBody -Expected 201

    $null = Request -Method GET -Path "/seal-types"
    $null = Request -Method GET -Path "/seal-types/$($seal.id)"

    $sealBody.description = "Updated seal description"

    $null = Request -Method PUT `
        -Path "/seal-types/$($seal.id)" -Body $sealBody

    $null = Request -Method POST -Path "/seal-types" `
        -Body $sealBody -Expected 409

    # IMMERSION TESTS

    Write-Host "`n--- IMMERSION TESTS ---" -ForegroundColor Cyan

    $testBody = @{
        containerId = $container.id
        deviceId = $device.id
        sealTypeId = $seal.id
        operatorId = "11111111-1111-4111-8111-111111111111"
        plannedDurationSeconds = 120
        humidityThreshold = 80
        notes = "Automated immersion test"
    }

    $test = Request -Method POST -Path "/tests" `
        -Body $testBody -Expected 201

    Check ($test.status -eq "Planned") "Default test status"

    $null = Request -Method GET -Path "/tests"
    $null = Request -Method GET -Path "/tests/$($test.id)"

    $testBody.plannedDurationSeconds = 180

    $updatedTest = Request -Method PUT `
        -Path "/tests/$($test.id)" -Body $testBody

    Check ($updatedTest.plannedDurationSeconds -eq 180) "Test updated"

    $invalidTest = $testBody.Clone()
    $invalidTest.containerId = [guid]::NewGuid().ToString()

    $null = Request -Method POST -Path "/tests" `
        -Body $invalidTest -Expected 400

    $invalidTest = $testBody.Clone()
    $invalidTest.humidityThreshold = 150

    $null = Request -Method POST -Path "/tests" `
        -Body $invalidTest -Expected 400

    $tempTest = Request -Method POST -Path "/tests" `
        -Body $testBody -Expected 201

    $null = Request -Method DELETE `
        -Path "/tests/$($tempTest.id)" -Expected 204

    # TELEMETRY

    Write-Host "`n--- TELEMETRY ---" -ForegroundColor Cyan

    for ($i = 1; $i -le 10; $i++) {
        $measurementBody = @{
            immersionTestId = $test.id
            sequenceNumber = $i
            temperature = 24.5
            humidity = 40 + ($i * 5)
            waterDetected = ($i -ge 8)
            isSimulated = $true
            recordedAt = [DateTime]::UtcNow.ToString("o")
        }

        $measurement = Request -Method POST `
            -Path "/measurements" `
            -Body $measurementBody -Expected 201
    }

    $null = Request -Method GET `
        -Path "/measurements/$($measurement.id)"

    $duplicate = Request -Method POST `
        -Path "/measurements" -Body $measurementBody -Expected 200

    Check ($duplicate.id -eq $measurement.id) "Duplicate returned original ID"

    $conflictBody = $measurementBody.Clone()
    $conflictBody.humidity = 99

    $null = Request -Method POST -Path "/measurements" `
        -Body $conflictBody -Expected 409

    $invalidMeasurement = $measurementBody.Clone()
    $invalidMeasurement.sequenceNumber = 11
    $invalidMeasurement.humidity = 150

    $null = Request -Method POST -Path "/measurements" `
        -Body $invalidMeasurement -Expected 400

    $measurements = Invoke-RestMethod `
        "$Base/measurements/test/$($test.id)"

    Check ($measurements.Count -eq 10) "Exactly 10 measurements stored"

    $leaks = @($measurements | Where-Object { $_.waterDetected })

    Check ($leaks.Count -eq 3) "Three simulated leak signals"

    $page = Invoke-RestMethod `
        "$Base/measurements/test/$($test.id)?limit=3&offset=2"

    Check ($page.Count -eq 3) "Pagination limit"
    Check ($page[0].sequenceNumber -eq 3) "Pagination offset"

    # REFERENTIAL INTEGRITY

    Write-Host "`n--- REFERENTIAL INTEGRITY ---" -ForegroundColor Cyan

    $null = Request -Method DELETE `
        -Path "/containers/$($container.id)" -Expected 409

    $null = Request -Method DELETE `
        -Path "/devices/$($device.id)" -Expected 409

    $null = Request -Method DELETE `
        -Path "/seal-types/$($seal.id)" -Expected 409

    $null = Request -Method DELETE `
        -Path "/tests/$($test.id)" -Expected 409

    # DELETE INDEPENDENT RECORDS

    Write-Host "`n--- DELETE OPERATIONS ---" -ForegroundColor Cyan

    $temporary = Request -Method POST -Path "/containers" `
        -Body @{
            serialNumber = "TEMP-LG-$suffix"
            name = "Temporary Container"
        } -Expected 201

    $null = Request -Method DELETE `
        -Path "/containers/$($temporary.id)" -Expected 204

    $null = Request -Method GET `
        -Path "/containers/$($temporary.id)" -Expected 404

    $temporaryDevice = Request -Method POST -Path "/devices" `
        -Body @{
            serialNumber = "TEMP-ESP-$suffix"
            name = "Temporary Sensor"
            isActive = $true
        } -Expected 201

    $null = Request -Method DELETE `
        -Path "/devices/$($temporaryDevice.id)" -Expected 204

    $temporarySeal = Request -Method POST -Path "/seal-types" `
        -Body @{
            name = "Temporary Seal $suffix"
            material = "Rubber"
        } -Expected 201

    $null = Request -Method DELETE `
        -Path "/seal-types/$($temporarySeal.id)" -Expected 204

    # RESULTS

    Write-Host "`n--- STORED MEASUREMENTS ---" -ForegroundColor Cyan

    $measurements | Format-Table `
        sequenceNumber, temperature, humidity, waterDetected, isSimulated

    Write-Host "`n==============================" -ForegroundColor Green
    Write-Host "ALL $script:Passed CHECKS PASSED" -ForegroundColor Green
    Write-Host "==============================" -ForegroundColor Green
    Write-Host "Test ID: $($test.id)"
}
catch {
    Write-Host "`nFAILED after $script:Passed successful checks." -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
