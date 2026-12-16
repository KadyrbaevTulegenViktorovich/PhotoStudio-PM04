$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    foreach ($pair in @(@('BeforeFix', 'v1.1'), @('Work', 'v1.2'))) {
        $project = $pair[0]
        $version = $pair[1]
        dotnet build $project -c Release --nologo -p:ContinuousIntegrationBuild=true
        if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }
        $folder = "Delivery/$version"
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        Copy-Item -Path "$project/bin/Release/net10.0-windows/*" -Destination $folder -Recurse -Force
        foreach ($ext in @('exe','dll','deps.json','runtimeconfig.json','pdb')) {
            if (!(Test-Path -LiteralPath "$folder/ServiceDesk.$ext")) { throw "Missing $version $ext" }
        }
    }
    dotnet publish Work -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o Portable
    if ($LASTEXITCODE -ne 0) { throw "Publish failed" }
    dotnet run --project Tests -c Release
    if ($LASTEXITCODE -ne 0) { throw "Test failed" }
}
finally { Pop-Location }
