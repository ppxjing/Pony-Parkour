param([Parameter(Mandatory)][string]$Directory, [switch]$Sign, [switch]$VerifyOnly, [switch]$NoZip)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Security
$root = Get-Item -LiteralPath $Directory
$zip = $root.FullName + '-signed.zip'
if (!$VerifyOnly -and !$NoZip -and (Test-Path -LiteralPath $zip)) { throw "Already exists: $zip" }
$thumb = '8E5F26CEAC48D22B8C85AAE905D97FC7DE043390'
$own = @('HUNTER or PREY.exe','HUNTER or PREY_Data\Managed\Assembly-CSharp.dll',
    'HUNTER or PREY_Data\Plugins\x86_64\lib_burst_generated.dll') | ForEach-Object {
    (Get-Item -LiteralPath (Join-Path $root.FullName $_)).FullName
}
$files = Get-ChildItem -LiteralPath $root.FullName -File -Force -Recurse |
    Where-Object { $_.FullName -notmatch '_DoNotShip[\\/]' }
$targets = @($own) + @($files | Where-Object { $_.Extension -eq '.exe' -and $_.FullName -notin $own } | ForEach-Object FullName)
if ($Sign -and !$VerifyOnly) {
    $pending = @($own | Where-Object { (Get-AuthenticodeSignature -LiteralPath $_).Status -eq 'NotSigned' })
    if ($pending.Count) {
        $tool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1
        if (!$tool) {
            $tool = Get-ChildItem "$PSScriptRoot\..\Library\WindowsSdkTools\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
                Select-Object -First 1
        }
        if (!$tool) { throw 'Install Windows SDK Signing Tools for Desktop Apps.' }
        $toolSig = Get-AuthenticodeSignature -LiteralPath $tool.FullName
        if ($toolSig.Status -ne 'Valid' -or $toolSig.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
            throw 'Cannot verify Microsoft SignTool.'
        }
        if (!(Test-Path "Cert:\CurrentUser\My\$thumb")) { throw 'Connect SimplySign Desktop and check the LORKULUP certificate.' }
        & $tool.FullName sign /sha1 $thumb /fd SHA256 /tr http://time.certum.pl /td SHA256 @pending
        if ($LASTEXITCODE -ne 0) { throw 'SignTool failed.' }
    }
}
# Inspect the embedded Authenticode timestamp attribute after Windows trust validation.
function Assert-ReleaseSignature($path) {
    $sig = Get-AuthenticodeSignature -LiteralPath $path
    if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate) { throw "Signature/timestamp failure: $path ($($sig.Status))" }
    if ($path -in $own -and $sig.SignerCertificate.Thumbprint -ne $thumb) { throw "Unexpected publisher: $path" }
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($path))
    try {
        $reader.BaseStream.Position = 60
        $optional = $reader.ReadUInt32() + 24
        $reader.BaseStream.Position = $optional
        $offset = if ($reader.ReadUInt16() -eq 0x20b) {144} else {128}
        $reader.BaseStream.Position = $optional + $offset
        $reader.BaseStream.Position = $reader.ReadUInt32()
        $size = $reader.ReadUInt32()
        $reader.BaseStream.Position += 4
        $cms = [Security.Cryptography.Pkcs.SignedCms]::new()
        $cms.Decode($reader.ReadBytes($size - 8))
        $signer = $cms.SignerInfos[0]
        if ($signer.Certificate.Thumbprint -ne $sig.SignerCertificate.Thumbprint -or
            '1.3.6.1.4.1.311.3.3.1' -notin $signer.UnsignedAttributes.Oid.Value) { throw "Check RFC3161: $path" }
    } finally { $reader.Dispose() }
    Write-Host "Verified $path"
}
$hashes = @{}
foreach ($path in $targets) {
    Assert-ReleaseSignature $path
    $hashes[$path] = (Get-FileHash -LiteralPath $path).Hash
}
if ($VerifyOnly -or $NoZip) { return }
$temp = $zip + '.' + [guid]::NewGuid() + '.partial'
$archive = [IO.Compression.ZipFile]::Open($temp,'Create')
try {
    foreach ($file in $files) {
        $name = $file.FullName.Substring($root.Parent.FullName.Length + 1).Replace('\','/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$name,'Fastest')
    }
} finally { $archive.Dispose() }
$archive = [IO.Compression.ZipFile]::OpenRead($temp)
try {
    foreach ($path in $targets) {
        $entry = $archive.GetEntry($path.Substring($root.Parent.FullName.Length + 1).Replace('\','/'))
        $stream = $entry.Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne $hashes[$path]) { throw "ZIP mismatch: $path" }
        } finally { $stream.Dispose() }
    }
} finally { $archive.Dispose() }
[IO.File]::Move($temp,$zip)
Write-Host "Created $zip"
