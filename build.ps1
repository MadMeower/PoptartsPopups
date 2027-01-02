param([string]$ReleaseSigner)
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
if($ReleaseSigner){$ReleaseSigner=(Resolve-Path -LiteralPath $ReleaseSigner -ErrorAction Stop).ProviderPath}
function Sign-ReleaseArtifact([string]$Path) {
 if(!$ReleaseSigner){return}
 & $ReleaseSigner -File $Path
 $signature=Get-AuthenticodeSignature -LiteralPath $Path
 if($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate){throw "Missing valid timestamped signature on $Path"}
}
Add-Type -AssemblyName System.Drawing
$img=[Drawing.Image]::FromFile("$PSScriptRoot\PopTart-mascot.png")
$sizes=16,24,32,48,64,80,128,256
foreach($icon in "PopTart","PopTart-Setup"){
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\$icon.ico"))
$writer.Write([byte[]](0,0,1,0,$sizes.Count,0))
$data=[IO.MemoryStream]::new()
foreach($n in $sizes){
 $b=[Drawing.Bitmap]::new($n,$n)
 $g=[Drawing.Graphics]::FromImage($b)
 $g.InterpolationMode='HighQualityBicubic'
 $g.PixelOffsetMode='HighQuality'
 $scale=$n/[math]::Max($img.Width,$img.Height)
 $w=[int]($img.Width*$scale)
 $h=[int]($img.Height*$scale)
 $g.DrawImage($img,[Drawing.Rectangle]::new(($n-$w)/2,($n-$h)/2,$w,$h))
 if($icon -eq 'Poptarts-Popups-Setup'){
  $g.SmoothingMode='AntiAlias'
  $g.PixelOffsetMode='Default'
  $g.ScaleTransform($n/100.0,$n/100.0)
  $ring=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(31,20,62))
  $fill=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(99,55,218))
  $g.FillEllipse($ring,54,54,46,46)
  $g.FillEllipse($fill,56,56,42,42)
  $g.FillPolygon([Drawing.Brushes]::White,[Drawing.Point[]]@('73,62','81,62','81,76','88,69','93,74','77,90','61,74','66,69','73,76'))
  $ring.Dispose()
  $fill.Dispose()
 }
 $g.Dispose()
 $ms=[IO.MemoryStream]::new()
 $b.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
 $dim=$n%256
 $writer.Write([byte[]]($dim,$dim,0,0,1,0,32,0))
 $writer.Write([int]$ms.Length)
 $writer.Write([int](6+16*$sizes.Count+$data.Length))
 $ms.WriteTo($data)
 if($n -eq 80 -and $icon -eq "PopTart"){[IO.File]::WriteAllBytes("$PSScriptRoot\shield.png",$ms.ToArray())}
 $ms.Dispose()
 $b.Dispose()
}
$writer.Write($data.ToArray())
$writer.Close()
$data.Dispose()
}
$img.Dispose()
$portrait=[Drawing.Image]::FromFile("$PSScriptRoot\guard.png")
$thumb=[Drawing.Bitmap]::new(480,320)
$graphics=[Drawing.Graphics]::FromImage($thumb)
$graphics.InterpolationMode='HighQualityBicubic'
$graphics.DrawImage($portrait,0,0,480,320)
$thumb.Save("$PSScriptRoot\guard-small.png",[Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose()
$thumb.Dispose()
$portrait.Dispose()
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
foreach($build in 'TEST','RELEASE'){
 $name=if($build -eq 'TEST'){'Test'}else{'Poptarts-Popups-Setup'}
 $app=$name+"-payload.exe"
 & $compiler /nologo /target:winexe /optimize+ /resource:shield.png,shield /resource:donation.png,donation.png /win32icon:PopTart.ico /define:$build "/out:$app" PopTart.cs SendTo.cs Store.cs NewMenu.cs WindowsMenu.cs Support.cs RestartExplorer.cs ExplorerOptions.cs FolderTools.cs StartFolder.cs Patrol.cs Cleanup.cs Startup.cs GuardTray.cs Activity.cs Dashboard.cs /resource:guard-small.png,guard
 if($LASTEXITCODE){throw 'Compilation failed'}
 # The installer embeds the exact bytes of the signed app.
 if($build -eq 'RELEASE'){Sign-ReleaseArtifact $app}
 & $compiler /nologo /target:winexe /optimize+ /resource:shield.png,shield /resource:donation.png,donation.png "/resource:$app,PopTart.payload" /win32icon:PopTart-Setup.ico /define:$build "/out:$name.exe" PopTart.cs SendTo.cs Store.cs NewMenu.cs WindowsMenu.cs Support.cs RestartExplorer.cs ExplorerOptions.cs FolderTools.cs StartFolder.cs Patrol.cs Cleanup.cs Startup.cs GuardTray.cs Activity.cs Dashboard.cs /resource:guard-small.png,guard
 if($LASTEXITCODE){throw 'Installer compilation failed'}
 if($build -eq 'RELEASE'){Sign-ReleaseArtifact "$name.exe"}
}
