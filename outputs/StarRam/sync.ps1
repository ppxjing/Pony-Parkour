$p='Assets/_Project/Scripts/SheepDash/SheepArena.ToyStation.cs'
$s=Get-Content $p -Raw
$s=$s.Replace('Keyboard.current?.fKey.wasPressedThisFrame == true;','test==1; if(toggle)test=0;').Replace('!orbit.RocketClickAllowed || mouse == null || !mouse.leftButton.wasPressedThisFrame','test!=2').Replace('toyFlight = ToyDuration;', 'test=0; toyFlight = ToyDuration;').Replace('BeginRocketView(toyBase.position);','BeginRocketView(toyBase.position); view.transform.rotation=toyBase.rotation*Quaternion.Euler(28,0,0);')
Set-Content "Temp/PkVisualQA/$p" $s
