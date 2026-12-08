param([Parameter(Mandatory=$true)][string]$DataDirectory)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $DataDirectory).Path
$managed=Join-Path $root 'Managed'
$dll=Join-Path $managed 'Assembly-CSharp.dll'
if(Test-Path (Join-Path $managed 'Assembly-CSharp-Editor.dll')){throw 'Editor assembly present'}
$bytes=[IO.File]::ReadAllBytes($dll)
$ascii=[Text.Encoding]::ASCII.GetString($bytes)
foreach($name in 'SheepLabWindow','SheepLabChecks','SheepLabVerification','LabSetDarkness','LabSetScore','LabRestart','LabApproach','LabAccepted','LabIssue','BuildGiftPanel','PreviewGift','UpdateGiftInput','ShowGiftPanel','GiftPanelOpen','RefreshGiftLabels'){
 if($ascii.Contains($name)){throw "Unexpected editor symbol $name"}
}
foreach($name in 'ReceiveLiveGift','TikTokLocalBridge','DispatchNamed','AdvanceMeter'){
 if(!$ascii.Contains($name)){throw "Missing runtime symbol $name"}
}
$levels=@(Get-ChildItem -LiteralPath $root -File | Where-Object Name -Match '^level[0-9]+$')
if(!$levels.Count){throw 'No unpacked scenes found. Inspect packed player data separately.'}
$found=$false
foreach($level in $levels){
 $scene=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($level.FullName))
 if($scene.Contains('Toy Dash Canvas')){$found=$true}
 if($scene.Contains('Gift Test') -or $scene.Contains('T to close') -or $scene.Contains('giftPanel')){throw "Test UI in $level"}
}
if(!$found){throw 'Toy Dash scene not identified'}
"PASS  No test panel or lab symbols. Live gift receiver and dispatch present. Checked $($levels.Count) scene(s)."
Get-FileHash -LiteralPath $dll | Format-List
