param([switch]$Install, [switch]$Package, [string]$Version = "1.1.0")
$ksp = "C:\Program Files (x86)\Steam\steamapps\common\Kerbal Space Program"
$m = "$ksp\KSP_x64_Data\Managed"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$out = "$PSScriptRoot\GameData\CustomLoadingScreens\Plugins\CustomLoadingScreens.dll"

$refs = @("mscorlib","System","System.Core","Assembly-CSharp","UnityEngine","UnityEngine.CoreModule","UnityEngine.IMGUIModule","UnityEngine.ImageConversionModule","UnityEngine.TextRenderingModule") |
    ForEach-Object { "/r:$m\$_.dll" }
$refs += "/r:$ksp\GameData\000_Harmony\0Harmony.dll"

& $csc /nologo /nostdlib /noconfig /target:library /optimize+ "/out:$out" $refs "$PSScriptRoot\src\CustomLoadingScreens.cs"
if ($LASTEXITCODE -ne 0) { exit 1 }
Write-Host "Compilado: $out"

if ($Package) {
    # Zip listo para descomprimir sobre la carpeta de KSP: GameData/CustomLoadingScreens/...
    # Se usa ZipFile a mano porque Compress-Archive de PowerShell 5.1 guarda rutas con '\',
    # que rompen al descomprimir en Linux/macOS y en CKAN.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $dist = "$PSScriptRoot\dist"
    New-Item -ItemType Directory -Force $dist | Out-Null
    $zipPath = "$dist\CustomLoadingScreens-$Version.zip"
    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }

    $base = (Resolve-Path "$PSScriptRoot").Path.TrimEnd('\') + '\'
    $zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        Get-ChildItem -Recurse -File "$PSScriptRoot\GameData\CustomLoadingScreens" | ForEach-Object {
            $entry = $_.FullName.Substring($base.Length).Replace('\', '/')
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $zip.Dispose() }
    Write-Host "Paquete: $zipPath"
    Write-Host "Requiere Harmony (000_Harmony) instalado en KSP."
}

if ($Install) {
    try {
        Copy-Item -Recurse -Force "$PSScriptRoot\GameData\CustomLoadingScreens" "$ksp\GameData\" -ErrorAction Stop
        Write-Host "Instalado en $ksp\GameData\CustomLoadingScreens"
    } catch {
        Write-Host "No se pudo instalar la DLL: cierra KSP y vuelve a ejecutar: $($_.Exception.Message)"
        exit 1
    }
}
