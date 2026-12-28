# Run with a licensed Unity 6.2 editor with Windows build support.
param(
    [string]$Unity = "$env:ProgramFiles\Unity\Hub\Editor\6000.2.9f1\Editor\Unity.exe",
    [string]$GamePath
)
$ErrorActionPreference = "Stop"
if (!(Test-Path -LiteralPath $Unity -PathType Leaf)) {
    throw "Unity Editor missing at $Unity. Supply -Unity with the full path to Unity.exe."
}

# Build in a disposable project so the editor script cannot change a game project's render settings.
$project = Join-Path ([IO.Path]::GetTempPath()) ("iiMenuFur-" + [guid]::NewGuid())
$log = Join-Path $project "build.log"
New-Item -ItemType Directory -Path "$project/Assets/Editor", "$project/Assets/Shaders", "$project/Packages", "$project/ProjectSettings" | Out-Null
Copy-Item "$PSScriptRoot/BuildGorillaFur.cs.txt" "$project/Assets/Editor/BuildGorillaFur.cs"
Copy-Item "$PSScriptRoot/../Server/Shaders/GorillaFur.shader" "$project/Assets/Shaders/"
Set-Content "$project/Packages/manifest.json" '{"dependencies":{"com.unity.render-pipelines.universal":"17.2.0"}}' -Encoding Ascii
Write-Host "Building in $project"
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -Wait -ArgumentList @(
    "-batchmode", "-quit", "-force-d3d11", "-projectPath", ('"' + $project + '"'), "-buildTarget", "Win64",
    "-executeMethod", "BuildGorillaFur.Build", "-logFile", ('"' + $log + '"'))
if ($process.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern "FUR_BUNDLE_OK" -Quiet)) {
    throw "Fur build failed. See $log"
}
Copy-Item "$project/Output/gorillafur-v3" "$PSScriptRoot/../Server/AssetBundles/gorillafur-v3" -Force
Write-Host "Built Resources/Server/AssetBundles/gorillafur-v3. Publish this file with the server assets."
if ($GamePath) {
    if (!(Test-Path -LiteralPath "$GamePath/Gorilla Tag.exe")) { throw "Invalid Gorilla Tag folder" }
    $cache = Join-Path $GamePath "iisStupidMenu/AssetBundles"
    New-Item -ItemType Directory -Path $cache -Force | Out-Null
    Copy-Item "$project/Output/gorillafur-v3" "$cache/gorillafur-v3" -Force
    Write-Host "Updated local shader cache for testing."
}
