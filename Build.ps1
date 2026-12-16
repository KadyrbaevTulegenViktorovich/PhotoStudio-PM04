$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet publish Work -c Release -r win-x64 --self-contained true -p:ContinuousIntegrationBuild=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o Portable
    if ($LASTEXITCODE -ne 0) { throw "Publish failed" }
    dotnet run --project Tests -c Release -p:ContinuousIntegrationBuild=true
    if ($LASTEXITCODE -ne 0) { throw "Test failed" }
    foreach ($pair in @(@('BeforeFix', 'v1.1'), @('Work', 'v1.2'))) {
        $project = $pair[0]
        $version = $pair[1]
        dotnet build $project -c Release --nologo -p:ContinuousIntegrationBuild=true
        if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }
        $folder = "Delivery/$version"
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        Get-ChildItem -LiteralPath "$project/bin/Release/net10.0-windows" -File |
            Copy-Item -Destination $folder -Force
        foreach ($ext in @('exe','dll','deps.json','runtimeconfig.json','pdb')) {
            if (!(Test-Path -LiteralPath "$folder/ServiceDesk.$ext")) { throw "Missing $version $ext" }
        }
    }
    foreach ($check in @(@("BeforeFix","v1.1"), @("Work","v1.2"))) {
        foreach ($item in Get-ChildItem "$($check[0])/bin/Release/net10.0-windows" -File) {
            $copy = "Delivery/$($check[1])/$($item.Name)"
            if ((Get-FileHash $item.FullName).Hash -ne (Get-FileHash $copy).Hash) { throw "Mismatch: $copy" }
        }
    }
}
finally { Pop-Location }
