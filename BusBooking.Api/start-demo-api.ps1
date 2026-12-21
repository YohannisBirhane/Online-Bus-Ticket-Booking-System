$securePassword = Read-Host "Enter the shared demo-account password" -AsSecureString
$passwordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
$exitCode = 1

try {
    $env:BUSBOOKING_DEMO_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordPointer)
    dotnet run --project (Join-Path $PSScriptRoot "BusBooking.Api.csproj") --no-launch-profile
    $exitCode = $LASTEXITCODE
}
finally {
    Remove-Item Env:BUSBOOKING_DEMO_PASSWORD -ErrorAction SilentlyContinue
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordPointer)
}

exit $exitCode
