param(
    [Parameter(Mandatory = $true)][string]$CompiledSdkDirectory,
    [Parameter(Mandatory = $true)][string]$UnityEditorDataPath
)
$ErrorActionPreference = 'Stop'
$viverseRepo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../../..'))
$viverseDotnet = Split-Path (Get-Command dotnet).Source -Parent
$viverseSdk = Get-ChildItem "$viverseDotnet/sdk" -Directory | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$viverseCompiler = "$($viverseSdk.FullName)/Roslyn/bincore/csc.dll"
$viverseBase = @(Get-Content "$CompiledSdkDirectory/PrimeGames.SDK.Common.rsp" | Where-Object { $_ -notmatch '^"|^/out:|^/analyzer:' })
foreach ($viverseMode in @('editor', 'web')) {
    foreach ($viversePair in @(@('Viverse.SDK', 'Vendor/core'), @('Viverse.Ads', 'Vendor/ads'), @('PrimeGames.SDK.Viverse', 'Providers'))) {
        $viverseArguments = $viverseBase + @('/out:"' + $CompiledSdkDirectory + '/' + $viversePair[0] + '.dll"')
        if ($viverseMode -eq 'web') { $viverseArguments = @($viverseArguments | ForEach-Object { $_.Replace('/define:UNITY_EDITOR,UNITY_WEBGL', '/define:UNITY_WEBGL') }) }
        if ($viversePair[0] -eq 'PrimeGames.SDK.Viverse') {
            $viverseArguments += @('PrimeGames.SDK.Common', 'Viverse.SDK', 'Viverse.Ads') | ForEach-Object { '/reference:"' + $CompiledSdkDirectory + '/' + $_ + '.dll"' }
        }
        $viverseArguments += Get-ChildItem (Join-Path (Split-Path $PSScriptRoot -Parent) $viversePair[1]) -Filter '*.cs' -Recurse | ForEach-Object { '"' + $_.FullName + '"' }
        $viverseResponse = "$CompiledSdkDirectory/$($viversePair[0]).$viverseMode.rsp"
        $viverseArguments | Set-Content -LiteralPath $viverseResponse
        & dotnet $viverseCompiler "@$viverseResponse"
        if ($LASTEXITCODE -ne 0) { throw "Viverse $viverseMode compilation failed: $($viversePair[0])" }
    }
}
foreach ($viverseWebAssembly in @('PrimeGames.SDK.PrimeWeb', 'PrimeGames.SDK')) {
    $viverseWebResponse = "$CompiledSdkDirectory/$viverseWebAssembly.web.rsp"
    @(Get-Content "$CompiledSdkDirectory/$viverseWebAssembly.rsp" | ForEach-Object { $_.Replace('/define:UNITY_EDITOR,UNITY_WEBGL', '/define:UNITY_WEBGL') }) | Set-Content -LiteralPath $viverseWebResponse
    & dotnet $viverseCompiler "@$viverseWebResponse"
    if ($LASTEXITCODE -ne 0) { throw "WebGL runtime compilation failed: $viverseWebAssembly" }
}
$viverseTestArguments = @(Get-Content "$CompiledSdkDirectory/manifest.rsp" | Where-Object { $_ -notmatch '^/out:|^"' }) + @('/out:"' + $CompiledSdkDirectory + '/ViverseChecks.dll"', '"' + $PSScriptRoot + '/runtime-checks.cs"')
$viverseTestArguments | Set-Content "$CompiledSdkDirectory/viverse-tests.rsp"
& dotnet $viverseCompiler "@$CompiledSdkDirectory/viverse-tests.rsp"
if ($LASTEXITCODE -ne 0) { throw 'Viverse test compilation failed' }
Copy-Item "$CompiledSdkDirectory/ManifestChecks.runtimeconfig.json" "$CompiledSdkDirectory/ViverseChecks.runtimeconfig.json"
& dotnet "$CompiledSdkDirectory/ViverseChecks.dll" $CompiledSdkDirectory $UnityEditorDataPath (Join-Path $viverseRepo 'UnityProject/SDK5-Unity2022/Library/ScriptAssemblies')
if ($LASTEXITCODE -ne 0) { throw 'Viverse runtime checks failed' }

