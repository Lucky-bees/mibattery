$ErrorActionPreference = 'Stop'
$root=Split-Path -Parent $PSScriptRoot
$main=[Reflection.Assembly]::LoadFile((Join-Path $root 'mibattery.exe')).GetType('Mibattery')
$helper=[Reflection.Assembly]::LoadFile((Join-Path $root 'Charge.exe')).GetType('Charge')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$policy=$main.GetMethod('Desired',$flags)
foreach($row in @(
 @($true,$false,120,$false,80),@($true,$false,60,$false,80),
 @($true,$true,120,$false,101),@($true,$true,60,$false,80),
 @($true,$true,0,$false,80),@($false,$true,120,$false,0),
 @($false,$false,60,$true,100),@($false,$false,120,$false,0)
)){
 if($policy.Invoke($null,$row[0..3]) -ne $row[4]){throw "policy $row"}
}
foreach($row in @(@(0,250,0),@(80,251,1),@(100,251,0))){
 $bytes=$helper.GetMethod('Frame',$flags).Invoke($null,@($row[0]))
 if($bytes.Length -ne 32 -or $bytes[1] -ne $row[1] -or $bytes[3] -ne 16 -or $bytes[4] -ne 2 -or $bytes[6] -ne $row[2]){throw 'frame'}
}
$parse=$helper.GetMethod('Decode',$flags)
foreach($row in @(@(128,16,0,100),@(128,16,1,80),@(128,16,4,80),@(128,16,8,40),@(128,16,3,0),@(224,16,1,0),@(128,8,1,0))){
 $reply=[byte[]]@(0,$row[0],0,$row[1],2,0,$row[2])
 if($parse.Invoke($null,@($reply,$false)) -ne $row[3]){throw "reply $row"}
}
if($parse.Invoke($null,@([byte[]]@(0,128),$false)) -ne 0){throw "truncated response"}
'19 charge policy and protocol tests passed'